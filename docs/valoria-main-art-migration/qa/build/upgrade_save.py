"""Read an existing IndexedDB copy with two authenticated players at the same origin."""
from pathlib import Path
from historical_archive import ZIP_SHA, member_map, validate
import argparse,hashlib,json,os,shutil,sys,tempfile,threading,zipfile
from contextlib import contextmanager
from http.server import ThreadingHTTPServer
from functools import partial
from urllib.parse import unquote,urlsplit
def digest_file(f):return hashlib.file_digest(f,'sha256').hexdigest()
def digest(path):
    with path.open('rb') as f:return digest_file(f)
def tree(path):
    return {p.relative_to(path).as_posix():digest(p) for p in sorted(path.rglob('*')) if p.is_file()}
def historical(site,archive):
    transport=validate(archive)
    files={name: row[1] for name,row in member_map().items()}
    if transport=="verified-zip" or site.resolve()!=archive.resolve():
        if tree(site)!=files:raise ValueError("Served historical member bytes differ")
    source=json.loads((site/'release-identity.json').read_text())['source_sha']
    if source!="a2e956e11bc837a081c3eab1eb05c8ff094f4e05":raise ValueError("Historical source mismatch")
    return site,source,ZIP_SHA,files
def candidate(package,source,identity):
    m=package/'manifest.json';assert digest(m)==identity
    data=json.loads(m.read_text(encoding='utf-8-sig'))
    assert source!='a2e956e11bc837a081c3eab1eb05c8ff094f4e05'
    assert (data['source'],data['target'],data['status'])==(source,'WebGL','PRIVATE_PACKAGE_VERIFIED')
    site=package/'player';files={r['name']:r['sha256'] for r in data['files']}
    assert len(files)==len(data['files']) and files==tree(site)
    assert data['packageBytes']==sum(row['bytes'] for row in data['files'])
    assert all((site/row['name']).stat().st_size==row['bytes'] for row in data['files'])
    return site,source,identity,files
PRIOR_SOURCE='4bc0b5535caaaacdea57b2fd098ef5315e885954'
PRIOR_MANIFEST='7d9e7a711bb2f93fdbf6b458e29376eef979d1eee5da6fdc9762e8d7c024add5'

def summary(p):
    return {'playerIdHash':hashlib.sha256(str(p.save.get('PlayerId','')).encode()).hexdigest(),'name':p.save.get('PlayerName',''),
            'sawmill':p.frame['sawmill'],'revision':p.frame['revision'],'wood':p.frame['wood'],'bastion':p.frame['bastion'],
            'forestRemaining':p.save.get('ForestRemaining'),'objective':p.frame['objective'],'march':p.frame['march']}
def retained(previous,current):
    for key in ('playerIdHash','name','sawmill','bastion'):assert current[key]==previous[key],key
    assert current['wood']>=previous['wood'] and current['revision']>=previous['revision']
@contextmanager
def historical_name_layout():
    # The caller selects the integrated name controls for the new package.
    # Authenticate and create the old player with the historical coordinates.
    key='VALORIA_QA_INTEGRATED_NAME_LAYOUT'
    previous=os.environ.pop(key,None)
    try:
        yield
    finally:
        if previous is None:
            os.environ.pop(key,None)
        else:
            os.environ[key]=previous

def main(a):
    from webgl_journey import Player,Route,sync_playwright,WIDTH,HEIGHT,find_browser
    from webgl_player import PlayerFiles
    orig=candidate(a.prior_package,PRIOR_SOURCE,PRIOR_MANIFEST) if a.prior_package else historical(a.site,a.archive)
    target=candidate(a.package,a.source,a.manifest) if a.package else orig
    a.out.mkdir(exist_ok=False)
    temp=a.work
    profile=temp/'resumed-profile'
    seed=a.original_profile or temp/'historical-profile'
    db=Path('Default/IndexedDB/http_127.0.0.1_8198.indexeddb.leveldb')
    src=seed/db
    report={'status':'INCOMPLETE','origin':'http://127.0.0.1:8198','historicalSource':orig[1],'historicalIdentitySha256':orig[2],
            'historicalTransport':'verified-prior-package' if a.prior_package else ('verified-zip' if a.archive.is_file() else 'verified-extracted-members'),
            'targetSource':target[1],'targetIdentitySha256':target[2],'samePlayerControl':orig==target,'sessions':[]}
    if not a.prior_package:report['historicalZipSha256']=orig[2]
    receipt=a.out/'observation.json'
    with sync_playwright() as w:
        exe=a.browser or find_browser(w);assert exe
        @contextmanager
        def session(label,build,profile_path,creating=False):
            site,source,ident,files=build
            session={'label':label,'source':source,'identity':ident,'wasm':{},'diagnostics':[]}
            report['sessions'].append(session)
            class Handler(PlayerFiles):
                def end_headers(self):
                    self.send_header('Cache-Control','no-store');super().end_headers()
            with ThreadingHTTPServer(('127.0.0.1',8198),partial(Handler,directory=str(site))) as server:
                t=threading.Thread(target=server.serve_forever,daemon=True);t.start()
                ctx=None
                try:
                    ctx=w.chromium.launch_persistent_context(str(profile_path),executable_path=str(exe),viewport={'width':WIDTH,'height':HEIGHT},device_scale_factor=1,service_workers='block',args=['--enable-webgl','--disable-dev-shm-usage','--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader'])
                    ctx.route('**/*',lambda r:r.continue_() if r.request.url.startswith((report['origin']+'/','data:','blob:')) else r.abort())
                    pg=ctx.pages[0] if ctx.pages else ctx.new_page();p=Player(pg,a.out)
                    cdp=ctx.new_cdp_session(pg);cdp.send('Network.enable');cdp.send('Network.setCacheDisabled',{'cacheDisabled':True})
                    if 'id="play"' not in (site/'index.html').read_text(encoding='utf-8-sig'):
                        cdp.send('Network.setUserAgentOverride',{'userAgent':pg.evaluate('navigator.userAgent')+' Mobile Android'})
                    pg.on('console',p.receive)
                    pg.on('console',lambda m:session['diagnostics'].append(m.text[:220]) if m.type=='error' and len(session['diagnostics'])<8 else None)
                    pg.on('crash',lambda _:p.failures.append('Renderer crashed'))
                    pg.on('pageerror',lambda e:p.failures.append(str(e)[:200]))
                    def response(r):
                        name=unquote(urlsplit(r.url).path.lstrip('/'))
                        if '.wasm' in name and r.status==200 and name in files:session['wasm'][name]=files[name]
                    pg.on('response',response)
                    pg.goto(report['origin']+'/?eldoriaPlaytest=1',wait_until='domcontentloaded',timeout=120000)
                    if pg.locator('#play').count():pg.locator('#play').click()
                    p.wait(lambda:p.frame.get('ready') and (creating or p.save.get('PlayerName')),'resume real player/save',300)
                    assert session['wasm'] and p.frame['clock']=='SystemClock' and p.frame['timeScale']==1
                    session['before']=summary(p);receipt.write_text(json.dumps(report,indent=2))
                    yield p
                    session['after']=summary(p)
                finally:
                    if ctx:ctx.close()
                    server.shutdown();t.join()
                    receipt.write_text(json.dumps(report,indent=2))
        if not a.original_profile:
            with session('historical-create',orig,seed,creating=True) as p:
                if p.save.get('PlayerName') or p.frame['sawmill'] or p.frame['bastion']!=1:
                    raise ValueError('Historical game did not start fresh')
                with historical_name_layout():
                    Route(p).tour('sawmill')
                p.wait(lambda:p.frame['sawmill']==1 and p.save['SawmillLevel']==1,'saved historical sawmill')
                p.page.wait_for_timeout(2800)
        assert src.is_dir() and all(not p.is_symlink() for p in src.rglob('*'))
        baseline=tree(src)
        dest=profile/db
        shutil.copytree(src,dest)
        assert baseline==tree(dest)
        with session('historical',orig,profile) as p:
            before=summary(p);assert before['name']=='Valoria QA' and before['sawmill']>=1 and before['bastion']>=1
        with session('target-action',target,profile) as p:
            retained(before,summary(p));r=Route(p);r.story()
            p.click(266,760)
            p.wait(lambda:p.frame['inWorld'],'open world from Main exploration button',60)
            r.story();r.select('forest-valoria')
            pre=summary(p);assert pre['forestRemaining']>0 and pre['march']=='idle';r.action()
            p.wait(lambda:p.frame['march']!='idle','visible march dispatched')
            report['action']={'id':'forest-valoria','before':pre,'dispatched':summary(p)}
            p.wait(lambda:p.frame['march']=='idle' and p.frame['wood']>=pre['wood']+min(36,pre['forestRemaining']) and p.frame['revision']>pre['revision'],'completed harvest',180)
            returned=summary(p);report['action']['returned']=returned;p.page.wait_for_timeout(2800)
            assert returned['forestRemaining']<pre['forestRemaining']
        with session('target-restored',target,profile) as p:
            retained(returned,summary(p))
            assert p.save['ForestRemaining']==returned['forestRemaining'] and p.frame['march']=='idle'
        assert tree(src)==baseline
        report['originalDatabaseUnchanged']=True;report['status']='SAME_BUILD_CONTROL_ONLY' if orig==target else 'EXISTING_SAVE_UPGRADE_PASSED'
        receipt.write_text(json.dumps(report,indent=2));print(report['status'])
if __name__=='__main__':
    p=argparse.ArgumentParser()
    for key in ('qa','site','archive','prior-package','original-profile','out','browser','package'):p.add_argument('--'+key,type=Path,required=key not in ('browser','package','archive','prior-package','original-profile','site','qa'))
    p.add_argument('--source');p.add_argument('--manifest');a=p.parse_args()
    if bool(a.archive)==bool(a.prior_package):p.error('Choose one historical player')
    if a.package and (not a.source or not a.manifest):p.error('Candidate requires exact source and manifest digest')
    if not __debug__:p.error('Optimized Python disables assertions')
    sys.path.insert(0,str((a.qa or Path(__file__).parent).resolve()))
    with tempfile.TemporaryDirectory(prefix='eldoria-save-qa-') as work:
        a.work=Path(work)
        if not a.site and not a.prior_package:
            if a.archive.is_dir():
                a.site=a.archive
            else:
                validate(a.archive)
                a.site=a.work/'historical-player'
                with zipfile.ZipFile(a.archive) as archive:archive.extractall(a.site)
        main(a)
