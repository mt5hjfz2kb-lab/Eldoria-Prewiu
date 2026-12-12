"""Independently authenticate and compare the 22 paired advanced Unity states."""
import argparse
import hashlib
import json
from pathlib import Path
import re

LABELS = ('city-level-4', 'city-level-5', 'bastion-before-priority',
          'council-before-priority', 'objective-expanded', 'world-preset-2',
          'world-preset-1', 'world-preset-0', 'three-active-marches', 'regional-boar', 'regional-spawnling')
STATES = {f'real-unity-{name}-{size}' for name in LABELS for size in ('390x844', '844x390')}
CONDITIONS = ('suite', 'state', 'camera', 'scene', 'unity', 'graphicsDevice',
              'width', 'height', 'editorWidth', 'editorHeight', 'mode')
KIT = ('driverSha256', 'cityProbeSha256', 'probeSha256', 'launcherSha256', 'projectVersion')
CONTROL = ('interactable', 'effectiveInteractable', 'navigation', 'events', 'anchorMin', 'anchorMax', 'pivot')
GEOMETRY = ('anchoredPosition', 'sizeDelta', 'screenCorners')


def need(ok, message):
    if not ok:
        raise ValueError(message)


def read(p):
    return json.loads(p.read_text(encoding='utf-8-sig'))


def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()


def load(root, source, target):
    m = read(root/'manifest.json')
    p = read(root/'capture-source.json')
    need(re.fullmatch('[a-f0-9]{40}', source) and m['sourceCommit'] == p['source'] == source
         and p['target'] == target and m['status'] == 'CAPTURED', 'Invalid capture identity')
    r = m['runs']['advanced']
    need(r['exit'] == 0 and not r['missingExpected'] and len(r['samples']) == len(STATES)
         and {s['state'] for s in r['samples']} == STATES, 'Incomplete advanced matrix')
    result = {}
    for s in r['samples']:
        base = root/'advanced'/s['state']
        ip = base.with_suffix('.inventory.json')
        png = base.with_suffix('.png')
        need(sha(ip) == s['inventorySha256'] and sha(png) == s['screenshotSha256'],
             f'Altered screenshot or inventory: {base.name}')
        x = read(ip)
        q = read(base.with_suffix('.sample.json'))
        need(x['sourceCommit'] == q['sourceCommit'] == source and x['state'] == q['state'] == s['state']
             and (x['width'],x['height']) == (q['editorWidth'],q['editorHeight'])
             and (q['width'],q['height']) == (s['width'],s['height'])
             and x['frame']==q['frame'] and q['screenshotSha256']==s['screenshotSha256'],
             'Unmatched frame metadata')
        result[s['state']] = x,q
    return m,p,result


def ui_key(r):
    return re.sub(r'\[\d+\]', '', r['path']),r['component'],r['componentOrdinal']


def spatial_key(r):
    return r['key'],r['kind'],r['ordinal']


def active_ui(r):
    return r['activeInHierarchy'] and r['enabled']


def active_spatial(r):
    return r['active'] and r['enabled']


def indexed(rows, key, predicate):
    out = {}
    for r in rows:
        if not predicate(r):
            continue
        k = key(r)
        need(k not in out, f'Ambiguous identity {k}')
        out[k] = r
    return out


def compare_rows(a,b,fields):
    diffs = []
    for k in sorted(a.keys() | b.keys()):
        if k not in a or k not in b:
            diffs.append({'identity': k, 'missing': 'main' if k not in a else 'candidate'})
            continue
        changed = {f: [a[k][f],b[k][f]] for f in fields if a[k][f] != b[k][f]}
        if changed:
            diffs.append({'identity': k,'changes': changed})
    return diffs


def near(a,b,tolerance):
    if type(a) is not type(b):
        return False
    if isinstance(a,dict):
        return a.keys() == b.keys() and all(near(a[k],b[k],tolerance) for k in a)
    if isinstance(a,list):
        return len(a) == len(b) and all(near(x,y,tolerance) for x,y in zip(a,b))
    if isinstance(a,float):
        return abs(a-b) <= tolerance
    return a == b


def spatial_diffs(a,b):
    # Preserve exact integer fields (notably layer, collider masks, and counts).
    # 0.0001 world-unit float precision accommodates Unity float32 roundoff.
    raw = compare_rows(a,b,sorted(set(next(iter(a.values()),{})) | set(next(iter(b.values()),{}))))
    material = [d for d in raw if 'missing' in d or any(not near(*v,1e-4) for v in d['changes'].values())]
    return raw, material


def compare(main,candidate,baseline_sha,candidate_sha):
    am,ap,a = load(main,baseline_sha,'main')
    bm,bp,b = load(candidate,candidate_sha,'integration')
    need(baseline_sha != candidate_sha and ap['requestCommit'] == bp['requestCommit'] == candidate_sha
         and ap['run'] == bp['run'] and ap['attempt'] == bp['attempt'], 'Captures are not from one candidate run')
    need(all(am[k] == bm[k] for k in KIT), 'Measurement kit differs')
    result = {'main':baseline_sha,'candidate':candidate_sha,'run':ap['run'],'states':{},'failed':False}
    for s in sorted(STATES):
        x,q = a[s]; y,r = b[s]
        need(all(q[k] == r[k] for k in CONDITIONS), 'Unmatched conditions '+s)
        ac,bc = (indexed(d['controls'],ui_key,active_ui) for d in (x,y))
        row = {'controls': [len(ac),len(bc)], 'controlContract':compare_rows(ac,bc,CONTROL),
               'controlGeometryRaw':compare_rows(ac,bc,GEOMETRY)}
        for group in ('cameras','canvases','raycasters'):
            i,j = (indexed(d[group],ui_key,active_ui) for d in (x,y))
            fields = ('view','projection','orthographicSize','cullingMask','orthographic') if group=='cameras' else ()
            if group=='canvases': fields=('renderMode','sortingOrder','targetDisplay','scaleFactor')
            row[group] = compare_rows(i,j,fields)
        for group in ('hotspots','colliders3D'):
            i,j = (indexed(d[group],spatial_key,active_spatial) for d in (x,y))
            row[group+'Raw'],row[group+'Material'] = spatial_diffs(i,j)
        # Do not claim that projected polylines imply actual rendered routes.
        i,j = (indexed(d['projectedMarchRoutes'],spatial_key,lambda _:True) for d in (x,y))
        row['routePoints'] = compare_rows(i,j,('pointsReadable','projectedCanvasPoints'))
        if 'three-active-marches' in s:
            need(sum(len(v['projectedCanvasPoints'])>=2 for v in i.values()) == 3
                 and sum(len(v['projectedCanvasPoints'])>=2 for v in j.values()) == 3,
                 'Three projected polylines missing')
        # Strict diagnostic of the matched camera, retaining every raw delta.
        row['cameraMaterial'] = [d for d in row['cameras'] if 'missing' in d or
                                 any(not near(*v,1e-4) for v in d['changes'].values())]
        row['failed'] = any(row[k] for k in ('controlContract','cameraMaterial','canvases','raycasters',
                                               'hotspotsMaterial','colliders3DMaterial','routePoints'))
        result['failed'] |= row['failed']
        result['states'][s] = row
    result['limitation'] = 'Raw control geometry remains for review, including time-dependent medallion animation. Not an interaction, GPU, artwork, or device acceptance certificate.'
    return result


def main():
    p=argparse.ArgumentParser(description=__doc__)
    for key in ('main','candidate','output'):p.add_argument(key,type=Path)
    p.add_argument('--baseline-sha',required=True);p.add_argument('--candidate-sha',required=True)
    a=p.parse_args()
    need(not a.output.exists(),'Use a new report path')
    result=compare(a.main,a.candidate,a.baseline_sha,a.candidate_sha)
    a.output.write_text(json.dumps(result,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')
    return int(result['failed'])


if __name__ == '__main__':
    raise SystemExit(main())
