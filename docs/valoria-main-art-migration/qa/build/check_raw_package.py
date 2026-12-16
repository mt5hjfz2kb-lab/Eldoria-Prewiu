"""Authenticate the raw Unity build and its matching BuildReport before delivery processing."""
from argparse import ArgumentParser
from pathlib import Path
from private_build import BUILDERS, digest, measure, need, read

def verify(root, source, expected):
    manifest=root/'manifest.json'
    need(digest(manifest)==expected, 'Unexpected raw package manifest')
    m=read(manifest)
    need((m['source'],m['target'],m['status'])==(source,'WebGL','PRIVATE_PACKAGE_VERIFIED'),'Invalid raw build identity')
    for label,key in [('packed-assets.json','packedSha256'),('web-build.json','receiptSha256')]:
        need(digest(root/label)==m[key],label+' differs from the pinned raw package')
    packed=read(root/'packed-assets.json');receipt=read(root/'web-build.json')
    need(packed['source']==source and packed['target']=='WebGL' and packed['unity']==m['unityExpected'] and
         len(packed['entries'])==m['packedRows']>0,'Packed assets mismatch')
    need(receipt['source_sha']==source and receipt['scene']==m['scene'] and receipt['status']==BUILDERS['WebGL'][3],
         'Original Unity build receipt mismatch')
    player=root/'player'
    need(player.is_dir(),'Raw Unity player missing')
    measured=measure(player)
    need(m['packageBytes']==measured['packageBytes'] and
         sorted(m['files'],key=lambda row: row['name'])==sorted(measured['files'],key=lambda row: row['name']),
         'Raw Unity player changed')
if __name__=='__main__':
    p=ArgumentParser();p.add_argument('--package',required=True,type=Path);p.add_argument('--source',required=True)
    p.add_argument('--manifest-sha256',required=True)
    a=p.parse_args();verify(a.package,a.source,a.manifest_sha256)
