#!/usr/bin/env python3
"""Verify editorial input and dependencies before spending time rendering."""
import argparse, json, hashlib, shutil, socket, sys
from pathlib import Path
from urllib.parse import urlparse
B=Path(__file__).resolve().parent

def audit_plan():
    scenes=json.loads((B/'episodio.json').read_text(encoding='utf-8'))
    broll=json.loads((B/'broll.json').read_text(encoding='utf-8'))
    clips=broll['clips']; timeline=broll['timeline']; errors=[]; total=0; used=set()
    for i,sc in enumerate(scenes):
        if not sc.get('lines') or not all(isinstance(s,str) and s.strip() for s in sc['lines']):errors.append(f'Escena {i}: guion vacío')
        cuts=timeline.get(str(i),[]);last=-1
        if not cuts:errors.append(f'Escena {i}: sin cortes previstos')
        for cut in cuts:
            total+=1; key=cut['id']; used.add(key)
            if key not in clips:errors.append(f'Escena {i}: recurso desconocido {key}');continue
            clip=clips[key]
            if not (0<=cut['at']<1 and cut['at']>last):errors.append(f'Escena {i}: inicio de corte inválido {cut}')
            last=cut['at']
            if cut['offset']<0 or cut['duration']<=0 or cut['offset']+cut['duration']>clip['seconds']+1e-6:errors.append(f'Escena {i}: corte fuera de metraje {cut}')
            if urlparse(clip['url']).hostname!='videos.pexels.com' or urlparse(clip['source']).hostname!='www.pexels.com' or not clip.get('author'):errors.append(f'Recurso {key}: fuente/autor inválido')
    return {'scenes':len(scenes),'sources':len(used),'cuts':total,'max_stock_seconds':round(sum(c['duration'] for cs in timeline.values() for c in cs),2),'script_words':sum(len(l.split()) for s in scenes for l in s['lines']),'errors':errors,'pass':not errors}

def sha256(path):
    h=hashlib.sha256()
    with open(path,'rb') as f:
        for chunk in iter(lambda:f.read(1024*1024),b''):h.update(chunk)
    return h.hexdigest()

def main():
    p=argparse.ArgumentParser();p.add_argument('--network',action='store_true');p.add_argument('--output');a=p.parse_args();result=audit_plan()
    result['python']=sys.version.split()[0];result['disk_free_gib']=round(shutil.disk_usage(B).free/2**30,2)
    result['internet_dns']={}
    if a.network:
        for host in ('github.com','pypi.org','videos.pexels.com'):
            try:socket.getaddrinfo(host,443);result['internet_dns'][host]=True
            except OSError:result['internet_dns'][host]=False
    result['production_ready']=result['pass'] and result['disk_free_gib']>=4 and (all(result['internet_dns'].values()) if a.network else False)
    s=json.dumps(result,ensure_ascii=False,indent=2);print(s)
    if a.output:Path(a.output).write_text(s,encoding='utf-8')
    return 0 if (result['production_ready'] if a.network else result['pass']) else 1
if __name__=='__main__':raise SystemExit(main())
