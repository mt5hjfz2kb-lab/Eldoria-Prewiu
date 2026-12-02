"""Read exact hashed historical city inventories; diagnose, never certify."""
import argparse, collections, hashlib, json, math, zipfile
from pathlib import Path
import orjson

IDS=('overview','bastion','sawmill','barracks','granary','stoneworks')
STATES={f'real-unity-contract-{n}-{i}-{s}' for n in range(1,6) for i in IDS for s in ('390x844','844x390')}
FIELDS=('controls','graphics','raycasters','cameras','canvases','renderers','loadedEditorObjects')
GEOMETRY=('screenCorners','anchorMin','anchorMax','pivot','sizeDelta','anchoredPosition')

def sha(b):return hashlib.sha256(b).hexdigest()
def read(z,n):return orjson.loads(z.read(n).removeprefix(b'\xef\xbb\xbf'))
def need(ok,msg):
    if not ok:raise ValueError(msg)

def key(r):return r['path'],r['component'],r['componentOrdinal']
def index(rows):
    out={key(r):r for r in rows};need(len(out)==len(rows),'duplicate component identity');return out

def active(r):return r['activeInHierarchy'] and r['enabled']

def delta(a,b):
    if type(a) in (float,int) and type(b) in (float,int):
        need(math.isfinite(a) and math.isfinite(b),'nonfinite geometry');return abs(a-b)
    if isinstance(a,dict) and isinstance(b,dict) and a.keys()==b.keys():return max((delta(a[k],b[k]) for k in a),default=0)
    if isinstance(a,list) and isinstance(b,list) and len(a)==len(b):return max((delta(x,y) for x,y in zip(a,b)),default=0)
    return 0 if type(a)==type(b) and a==b else math.inf

def inventory(raw):
    # Unity JsonUtility pretty-prints top-level fields at 4-space indentation.
    # Avoid allocating the multi-gigabyte repeated material binding trees.
    # Full member hash checked first, and each required array parsed normally.
    tokens=[b'\n    "'+k.encode()+b'": ' for k in FIELDS]
    pos=[raw.rfind(t) for t in tokens]
    need(pos==sorted(set(pos)) and min(pos)>=0 and all(raw.count(t,pos[0])==1 for t in tokens),'unexpected inventory layout')
    out={}
    for i,k in enumerate(FIELDS[:-1]):
        part=raw[pos[i]+len(tokens[i]):pos[i+1]].rstrip()
        need(part.endswith(b','),'unexpected inventory field delimiter')
        out[k]=orjson.loads(part[:-1]);need(isinstance(out[k],list),'array expected')
    # small metadata header before first asset-binding array
    marker=b'\n    "graphicBindings": '
    end=raw.find(marker);need(end>0 and raw.count(marker)==1,'missing header')
    out['header']=orjson.loads(raw[:end].rstrip().removesuffix(b',')+b'}')
    return out

def prepare(path,digest,source):
    with path.open('rb') as f:actual=hashlib.file_digest(f,'sha256').hexdigest()
    need(actual==digest,'ZIP digest mismatch')
    z=zipfile.ZipFile(path);need(len(z.namelist())==len(set(z.namelist())),'duplicate ZIP path')
    m=read(z,'manifest.json');need(m['sourceCommit']==source and m['status']=='CAPTURED' and set(m['runs'])=={'city-contract'},'source/manifest mismatch')
    r=m['runs']['city-contract'];samples={s['state']:s for s in r['samples']};need(set(samples)==STATES and len(r['samples'])==60 and r['exit']==0 and not r['missingExpected'],'incomplete matrix')
    return z,m,samples

def get(z,s,source,entry):
    p='city-contract/'+s;raw=z.read(p+'.inventory.json');need(sha(raw)==entry['inventorySha256'],'inventory hash mismatch '+s)
    a=inventory(raw);h=a['header'];sample=read(z,p+'.sample.json');need((h['sourceCommit'],h['state'],h['frame'],h['scene'],h['width'],h['height'])==(source,s,sample['frame'],sample['scene'],sample['editorWidth'],sample['editorHeight']),'inventory identity mismatch '+s)
    need(sample['sourceCommit']==source and sample['state']==s and (sample['width'],sample['height'])==(entry['width'],entry['height']),'sample mismatch');return a

def route(a):
    canvas={r['path']:r for r in a['canvases']}; ray={r['path']:r for r in a['raycasters']}
    g=collections.defaultdict(list)
    for r in a['graphics']:g[r['path']].append(r)
    def owner(path):
        paths=[p for p in canvas if path==p or path.startswith(p+'/')];return max(paths,key=len) if paths else ''
    def routed(c):
        path=owner(c['path']);return bool(path and active(canvas[path]) and path in ray and active(ray[path]))
    return {key(c):(routed(c), bool(c['effectiveInteractable'] and routed(c)), tuple(sorted((r['component'],r['componentOrdinal'],r['canvas'],r['activeInHierarchy'],r['enabled'],r['raycastTarget'],r['culled']) for r in g[c['targetGraphic']]))) for c in a['controls']}

def compare(a,b):
    x,y=index(a['controls']),index(b['controls']);ra,rb=route(a),route(b)
    common=x.keys()&y.keys();d=[];maxes={k:0 for k in GEOMETRY};counts=collections.Counter();
    for k in sorted(common):
        p,q=x[k],y[k]; diffs={};geom={}
        for f in p.keys()|q.keys():
            if f not in GEOMETRY and (f not in p or f not in q or p[f]!=q[f]):diffs[f]=[p.get(f),q.get(f)]
        for f in GEOMETRY:
            v=delta(p[f],q[f]);need(math.isfinite(v),'geometry shape mismatch '+str(k));maxes[f]=max(maxes[f],v)
            if v>1e-5:geom[f]=v;counts[f]+=1
        if diffs or geom or ra[k]!=rb[k]:d.append({'key':k,'fields':diffs,'geometryAbove1e5':geom,'route': [ra[k],rb[k]],'routedEither':ra[k][1] or rb[k][1]})
    rend=[index(v['renderers']) for v in (a,b)];ractive=[{k for k,r in v.items() if active(r) and not r['forceRenderingOff']} for v in rend]
    rcounts={'total':[len(v) for v in rend],'active':[len(v) for v in ractive],'activeRemoved':len(ractive[0]-ractive[1]),'activeAdded':len(ractive[1]-ractive[0]),'activePainting':[sum('Pintura Valoria' in k[0] for k in v) for v in ractive]}
    return {'controls':[len(x),len(y)],'missing':[list(k) for k in sorted(x.keys()-y.keys())],'added':[list(k) for k in sorted(y.keys()-x.keys())], 'routedInteractable':[sum(v[1] for v in r.values()) for r in (ra,rb)],'routeChanged':sum(ra[k]!=rb[k] for k in common),'functionalFieldChanged':sum(bool(v['fields']) for v in d),'geometryCounts':dict(counts),'geometryMax':maxes,'differences':d,'rendererCounts':rcounts}

def main():
    p=argparse.ArgumentParser();p.add_argument('main',type=Path);p.add_argument('candidate',type=Path);p.add_argument('out',type=Path);p.add_argument('--main-digest',required=True);p.add_argument('--candidate-digest',required=True);p.add_argument('--main-sha',required=True);p.add_argument('--candidate-sha',required=True);a=p.parse_args();need(a.main_sha!=a.candidate_sha,'same source');need(not a.out.exists(),'report exists')
    za,ma,sa=prepare(a.main,a.main_digest,a.main_sha);zb,mb,sb=prepare(a.candidate,a.candidate_digest,a.candidate_sha)
    for k in ('driverSha256','cityProbeSha256','probeSha256','launcherSha256','projectVersion'):need(ma[k]==mb[k],'different measurement kit')
    need(ma['runs']['city-contract']['measurementInputs']==mb['runs']['city-contract']['measurementInputs'],'different inputs')
    out={'status':'DIAGNOSTIC_ONLY','fullParityCertified':False,'baseline':a.main_sha,'candidate':a.candidate_sha,'archiveDigests':[a.main_digest,a.candidate_digest],'states':{}}
    with za,zb:
        for s in sorted(STATES):
            out['states'][s]=compare(get(za,s,a.main_sha,sa[s]),get(zb,s,a.candidate_sha,sb[s]))
    a.out.write_text(json.dumps(out,indent=2,ensure_ascii=False,allow_nan=False)+'\n')
if __name__=='__main__':main()
