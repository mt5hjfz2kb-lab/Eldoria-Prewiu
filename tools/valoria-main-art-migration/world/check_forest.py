from pathlib import Path
import collections, hashlib, json, struct, subprocess, zipfile
import numpy as np
from scipy.spatial.transform import Rotation
import argparse
args=argparse.ArgumentParser()
for key in ('original','candidate','main_inventory'):args.add_argument(key,type=Path)
a=args.parse_args()
original=a.original;candidate=a.candidate;inventory_zip=a.main_inventory
def gitsha(b):
 return hashlib.sha1(b'blob '+str(len(b)).encode()+b'\0'+b).hexdigest()
def compute(file, expected):
 b=file.read_bytes();assert gitsha(b)==expected
 length=struct.unpack_from('<I',b,12)[0];d=json.loads(b[20:20+length]); data=memoryview(b)[28+length:]
 names={};bounds={};local={};nodes={}; query=('Pilot_Pine','BLD_ForestMass_')
 def loadmesh(idx):
  if idx not in local:
   mins=[];maxs=[]
   for prim in d['meshes'][idx]['primitives']:
    a=d['accessors'][prim['attributes']['POSITION']];w=d['bufferViews'][a['bufferView']]
    pos=np.ndarray((a['count'],3),dtype='<f4',buffer=data,offset=w.get('byteOffset',0)+a.get('byteOffset',0),strides=(w.get('byteStride',12),4))
    ix=d['accessors'][prim['indices']]; iv=d['bufferViews'][ix['bufferView']]
    indices=np.frombuffer(data,{5121:'u1',5123:'<u2',5125:'<u4'}[ix['componentType']],ix['count'],iv.get('byteOffset',0)+ix.get('byteOffset',0))
    verts=pos[indices];mins.append(verts.min(axis=0));maxs.append(verts.max(axis=0))
   local[idx]=np.array((np.min(mins,axis=0),np.max(maxs,axis=0)),dtype='<f4')
  return local[idx]
 def walk(i,parent):
  n=d['nodes'][i];name=n['name'];m=np.eye(4);m[:3,:3]=Rotation.from_quat(n.get('rotation',[0,0,0,1])).as_matrix()@np.diag(n.get('scale',[1,1,1]));m[:3,3]=n.get('translation',[0,0,0]);m=parent@m;assert 'matrix' not in n
  if name.startswith(query):
   assert name not in nodes;lo,hi=loadmesh(n['mesh'])
   assert np.all(lo<hi)
   center=np.add(lo,hi)*.5;ext=np.subtract(hi,lo)*.5
   # Retain all transform entries + exact local bounds; equivalence is independent of root handedness.
   wc=m[:3,:3]@center+m[:3,3];we=np.abs(m[:3,:3])@ext
   close=min(1.,9.12/(2*max(we[0],we[2])));foot=wc[1]-we[1]
   wc=m[:3,:3]@(center*close)+m[:3,3];we*=close;wc[1]+=foot-(wc[1]-we[1])
   nodes[name]=(lo.tobytes()+hi.tobytes(),m.astype('<f8').tobytes(),np.stack([wc-we,wc+we]).astype('<f8').tobytes())
   names[name]=[d['materials'][pr['material']]['name'] for pr in d['meshes'][n['mesh']]['primitives']]
  for ch in n.get('children',[]):walk(ch,m)
 for i in d['scenes'][d['scene']]['nodes']:walk(i,np.diag([1.,1.,-1.,1.]))
 return nodes,names
orig='56b812b530d3f0b8f27e7cd80ce3ddbd972755a2';cand='9b276dd984d67c6dbc0abba4dd0db00316e56e8e'
a,am=compute(original,orig);b,bm=compute(candidate,cand)
assert a.keys()==b.keys() and a==b
assert all(any(s.startswith('Player broadleaf crown shade ') for s in am[n])==any(s.startswith('Player broadleaf crown shade ') for s in bm[n]) for n in a)
def digest(table,idx):
 h=hashlib.sha256()
 for n in sorted(table):h.update(n.encode()+b'\0'+table[n][idx])
 return h.hexdigest()
with zipfile.ZipFile(inventory_zip) as z:
 path=next(k for k in z.namelist() if k.endswith('world-preset-0-390x844.inventory.json'))
 inv=json.loads(z.read(path))
 import re
 observed=[re.sub(r'\[\d+\]$','',r['path'].split('/')[-1]) for r in inv['renderers']]
 observed=[n for n in observed if n.startswith(('Pilot_Pine','BLD_ForestMass_'))]
 assert sorted(observed)==sorted(a)
print(json.dumps(dict(main='d74f1a29d5472e9037d8534142768d4c13667ddd',mainGLB=orig,candidateGLB=cand,mainNativeInventory=path,mainNativeRun=46192543201,mainNativeSourceCommit=inv['sourceCommit'],mainNativeRendererNamesMatched=len(observed),pilotPines=sum(n.startswith('Pilot_Pine') for n in a),forestMass=sum(n.startswith('BLD_ForestMass_') for n in a),perNameLocalIndexedMinMaxSHA256=digest(a,0),perNameWorldTransformsSHA256=digest(a,1),perNamePostLodBoundsSHA256=digest(a,2),broadleafMaterialVisibilityPredicateIdentical=True,candidateNative=False),indent=2))
