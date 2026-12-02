"""Independent diagnostic of portrait contract versus texture representation; never a merge gate."""
import argparse
import hashlib
import io
import json
import math
from pathlib import Path
import zipfile
from PIL import Image

IDS = ('overview', 'bastion', 'sawmill', 'barracks', 'granary', 'stoneworks')
STATES = {f'real-unity-contract-{n}-{i}-{s}' for n in range(1,6) for i in IDS for s in ('390x844','844x390')}
IDENTITY = ('sample','kind','selection','key','bastion','sawmill','barracks','granary','stoneworks','visible')
FUNCTIONAL = ('presenterPresent','imagePresent','visible','targetActive','raycastTarget','scene','rect','corners','mask','orthographic')
ART = ('uv','width','height','view','projection')


def require(ok, message):
    if not ok: raise ValueError(message)


def digest(raw): return hashlib.sha256(raw).hexdigest()


def equal(a,b,tol):
    if type(a) in (int,float) and type(b) in (int,float):
        return math.isfinite(a) and math.isfinite(b) and math.isclose(a,b,abs_tol=tol,rel_tol=0)
    if type(a)!=type(b): return False
    if isinstance(a,dict): return a.keys()==b.keys() and all(equal(a[k],b[k],tol) for k in a)
    if isinstance(a,list): return len(a)==len(b) and all(equal(x,y,tol) for x,y in zip(a,b))
    return a==b


def crop(row,raw):
    with Image.open(io.BytesIO(raw)) as im:
        require(im.size==(row['width'],row['height']), 'Incorrect portrait dimensions')
        mask=im.convert('RGBA').getchannel('A').point(lambda p:255 if p>12 else 0)
    box=mask.getbbox(); require(box is not None,'Empty alpha model')
    w,h=mask.size; u=row['uv']; x,y,uw,uh=(u[k] for k in ('x','y','width','height'))
    require(all(math.isfinite(v) for v in (x,y,uw,uh)) and x>=0 and y>=0 and uw>0 and uh>0 and x+uw<=1 and y+uh<=1,'Invalid UV crop')
    l,t,r,b=x*w,(1-y-uh)*h,(x+uw)*w,(1-y)*h
    safe=(math.ceil(l),math.ceil(t),math.floor(r),math.floor(b))
    require(safe[0]<safe[2] and safe[1]<safe[3],'Empty UV crop')
    outside=mask.histogram()[255]-mask.crop(safe).histogram()[255]
    return {'bbox':box,'uvPixels':[l,t,r,b],'outsideAlphaPixels':outside,
            'minMarginPx':min(box[0]-l,box[1]-t,r-box[2],b-box[3]),
            'cropAspect':(r-l)/(b-t),'screenAspect':row['rect']['width']/row['rect']['height']}


def load(path,expected_hash,sha):
    with path.open('rb') as f: require(hashlib.file_digest(f,'sha256').hexdigest()==expected_hash,'ZIP digest mismatch')
    with zipfile.ZipFile(path) as z:
        names=z.namelist(); require(len(names)==len(set(names)) and z.testzip() is None,'ZIP CRC/duplicate failure')
        def read(name,expected=None):
            raw=z.read(name)
            if expected is not None: require(digest(raw)==expected,'Changed '+name)
            return raw
        def obj(name,expected=None): return json.loads(read(name,expected).decode('utf-8-sig'))
        m=obj('manifest.json'); require(m['sourceCommit']==sha and m['status']=='CAPTURED','Incorrect capture origin')
        run=m['runs']['city-contract']; require(run['exit']==0 and not run['missingExpected'],'Incomplete capture')
        samples={s['state']:s for s in run['samples']}; require(set(samples)==STATES and len(run['samples'])==60,'Incorrect sample matrix')
        read('city-contract.log',run['focusTrace']['logSha256'])
        result={}; crops={}; expected={s+'/'+k for s in STATES for k in ('vigilia','royal')}
        require(set(run['portraits'])==expected,'Incorrect portrait matrix')
        for state,s in samples.items():
            prefix='city-contract/'+state
            f=obj(prefix+'.city-focus.json',s['cityFocusSha256']); sample=obj(prefix+'.sample.json')
            require((f['sourceCommit'],f['sample'],f['frame'],f['scene'])==(sha,state,sample['frame'],sample['scene']),'Unmatched focus observation')
            for k in ('vigilia','royal'):
                key=state+'/'+k; entry=run['portraits'][key]; folder='city-contract/portraits/'
                require(Path(entry['json']).name==entry['json'],'Invalid portrait path')
                row=obj(folder+entry['json'],entry['sha256'])
                require((row['sha'],row['sample'],row['kind'],row['frame'],row['scene'],row['selection'],row['bastion'])==(sha,state,k,f['frame'],f['scene'],f['selected'] or '',f['bastion']),'Unmatched portrait '+key)
                result[key]=row
                if row['visible']:
                    require(Path(entry['png']).name==entry['png']==row['framePng'],'Unmatched portrait PNG')
                    raw=read(folder+entry['png'],entry['pngSha256'])
                    if k=='vigilia': crops[key]=crop(row,raw)
                else: require('png' not in entry,'Unexpected hidden portrait PNG')
        return m,result,crops


def audit(a,b):
    am,ar,ac=a; bm,br,bc=b
    require(am['sourceCommit']!=bm['sourceCommit'],'Expected distinct origins')
    for k in ('projectVersion','driverSha256','cityProbeSha256','probeSha256','launcherSha256'):
        require(am[k]==bm[k],'Unmatched measurement '+k)
    require(am['runs']['city-contract']['measurementInputs']==bm['runs']['city-contract']['measurementInputs'],'Measurement inputs differ')
    diffs={k:[] for k in (*IDENTITY,*FUNCTIONAL,*ART)}
    for key in sorted(ar):
        x,y=ar[key],br[key]
        for k in diffs:
            if k in ('view','projection') and not (x['visible'] or y['visible']): continue
            tol=.002 if k=='view' else 0 if k in IDENTITY else 1e-5
            if not equal(x[k],y[k],tol): diffs[k].append(key)
    def counts(c):
        return {'visible':len(c),'cropped':sum(v['outsideAlphaPixels']>0 for v in c.values()),'minMarginPx':min(v['minMarginPx'] for v in c.values()) if c else None}
    return {'status':'DIAGNOSTIC_ONLY','fullParityCertified':False,'originalGateUnchanged':True,
            'sources':[am['sourceCommit'],bm['sourceCommit']], 'recordCount':len(ar),
            'functionalFields':list(dict.fromkeys((*IDENTITY,*FUNCTIONAL))),'representationFields':list(ART),
            'differences':diffs,'main':counts(ac),'candidate':counts(bc),'mainCrops':ac,'candidateCrops':bc}


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    for k in ('main','candidate','output'): p.add_argument(k,type=Path)
    for k in ('main-sha','candidate-sha','main-digest','candidate-digest'): p.add_argument('--'+k,required=True)
    a=p.parse_args(); result=audit(load(a.main,a.main_digest,a.main_sha),load(a.candidate,a.candidate_digest,a.candidate_sha))
    with a.output.open('x',encoding='utf-8') as f: json.dump(result,f,indent=2,allow_nan=False); f.write('\n')
