"""Run or resume the private PR 201 ordinary-input journey on the same loopback origin."""
import argparse
import base64
import json
import os
import re
import shutil
import time
from contextlib import contextmanager
from datetime import datetime,timezone
from functools import partial
from http.server import ThreadingHTTPServer
from pathlib import Path
from threading import Thread
from playwright.sync_api import sync_playwright
from private_build import digest,measure,need,read
from webgl_player import CHUNK,PlayerFiles,find_browser,WIDTH,HEIGHT,fresh_name_points
from journey_route import Route,V_REWARDS

def atomic(path,data):
    tmp=path.with_suffix('.tmp')
    tmp.write_text(json.dumps(data,indent=2)+'\n',encoding='utf-8')
    tmp.replace(path)

def stamp():
    return datetime.now(timezone.utc).isoformat()

class Player:
    def __init__(self,page,out):
        self.page=page
        self.out=out
        self.frame={}
        self.save={}
        self.parts={}
        self.events=out/'events.ndjson'
        self.failures=[]
        self.frame_serial=0
        self.checkpoint=None

    def log(self,kind,payload):
        with self.events.open('a',encoding='utf-8') as file:
            print(json.dumps({'utc':stamp(),'kind':kind,'payload':payload},ensure_ascii=False),file=file)

    def receive(self,msg):
        m=CHUNK.search(msg.text)
        if not m:return
        seq,i,total,chunk=m.groups()
        parts=self.parts.setdefault(seq,{})
        parts[int(i)]=chunk
        if len(parts)!=int(total):return
        data=json.loads(base64.b64decode(''.join(parts[k] for k in range(int(total)))))
        saved=json.loads(data.pop('save'))
        self.parts.pop(seq)
        if data.get('clock')!='SystemClock' or data.get('timeScale')!=1:
            self.failures.append('Unexpected production clock')
        self.frame.clear();self.frame.update(data)
        self.save.clear();self.save.update(saved)
        self.frame_serial+=1

    def wait(self,predicate,label,timeout=40):
        end=time.monotonic()+timeout
        while not predicate():
            if self.failures:raise ValueError(self.failures[0])
            if time.monotonic()>=end:raise TimeoutError(label+' '+str(self.state()))
            self.page.wait_for_timeout(200)
        if self.failures:raise ValueError(self.failures[0])

    def state(self):
        return {k:self.frame.get(k) for k in ('bastion','objective','selected','march','revision','width','height','narrative','wood','stone','trained','clock','timeScale')}

    def record(self,label):
        path=self.out/(f'{time.time_ns()}-{label}.png')
        # Capture the Unity framebuffer immediately after a rendered frame. CDP screenshots
        # caused renderer crashes during the historical software-GPU journey.
        image=self.page.evaluate("""() => new Promise((resolve,reject) => {
            let attempts=0;
            function capture(){
                const src=document.querySelector('canvas'), copy=document.createElement('canvas');
                copy.width=src.width; copy.height=src.height;
                const ctx=copy.getContext('2d',{willReadFrequently:true});
                ctx.drawImage(src,0,0);
                const rgba=ctx.getImageData(0,0,copy.width,copy.height).data;
                let first=null, different=0;
                for(let i=0;i<rgba.length;i+=4036){
                    if(!rgba[i+3])continue;
                    const value=(rgba[i]<<16)+(rgba[i+1]<<8)+rgba[i+2];
                    if(first===null)first=value;else if(value!==first)different++;
                }
                if(different>30)resolve(copy.toDataURL('image/png').split(',')[1]);
                else if(++attempts<18)requestAnimationFrame(capture);
                else reject(Error('No nonuniform Unity frame'));
            }
            requestAnimationFrame(capture);
        })""")
        path.write_bytes(base64.b64decode(image,validate=True))
        sha=digest(path)
        self.log('evidence',dict(label=label,image=path.name,sha256=sha,state=self.state()))
        if self.checkpoint:self.checkpoint(label,sha)

    def canvas_point(self,x,y):
        box=self.page.evaluate("document.querySelector('canvas').getBoundingClientRect().toJSON()")
        need(box and (self.frame['width'],self.frame['height'])==(WIDTH,HEIGHT),'Canvas viewport mismatch')
        return box['x']+x*box['width']/WIDTH,box['y']+y*box['height']/HEIGHT

    def click(self,x,y):
        self.page.mouse.click(*self.canvas_point(x,y),delay=160)
        self.log('click',{'point':[x,y],'revisionBefore':self.frame.get('revision')})
        self.page.wait_for_timeout(1150)

    def drag(self,x,y,X,Y):
        self.page.mouse.move(*self.canvas_point(x,y))
        self.page.mouse.down();self.page.mouse.move(*self.canvas_point(X,Y),steps=7);self.page.mouse.up()
        self.log('drag',[x,y,X,Y]);self.page.wait_for_timeout(1600)

    def enter_name(self):
        self.record('name')
        name_point,confirm_point=fresh_name_points()
        self.click(*name_point);self.page.keyboard.press('Control+a');self.page.keyboard.type('Valoria QA',delay=100)
        inputs=self.page.locator('input:visible, textarea:visible')
        if inputs.count() and inputs.first.input_value()=='Valoria QA':
            ok=self.page.get_by_role('button',name=re.compile('^(OK|Done|Aceptar)$',re.I))
            if ok.count() and ok.first.is_visible():ok.first.click()
        self.click(*confirm_point)
        self.wait(lambda:self.save.get('PlayerName')=='Valoria QA' and self.frame['narrative'],'accepted name')

def completion_snapshot(p):
    save=p.save
    chapter=save['ChapterThree']
    grants=sorted(save['ChapterProgress']['GrantedRewards'])
    need(p.frame['objective']=='b5.complete' and save['BastionLevel']==5 and
         chapter['AshStalkerDefeated'] and chapter['StoneworksLevel']>=1 and
         bool(chapter['DevelopmentPriority']) and V_REWARDS<=set(grants),'Chapter V incomplete')
    return [save['PlayerId'],save['PlayerName'],save['BastionLevel'],save['SawmillLevel'],
            save['BarracksLevel'],chapter['GranaryLevel'],chapter['StoneworksLevel'],
            chapter['DevelopmentPriority'],chapter['AshStalkerDefeated'],grants]

def continuous_origin(ledger):
    expected={'name':1,'bastion-2':2,'bastion-3':3,'bastion-4':4,'bastion-5':5,'v-objectives-complete':5}
    return ledger['startedUnnamed'] and all(ledger['milestones'].get(k,{}).get('tier')==v for k,v in expected.items())

@contextmanager
def profile_lease(private):
    # Kernel lock releases on process exit. Keep the inode on disk across retries.
    with (private/'runner.lock').open('a+b') as lease:
        if lease.seek(0,2)==0:
            lease.write(b'0');lease.flush()
        lease.seek(0)
        try:
            if os.name=='nt':
                import msvcrt
                msvcrt.locking(lease.fileno(),msvcrt.LK_NBLCK,1)
            else:
                import fcntl
                fcntl.flock(lease,fcntl.LOCK_EX|fcntl.LOCK_NB)
        except OSError as exc:
            raise RuntimeError('Another journey owns this profile') from exc
        yield

def import_iv_backup(backup,port,profile):
    # Caller supplies an offline Chromium profile backup. Copy only the original
    # origin's database; browser locks, cookies, preferences and tokens stay out.
    origin='http_127.0.0.1_'+str(port)+'.indexeddb.'
    source=backup/'Default'/'IndexedDB'
    need(source.is_dir(),'Original profile backup has no IndexedDB')
    if (backup/'SingletonLock').exists() or (backup/'SingletonLock').is_symlink():
        raise ValueError('Supply an offline backup of the original profile')
    files=sorted(x for x in source.iterdir() if x.name in (origin+'leveldb',origin+'blob'))
    need(any(x.name.endswith('.leveldb') for x in files),'Original loopback database missing at this port')
    tmp=profile.with_name('copying-profile')
    need(not tmp.exists() and not profile.exists(),'Initial IV test needs an empty private destination')
    try:
        for folder in files:
            shutil.copytree(folder,tmp/'Default'/'IndexedDB'/folder.name)
        tmp.rename(profile)
    finally:
        if tmp.exists():shutil.rmtree(tmp)

def exercise(site,source,package_identity,out,private,port,stop,software,iv_backup=None,verify_resume=False):
    private.mkdir(parents=True,exist_ok=True);out.mkdir(parents=True,exist_ok=True)
    with profile_lease(private):
        return exercise_locked(site,source,package_identity,out,private,port,stop,software,iv_backup,verify_resume)

def exercise_locked(site,source,package_identity,out,private,port,stop,software,iv_backup=None,verify_resume=False):
    receipt=None
    try:
        identity={'source':source,'packageIdentity':package_identity,'origin':'http://127.0.0.1:'+str(port)}
        ident=private/'identity.json'; profile=private/'profile'
        if ident.exists():need(read(ident)==identity,'Existing browser save belongs to a different source, package or origin')
        else:
            need(not profile.exists(),'Refuse an unidentified existing browser profile')
            if iv_backup is not None:import_iv_backup(iv_backup,port,profile)
            atomic(ident,identity)
        receipt={**identity,'began':stamp(),'status':'STARTING','stageRequested':stop,'driverSha256':digest(Path(__file__)),'routeSha256':digest(Path(__file__).with_name('journey_route.py'))}
        atomic(out/'receipt.json',receipt)
        with ThreadingHTTPServer(('127.0.0.1',port),partial(PlayerFiles,directory=str(site))) as server:
            Thread(target=server.serve_forever,daemon=True).start()
            try:
                with sync_playwright() as w:
                    exe=find_browser(w);need(exe,'Existing Chromium needed')
                    receipt['browserSha256']=digest(exe)
                    @contextmanager
                    def session(observe_closed_save=False):
                        ctx=w.chromium.launch_persistent_context(str(profile),executable_path=str(exe),viewport={'width':WIDTH,'height':HEIGHT},device_scale_factor=1,service_workers='block',args=['--enable-webgl','--disable-dev-shm-usage']+(['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'] if software else []))
                        try:
                            if observe_closed_save:
                                from read_closed_save import watch_reopen
                                watch_reopen(ctx)
                            ctx.route('**/*',lambda r:r.continue_() if r.request.url.startswith((identity['origin']+'/','data:','blob:')) else r.abort())
                            pg=ctx.pages[0] if ctx.pages else ctx.new_page();p=Player(pg,out)
                            pg.on('console',p.receive)
                            pg.on('crash',lambda _:p.failures.append('Browser page crashed'))
                            pg.on('pageerror',lambda _:p.failures.append('Uncaught player error'))
                            if 'id="play"' not in (site/'index.html').read_text(encoding='utf-8-sig'):
                                cdp=ctx.new_cdp_session(pg);cdp.send('Network.setUserAgentOverride',{'userAgent':pg.evaluate('navigator.userAgent')+' Mobile Android'})
                            pg.goto(identity['origin']+'/?eldoriaPlaytest=1',wait_until='domcontentloaded',timeout=120000)
                            if pg.locator('#play').count():pg.locator('#play').click()
                            p.wait(lambda:p.frame.get('ready'),'Unity ready',300)
                            need((p.frame['width'],p.frame['height'])==(WIDTH,HEIGHT),'Unexpected client size '+str(p.state()))
                            yield p
                        finally:ctx.close()

                    observe_closed_save=verify_resume and (private/'closed-save-proof.json').is_file()
                    with session(observe_closed_save) as p:
                        if verify_resume:
                            from resume_receipts import verify_observed_reopen
                            extras={'private_state':private,'page':p.page} if observe_closed_save else {}
                            verify_observed_reopen(out, dict(p.frame), dict(p.save), source, package_identity, **extras)
                        p.log('start',p.state())
                        ledger_path=private/'journey-origin.json'
                        if not ledger_path.exists():
                            atomic(ledger_path,{'identity':identity,'startedUnnamed':not p.save.get('PlayerName') and p.frame['bastion']==1,'milestones':{}})
                        ledger=read(ledger_path)
                        need(ledger['identity']==identity,'Milestones belong to another build')
                        def checkpoint(label,sha):
                            ledger['milestones'][label]={'sha256':sha,'tier':p.frame['bastion'],'utc':stamp()}
                            atomic(ledger_path,ledger)
                        p.checkpoint=checkpoint
                        receipt['status']=Route(p).tour(stop)
                        receipt['lastState']=p.state()
                        p.page.wait_for_timeout(2500)
                        if receipt['status']=='IV_SELECTOR_CHOICE_OBSERVED':
                            chosen=(p.save['PlayerName'],p.save['ChapterThree']['DevelopmentPriority'])
                        if receipt['status']=='V_OBJECTIVES_COMPLETE':
                            before=completion_snapshot(p)
                            revision=p.frame['revision']
                    if receipt['status']=='IV_SELECTOR_CHOICE_OBSERVED':
                        with session() as reopened:
                            need(reopened.frame['bastion']==4 and (reopened.save['PlayerName'],
                                 reopened.save['ChapterThree']['DevelopmentPriority'])==chosen,'IV choice lost after reopening')
                            reopened.record('iv-production-reopened')
                        receipt.update(status='IV_SELECTOR_REOPENED',continuousJourneyVerified=False)
                    if receipt['status']=='V_OBJECTIVES_COMPLETE':
                        with session() as reopened:
                            reopened.wait(lambda:reopened.frame.get('objective')=='b5.complete','reopen completed chapter',80)
                            need(completion_snapshot(reopened)==before,'Reopened canonical save differs')
                            need(reopened.frame['revision']>=revision,'Reopened revision regressed')
                            reopened.record('v-objectives-reopened')
                            receipt['reopenedState']=reopened.state()
                            receipt['reopenedPriority']=reopened.save['ChapterThree']['DevelopmentPriority']
                        receipt['milestones']=ledger['milestones']
                        continuous=continuous_origin(ledger)
                        receipt['continuousJourneyVerified']=continuous
                        receipt['status']='CONTINUOUS_I_V_REOPENED' if continuous else 'PARTIAL_V_REOPENED'
            finally:server.shutdown()
    except Exception as exc:
        if receipt is not None:receipt.update(status='INCOMPLETE',error=str(exc))
        raise
    finally:
        if receipt is not None:
            receipt['ended']=stamp();atomic(out/'receipt.json',receipt)
    return receipt

def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--package',required=True,type=Path);p.add_argument('--source',required=True)
    p.add_argument('--private-state',required=True,type=Path);p.add_argument('--output',required=True,type=Path)
    p.add_argument('--port',type=int,default=8211)
    p.add_argument('--stop',choices=['sawmill','ii','iii','iv','council','v'],default='v')
    p.add_argument('--software',action='store_true')
    p.add_argument('--verify-resume',action='store_true',help='Require an authenticated live checkpoint before resuming input')
    p.add_argument('--iv-profile-backup',type=Path,help='Offline original Chromium profile backup for the separate --stop council check')
    a=p.parse_args()
    if a.iv_profile_backup:
        need(a.stop=='council','IV backup is only for the separate council check')
        old=a.iv_profile_backup.resolve()
        for other in (a.private_state.resolve(),a.output.resolve()):
            need(old!=other and not old.is_relative_to(other) and not other.is_relative_to(old),'Keep the original IV backup isolated')
    m=read(a.package/'manifest.json');site=a.package/'player'
    need(re.fullmatch('[a-f0-9]{40}',a.source) and m['source']==a.source and m['target']=='WebGL' and m['status']=='PRIVATE_PACKAGE_VERIFIED','Private canonical receipt required')
    measured=measure(site)
    need(all(m[k]==v for k,v in measured.items()),'Private player bytes differ')
    need(not (a.private_state.resolve()==a.output.resolve() or a.private_state.resolve().is_relative_to(a.output.resolve()) or a.output.resolve().is_relative_to(a.private_state.resolve())),'Separate private profile from exportable evidence')
    r=exercise(site,a.source,digest(a.package/'manifest.json'),a.output,a.private_state,a.port,a.stop,a.software,a.iv_profile_backup,a.verify_resume)
    need(measure(site)==measured,'Package identity changed')
    print(r['status'])
    if r['status']=='CONTINUOUS_I_V_REOPENED':return 0
    return 3 if r['status']=='IV_PRIORITY_REQUIRES_REVIEW' else 4
if __name__=='__main__':raise SystemExit(main())
