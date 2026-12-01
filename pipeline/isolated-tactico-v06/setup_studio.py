#!/usr/bin/env python3
"""One-time installation and local rendering. No YouTube credentials or automatic upload."""
import argparse,hashlib,json,os,subprocess,sys,urllib.request,venv
from pathlib import Path
B=Path(__file__).resolve().parent
P=argparse.ArgumentParser();P.add_argument('--setup-only',action='store_true');P.add_argument('--voice',default='em_alex');P.add_argument('--test',action='store_true');a=P.parse_args()
if not (3,10)<=sys.version_info[:2]<(3,14):raise SystemExit('Utiliza Python 3.10, 3.11, 3.12 o 3.13 (64 bits).')
if sys.maxsize<2**32:raise SystemExit('Se necesita Python de 64 bits.')
V=B/'.venv';python=V/('Scripts/python.exe' if os.name=='nt' else 'bin/python')
def run(c):subprocess.run([str(x) for x in c],check=True,cwd=B)
def fetch(url,dest):
 if dest.is_file() and dest.stat().st_size>10000:return
 print('Descargando',dest.name,flush=True);p=dest.with_suffix(dest.suffix+'.part')
 try:
  req=urllib.request.Request(url,headers={'User-Agent':'Mozilla/5.0 (Tactico Studio)'})
  with urllib.request.urlopen(req,timeout=120) as r,p.open('wb') as f:
   size=0
   while chunk:=r.read(1024*1024):
    size+=len(chunk)
    if size>600*1024*1024:raise RuntimeError('Descarga excede 600 MiB')
    f.write(chunk)
  if p.stat().st_size<10000:raise RuntimeError('Descarga incompleta')
  p.replace(dest)
 finally:
  if p.exists():p.unlink()
if not python.is_file():venv.EnvBuilder(with_pip=True).create(V)
run([python,B/'preflight.py'])
marker=V/'tactico-deps-v3.txt'
if not marker.exists():
 run([python,'-m','pip','install','-r',B/'requirements.txt']);marker.write_text('v1',encoding='utf-8')
models=B/'voices';models.mkdir(exist_ok=True)
release='https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.1/'
expected={'kokoro-v1.0.onnx':'beb0d1848dee9a49da392cc3df26958d46cfa35d321edf434f52949153f0df3a','voices-v1.0.bin':'bca610b8308e8d99f32e6fe4197e7ec01679264efed0cac9140fe9c29f1fbf7d'}
prov=[]
for name in ['kokoro-v1.0.onnx','voices-v1.0.bin']:
 dest=models/name;fetch(release+name,dest);h=hashlib.sha256()
 with dest.open('rb') as f:
  while c:=f.read(1024*1024):h.update(c)
 if h.hexdigest()!=expected[name]:raise RuntimeError('SHA-256 inesperado para '+name+'; no usar este modelo. Revisa la versión de la publicación y borra la descarga antes de volver a probar.')
 prov.append({'file':name,'url':release+name,'sha256_local':h.hexdigest()})
(models/'provenance.json').write_text(json.dumps(prov,indent=2),encoding='utf-8')
if a.setup_only:print('Instalación finalizada. No se ha renderizado.');raise SystemExit(0)
if a.test:
 target=B/'PRUEBA_NO_PUBLICAR.mp4';run([python,B/'render.py','--voice',a.voice,'--with-broll','--limit','1','--width','960','--fps','12','--output',target])
else:
 target=B/'Expediente_001_CANDIDATO.mp4';run([python,B/'render.py','--voice',a.voice,'--with-broll','--output',target])
run([python,B/'qa.py',target]+([] if a.test else ['--production']))
if a.test:
 qa=json.loads(target.with_suffix('.qa.json').read_text(encoding='utf-8'));meta=qa.get('render_manifest') or {}
 if not (qa['technical_pass'] and qa['loudness_pass'] and qa['manifest_matches_video'] and qa['credits_match'] and all(qa['provenance_match'].values()) and not meta.get('preview') and not meta.get('fixture') and meta.get('stock_seconds',0)>0):
  raise SystemExit('La prueba con voz y metraje reales no satisface los controles de integridad y audio.')
run([python,B/'review_sheet.py',target,'--samples','4' if a.test else '24']);print('\nArchivo generado:',target,'\nRevisar el vídeo y las licencias. No se ha subido a YouTube.',flush=True)
