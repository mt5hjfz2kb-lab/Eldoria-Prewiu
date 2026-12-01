"""Download/cache exact Pexels assets. No credentials; fail closed on invalid footage."""
import json, math, subprocess, urllib.request, hashlib
from pathlib import Path
from PIL import Image

class Stock:
    def __init__(self, base, ffmpeg, width, height, fps, fixture=None):
        self.base=Path(base);self.ff=ffmpeg;self.w=width;self.h=height;self.fps=fps;self.fixture=fixture
        self.data=json.loads((self.base/'broll.json').read_text(encoding='utf-8'));self.clips=self.data['clips'];self.timeline=self.data['timeline'];self.proc=None;self.active=None;self.used=set()
    def prepare(self, count):
        self.cache=self.base/'stock';self.cache.mkdir(exist_ok=True)
        wanted={s['id'] for k,items in self.timeline.items() if int(k)<count for s in items}
        if self.fixture:return
        provenance=[]
        for k in sorted(wanted):
            info=self.clips[k];target=self.cache/(k+'.mp4')
            if not target.is_file() or target.stat().st_size<1024:
                print(f'Descargando recurso {k}: {info["author"]}',flush=True)
                partial=target.with_suffix('.part')
                try:
                    req=urllib.request.Request(info['url'],headers={'User-Agent':'Mozilla/5.0 (El Tactico Invisible studio)'})
                    with urllib.request.urlopen(req,timeout=60) as r,partial.open('wb') as f:
                        size=0
                        while chunk:=r.read(1024*1024):
                            size+=len(chunk)
                            if size>300*1024*1024:raise RuntimeError('El clip excede 300 MiB')
                            f.write(chunk)
                    partial.replace(target)
                finally:
                    if partial.exists():partial.unlink()
            end=max(c['offset']+c['duration'] for j,cs in self.timeline.items() if int(j)<count for c in cs if c['id']==k)
            for at in (0,max(0,end-.15)):
                sample=subprocess.run([self.ff,'-v','error','-ss',str(at),'-i',str(target),'-frames:v','1','-an','-vf','scale=32:18','-pix_fmt','rgb24','-f','rawvideo','-'],capture_output=True,check=True)
                if len(sample.stdout)!=32*18*3:raise RuntimeError(f'Recurso {k}: sin fotograma decodificable en {at:.2f} s')
            h=hashlib.sha256()
            with target.open('rb') as f:
                while chunk:=f.read(1024*1024):h.update(chunk)
            provenance.append({'id':k,'author':info['author'],'source':info['source'],'download_url':info['url'],'sha256':h.hexdigest(),'bytes':target.stat().st_size,'last_required_seconds':end})
        (self.cache/'provenance.json').write_text(json.dumps(provenance,ensure_ascii=False,indent=2),encoding='utf-8')
    def close(self):
        if self.proc is not None:
            self.proc.stdout.close()
            if self.proc.poll() is None:self.proc.terminate()
            try:self.proc.wait(timeout=5)
            except subprocess.TimeoutExpired:self.proc.kill();self.proc.wait()
        self.proc=None;self.active=None
    def get(self,i,n,total):
        chosen=None
        for j,s in enumerate(self.timeline.get(str(i),[])):
            start=round(s['at']*total);items=self.timeline[str(i)];next_start=round(items[j+1]['at']*total) if j+1<len(items) else total;length=min(total-start,next_start-start,round(s['duration']*self.fps))
            if start<=n<start+length:chosen=(i,j,s,start,length);break
        if chosen is None:self.close();return None
        _,j,s,start,length=chosen;key=(i,j)
        if self.active!=key:
            self.close();file=Path(self.fixture) if self.fixture else self.cache/(s['id']+'.mp4')
            offset=0 if self.fixture else s['offset'];offset+=(n-start)/self.fps
            filt=f'scale={self.w}:{self.h}:force_original_aspect_ratio=increase,crop={self.w}:{self.h},fps={self.fps},eq=saturation=0.70:contrast=1.05'
            self.proc=subprocess.Popen([self.ff,'-v','error','-ss',str(offset),'-i',str(file),'-an','-vf',filt,'-frames:v',str(start+length-n),'-f','rawvideo','-pix_fmt','rgb24','pipe:1'],stdout=subprocess.PIPE)
            self.active=key;self.used.add(s['id'])
        raw=self.proc.stdout.read(self.w*self.h*3)
        if len(raw)!=self.w*self.h*3:
            self.close();raise RuntimeError(f'Clip {s["id"]} no alcanza la duración solicitada; revisar recurso antes de publicar.')
        return Image.frombytes('RGB',(self.w,self.h),raw)
    def credits(self):
        return '\n'.join(f'{self.clips[k]["author"]} — {self.clips[k]["source"]}' for k in sorted(self.used))
