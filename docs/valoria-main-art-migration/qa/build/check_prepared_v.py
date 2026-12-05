"""Identify separately seeded Bastion V Play Mode observations. Never certifies a journey."""
import argparse
import hashlib
import json
from pathlib import Path
import struct
import zipfile

def inspect(archive,source,run,target):
    with zipfile.ZipFile(archive) as z:
        def read(name):return json.loads(z.read(name))
        def need(v,msg):
            if not v:raise ValueError(msg)
        need(len(z.infolist())==len(set(z.namelist())),'Repeated member')
        origin=read('capture-source.json')
        manifest=read('manifest.json')
        need(origin['source']==source and str(origin['run'])==str(run) and origin['target']==target,'Unexpected archive identity')
        need(manifest['sourceCommit']==source and manifest['status']=='CAPTURED' and manifest['runs']['advanced']['exit']==0,'Incomplete advanced suite')
        images=[]
        for w,h in ((390,844),(844,390)):
            name=f'real-unity-city-level-5-{w}x{h}'; base='advanced/'+name
            f=read(base+'.city-focus.json');s=read(base+'.sample.json');i=read(base+'.inventory.json');png=z.read(base+'.png')
            need(all(x['sourceCommit']==source for x in (f,s,i)) and f['bastion']==5 and f['ready'] and not f['world'],'Fixture did not reach V')
            need(f['frame']==s['frame']==i['frame'] and f['scene']==s['scene']==i['scene'] and name==s['state']==i['state']==f['sample'],'Different frame or state')
            need('fixture save' in s['mode'] and (f['targetWidth'],f['targetHeight'])==(s['width'],s['height'])==(w,h),'Unexpected capture conditions')
            imagehash=hashlib.sha256(png).hexdigest()
            need(imagehash==s['screenshotSha256'] and png[:8]==b'\x89PNG\r\n\x1a\n' and struct.unpack('>II',png[16:24])==(w,h),'Image does not match manifest')
            images.append({'name':name,'imageSha256':imagehash,'frame':f['frame'],'mode':s['mode'],'editorPixels':[f['editorWidth'],f['editorHeight']],'targetPixels':[w,h]})
    return {'status':'PREPARED_BASTION_V_VIEW_OBSERVED','continuousJourneyVerified':False,'source':source,'run':str(run),'target':target,'images':images}

if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('archive',type=Path);p.add_argument('source');p.add_argument('run');p.add_argument('target',choices=('main','integration'))
    print(json.dumps(inspect(**vars(p.parse_args())),indent=2))
