#!/usr/bin/env python3
"""El Táctico Invisible: renderizador de documental gráfico. --preview usa voz temporal."""
import argparse,json,math,os,random,shutil,subprocess,tempfile,wave,hashlib,re
import numpy as np
from pathlib import Path
from functools import lru_cache
from PIL import Image,ImageDraw,ImageFont
B=Path(__file__).resolve().parent
p=argparse.ArgumentParser();p.add_argument('--preview',action='store_true');p.add_argument('--width',type=int);p.add_argument('--fps',type=int);p.add_argument('--limit',type=int);p.add_argument('--output');p.add_argument('--voice',default='em_alex');p.add_argument('--with-broll',action='store_true');p.add_argument('--broll-fixture');p.add_argument('--no-ambience',action='store_true');p.add_argument('--no-voice-cache',action='store_true');a=p.parse_args()
W=a.width or (960 if a.preview else 1920); H=W*9//16; S=W/1280; F=a.fps or (12 if a.preview else 24)
if W<320 or W%2 or H%2 or F<8 or F>60:raise SystemExit('Resolución o frecuencia inválida.')
if a.broll_fixture and not a.preview:raise SystemExit('Metraje sintético únicamente permitido con --preview.')
O=Path(a.output or B/('Expediente_001_previsualizacion.mp4' if a.preview else 'Expediente_001.mp4')).resolve();O.parent.mkdir(parents=True,exist_ok=True)
scenes=json.loads((B/'episodio.json').read_text(encoding='utf-8')); scenes=scenes[:a.limit] if a.limit else scenes
ff=shutil.which('ffmpeg')
if not ff:
 import imageio_ffmpeg
 ff=imageio_ffmpeg.get_ffmpeg_exe()
IV='#F1EDE5'; MUT='#A8B1BC'; G='#D8B77E'; T='#65B7AE'; R='#D27B72'; L='#35434F'
def fontpath(b):
 roots=[Path(os.getenv('WINDIR','C:/Windows'))/'Fonts',Path('/usr/share/fonts/truetype/dejavu'),Path('/System/Library/Fonts/Supplemental')]
 names=['segoeuib.ttf','DejaVuSans-Bold.ttf','Arial Bold.ttf'] if b else ['segoeui.ttf','DejaVuSans.ttf','Arial.ttf']
 return next(str(r/n) for r in roots for n in names if (r/n).is_file())
fonts={b:fontpath(b) for b in [True,False]}
@lru_cache(maxsize=64)
def ft(sz,b=False):return ImageFont.truetype(fonts[b],max(1,round(sz*S)))
def xy(v):return tuple(round(x*S) for x in v)
def text(d,x,y,s,sz=25,c=IV,b=False,anchor='lt'):
 d.text(xy((x,y)),s,font=ft(sz,b),fill=c,anchor=anchor)
def fit(d,x,y,s,w,sz=52,c=IV,anchor='lt'):
 while d.textlength(s,font=ft(sz,True))>w*S and sz>14:sz-=2
 text(d,x,y,s,sz,c,True,anchor)
def line(d,v,c=L,w=2):d.line(xy(v),fill=c,width=max(1,round(w*S)))
def rect(d,v,c,r=0):
 if r:d.rounded_rectangle(xy(v),radius=round(r*S),fill=c)
 else:d.rectangle(xy(v),fill=c)
def ell(d,v,c=None,o=None,w=2):d.ellipse(xy(v),fill=c,outline=o,width=max(1,round(w*S)))
def ease(x):x=max(0,min(1,x));return x*x*(3-2*x)
# Static, gently lit backgrounds are cached per chapter; no per-frame image noise.
@lru_cache(maxsize=12)
def graphic_base(section):
 palettes=[((11,18,26),(30,49,53)),((14,19,29),(43,38,30)),((10,20,28),(25,48,53)),((17,19,29),(45,32,40))]
 low,high=palettes[section%len(palettes)]
 yy,xx=np.mgrid[0:H,0:W];u=xx/max(1,W-1);v=yy/max(1,H-1)
 intensity=np.exp(-((u-.69)**2/.25+(v-.41)**2/.31))*.86
 arr=np.stack([np.clip(lo+(hi-lo)*intensity,0,255) for lo,hi in zip(low,high)],axis=-1).astype(np.uint8)
 im=Image.fromarray(arr,'RGB');d=ImageDraw.Draw(im)
 # Quiet scale marks at the margins, no graph-paper grid over the content.
 for x in range(54,1227,45):line(d,(x,75,x,81),'#293842',1)
 for y in range(148,590,45):line(d,(25,y,31,y),'#293842',1)
 return im
def eye(d,cx,cy,r,t,c=G):
 points=[]
 for j in range(41):
  x=-1.8+3.6*j/40;points.append((cx+x*r,cy-.84*r*math.sqrt(max(0,1-(x/1.8)**2))))
 for j in range(40,-1,-1):
  x=-1.8+3.6*j/40;points.append((cx+x*r,cy+.84*r*math.sqrt(max(0,1-(x/1.8)**2))))
 d.polygon([xy(x) for x in points],fill='#24313C');d.line([xy(x) for x in points+[points[0]]],fill=c,width=max(1,round(2*S)))
 dx=r*.3*math.sin(t*.9);ell(d,(cx+dx-.68*r,cy-.68*r,cx+dx+.68*r,cy+.68*r),'#46646B',c)
 for i in range(30):
  q=i*math.tau/30;line(d,(cx+dx+math.cos(q)*r*.44,cy+math.sin(q)*r*.44,cx+dx+math.cos(q)*r*.64,cy+math.sin(q)*r*.64),'#87A9A7',1)
 ell(d,(cx+dx-.29*r,cy-.29*r,cx+dx+.29*r,cy+.29*r),'#10151D');ell(d,(cx+dx-.15*r,cy-.24*r,cx+dx-.03*r,cy-.12*r),IV)
 d.arc(xy((cx-r*1.35,cy-r*1.35,cx+r*1.35,cy+r*1.35)),start=int(t*24)%360,end=int(t*24)%360+95,fill=c,width=max(1,round(2*S)))
mask=Image.new('RGBA',(W,H),(0,0,0,0));md=ImageDraw.Draw(mask)
for yy in range(H):
 y=yy/H;alpha=round(172*max(0,1-y/.23)**1.4+196*max(0,(y-.72)/.28)**1.2)
 if alpha:md.line((0,yy,W,yy),fill=(8,13,20,min(230,alpha)))
def captions(d,cap):
 parts=[];cur=''
 for word in cap.split():
  nxt=(cur+' '+word).strip()
  if cur and d.textlength(nxt,font=ft(26))>1040*S:parts.append(cur);cur=word
  else:cur=nxt
 if cur:parts.append(cur)
 if len(parts)>2:raise ValueError('Subtítulo demasiado largo: '+cap)
 for j,l in enumerate(parts):
  y=655+j*29 if len(parts)==1 else 640+j*29
  tw=d.textlength(l,font=ft(26))/S
  rect(d,(640-tw/2-14,y-6,640+tw/2+14,y+32),'#0B1017',5);text(d,640,y,l,26,IV,False,'mt')
def frame(sc,i,t,dur,cap,footage=None):
 k=sc['kind'];e=ease(t/1.5)
 # Every stock shot is actually visible: do not count a darkened background as a cut.
 # During quantitative scenes the factual lower-third stays readable and retains source.
 data_facts={'people':('24.483 evaluadores','206 documentos de investigación'),
             'compare':('54 % de aciertos','50 % como referencia al azar'),
             'bars':('61 % verdades · 47 % mentiras','Tasas medias de clasificación correcta'),
             'confidence':('r = 0,04','Asociación no significativa'),
             'signal':('Indicios débiles y poco fiables','Revisión de la evidencia científica')}
 im=graphic_base(i).copy() if footage is None else footage.copy();d=ImageDraw.Draw(im)
 if footage is not None:
  im=Image.alpha_composite(im.convert('RGBA'),mask).convert('RGB');d=ImageDraw.Draw(im)
  text(d,50,31,'EXPEDIENTE 001',17,G,True);text(d,1230,31,'EL TÁCTICO INVISIBLE',16,IV,True,'rt')
  line(d,(50,62,1230,62),L,1)
  text(d,52,81,sc['section'],16,IV,True)
  if k in data_facts:
   title,sub=data_facts[k]
   # Small, solid editorial card rather than a full-screen tinted overlay.
   rect(d,(48,480,750,588),'#111C25',9);line(d,(65,497,65,568),G,4)
   fit(d,84,493,title,640,35,G);text(d,85,543,sub,20,IV)
  text(d,54,602,'METRAJE SINTÉTICO DE ENSAYO' if a.broll_fixture else 'IMÁGENES ILUSTRATIVAS',15,IV,True);text(d,1225,602,sc.get('source',''),17,IV,False,'rt')
  captions(d,cap)
  if a.preview:text(d,1226,81,'PREVISUALIZACIÓN · VOZ TEMPORAL',13,R,True,'rt')
  return im
 text(d,53,36,'E / 001',20,G,True);text(d,171,38,sc['section'],17,MUT,True);text(d,1226,38,'EL TÁCTICO INVISIBLE',16,IV,True,'rt');line(d,(53,70,1226,70));line(d,(53,70,53+1173*t/dur,70),G,3)
 fit(d,53,104,sc['title'],1160,52)
 if k=='eye':
  eye(d,640,355,150,t);text(d,640,560,'OBSERVA  /  INTERPRETA  /  COMPRUEBA',24,G,True,'mt')
 elif k=='end':
  for j,(word,sub) in enumerate([('OBSERVA','Sin prejuzgar.'),('INTERPRETA','Con contexto.'),('COMPRUEBA','Con evidencias.')]):
   x=57+j*400;y=255;phase=ease((t-j*.5)/1.2)
   rect(d,(x,y,x+365,y+235),'#172731',12);line(d,(x+22,y+25,x+22+321*phase,y+25),G,4)
   text(d,x+24,y+49,f'0{j+1}',22,G,True);fit(d,x+24,y+95,word,315,38,IV);text(d,x+24,y+158,sub,22,MUT)
  text(d,640,550,'EL TÁCTICO INVISIBLE · PRÓXIMO EXPEDIENTE',22,G,True,'mt')
 elif k=='people':
  for j in range(15):
   for h in range(30):
    n=j*30+h;x=76+h*22;y=219+j*20;on=n/450<e;ell(d,(x,y,x+8,y+8),T if on and (h+j)%4==0 else ('#526875' if on else '#25333D'))
  text(d,1190,236,f'{round(24483*e):,}'.replace(',','.'),94,G,True,'rt');text(d,1190,347,'evaluadores',29,IV,True,'rt');text(d,1190,399,'206 documentos',25,MUT,False,'rt');text(d,76,551,'Representación ilustrativa de la muestra',17,MUT)
 elif k=='compare':
  for j in range(10):
   for h in range(10):
    n=j*10+h;x=76+h*34;y=210+j*32;ell(d,(x,y,x+19,y+19),(T if n<round(50*e) else G if n<round(54*e) else '#293741'))
  text(d,520,210,'54%',125,G,True);text(d,525,349,'ACIERTO MEDIO',24,IV,True);ell(d,(528,406,546,424),T);text(d,563,401,'50%  referencia al azar',27,IV);ell(d,(528,461,546,479),G);text(d,563,453,'+4 puntos porcentuales',30,G,True)
 elif k=='bars':
  for j,(label,val,c) in enumerate([('Verdades reconocidas',61,T),('Mentiras reconocidas',47,R)]):
   y=232+j*158;text(d,82,y,label,27,IV,True);rect(d,(82,y+50,1032,y+85),'#27343E',6);rect(d,(82,y+50,82+950*val/100*e,y+85),c,6);text(d,1130,y+45,f'{val}%',49,c,True,'rt')
  line(d,(557,271,557,486),MUT,2);text(d,557,524,'50%',20,MUT,True,'mt')
 elif k=='split':
  for cx,c,l in [(344,T,'TEME NO SER CREÍDA'),(936,G,'INTENTA RECORDAR')]:
   rect(d,(cx-260,210,cx+260,525),'#202D36',12);eye(d,cx,350,93,t,c);text(d,cx,475,l,22,c,True,'mt')
  text(d,640,555,'Mismo gesto · explicaciones distintas',23,IV,True,'mt')
 elif k=='signal':
  for shift,c in [(-55,T),(55,G)]:
   q=[]
   for j in range(201):
    x=165+4.6*j;z=(x-625-shift)/145;q.append((x,493-205*math.exp(-z*z/2)*e))
   d.line([xy(v) for v in q],fill=c,width=max(1,round(5*S)))
  line(d,(165,493,1090,493));text(d,640,538,'Esquema ilustrativo: las señales se solapan',21,MUT,False,'mt')
 elif k=='lens':
  for x,l,c in [(230,'CONDUCTA',T),(640,'INFORMACIÓN',G),(1050,'JUICIO',IV)]:
   ell(d,(x-94,260,x+94,448),'#23323D',c,3);text(d,x,354,l,21,c,True,'mm')
  for v,z in [(324,546),(734,956)]:
   line(d,(v,354,z,354),L,4);pos=v+(z-v)*((t*.5)%1);ell(d,(pos-7,347,pos+7,361),G)
  text(d,640,535,'Si la información distingue poco, el juicio también.',25,IV,True,'mt')
 elif k=='confidence':
  # The study reported an association, not two percentages or measured gauges.
  text(d,640,218,'r = 0,04',110,G,True,'mt');text(d,640,348,'CORRELACIÓN MEDIA PONDERADA',24,IV,True,'mt')
  x0,x1,y=225,1055,460;line(d,(x0,y,x1,y),'#526875',5)
  for val in [-1,-.5,0,.5,1]:
   x=x0+(val+1)/2*(x1-x0);line(d,(x,y-9,x,y+9),MUT,2);text(d,x,y+23,str(val).replace('.',','),19,MUT,False,'mt')
  x=x0+(1+.04)/2*(x1-x0);ell(d,(x-9,y-9,x+9,y+9),G);line(d,(x,y-33,x,y-11),G,2)
  text(d,640,550,'Asociación no significativamente distinta de cero',22,IV,True,'mt')
 elif k=='network':
  points=[(640,350),(270,260),(390,490),(980,270),(880,500),(640,205),(640,530)]
  for j,q in enumerate(points[1:]):
   line(d,(*points[0],*q),L,3);v=(t*.6+j*.18)%1;cx=640+(q[0]-640)*v;cy=350+(q[1]-350)*v;ell(d,(cx-5,cy-5,cx+5,cy+5),G)
  for j,(x,y) in enumerate(points):ell(d,(x-38,y-38,x+38,y+38),'#29434A',T if j else G,3)
  text(d,640,350,'T',36,IV,True,'mm');text(d,640,584,'Cooperar requiere cierta confianza inicial.',23,MUT,False,'mt')
 else:
  labels=([('OBSERVA','Describe, no adivines.'),('PREGUNTA','Aclara sin acusar.'),('CONTRASTA','Busca hechos verificables.')] if k=='facts' else [('OBSERVACIÓN','Parece incómodo.'),('HIPÓTESIS','Quizá no recuerda la fecha.'),('COMPROBACIÓN','Revisar el envío.')])
  for j,(l,sub) in enumerate(labels):
   y=222+j*112;x=96+50*(1-ease((t-j*.7)/1));text(d,x,y,f'0{j+1}',28,G,True);line(d,(x+65,y+18,x+134,y+18),G);text(d,x+160,y,l,28,IV,True);text(d,x+160,y+43,sub,24,MUT);line(d,(x,y+90,1180,y+90))
 text(d,53,602,sc.get('source',sc['label']),17,MUT);text(d,1225,602,('IMÁGENES ILUSTRATIVAS · ' if footage is not None else '')+f'{i+1:02d}/{len(scenes):02d}',17,MUT,True,'rt');rect(d,(0,630,1280,720),'#090D13')
 captions(d,cap)
 if a.preview:text(d,1226,86,'PREVISUALIZACIÓN · VOZ TEMPORAL',13,R,True,'rt')
 return im
def run(cmd):subprocess.run(cmd,check=True)
def stamp(t):
 ms=round(t*1000);h,ms=divmod(ms,3600000);m,ms=divmod(ms,60000);s,ms=divmod(ms,1000);return f'{h:02}:{m:02}:{s:02},{ms:03}'
def chunks(s):
 words=s.split();out=[]
 while words:
  n=min(14,len(words))
  while n>1 and len(' '.join(words[:n]))>86:n-=1
  if n<len(words):
   # Prefer a natural punctuation break when available within the caption budget.
   options=[j for j in range(max(5,n-4),n+1) if words[j-1].endswith(('.',',',';',':','?','!'))]
   if options:n=options[-1]
  out.append(' '.join(words[:n]));words=words[n:]
 return out

def ambience(path,seconds):
 sr=22050; total=round(seconds*sr); block=sr*4
 with wave.open(str(path),'wb') as out:
  out.setparams((1,2,sr,0,'NONE','not compressed'))
  for i in range(0,total,block):
   t=np.arange(i,min(i+block,total),dtype=np.float64)/sr
   env=np.minimum(1,np.minimum(t/2.0,(seconds-t)/2.0)).clip(0,1)
   signal=(np.sin(2*np.pi*73.42*t+.2*np.sin(t*.3))*.45+np.sin(2*np.pi*110*t)*.20+np.sin(2*np.pi*146.84*t)*.12+np.sin(2*np.pi*220*t)*.07)
   pulse=(.62+.38*np.sin(t*2*np.pi/7)**2)*(.9+.1*np.sin(t*.29))
   pcm=(signal*env*pulse*0.035*32767).astype('<i2');out.writeframes(pcm.tobytes())

def youtube_chapters(chap):
    grouped=[]
    for t, section in chap:
        if grouped and grouped[-1][1]==section:
            continue
        grouped.append((int(t),section))
    return '\n'.join(f'{t//60:02}:{t%60:02} {section}' for t,section in grouped)+'\n'

def main():
 from preflight import audit_plan, sha256
 editorial=audit_plan()
 if not editorial['pass']:raise RuntimeError('Plan editorial inválido: '+str(editorial['errors']))
 stock=None
 if a.with_broll or a.broll_fixture:
  from broll import Stock
  stock=Stock(B,ff,W,H,F,fixture=a.broll_fixture);stock.prepare(len(scenes))
 if not a.preview:
  from kokoro_onnx import Kokoro
  import soundfile as sf
  os.environ.setdefault('ONNX_PROVIDER','CPUExecutionProvider')
  model=Kokoro(str(B/'voices'/'kokoro-v1.0.onnx'),str(B/'voices'/'voices-v1.0.bin'))
  if a.voice not in model.get_voices():raise RuntimeError('Voz no disponible: '+a.voice)
  voice_cache=B/'.cache'/'voice-v1';voice_cache.mkdir(parents=True,exist_ok=True)
 with tempfile.TemporaryDirectory() as td:
  td=Path(td);audio=td/'audio.wav';plan=[];srt=[];n=0;idx=0;chap=[]
  with wave.open(str(audio),'wb') as out:
   out.setparams((1,2,22050,0,'NONE','not compressed'))
   for i,sc in enumerate(scenes):
    start=n;seg=[];chap.append((n/F,sc['section']))
    for sentence in sc['lines']:
     for part in chunks(sentence):
      x=td/'a.wav';y=td/'b.wav'
      if a.preview:run(['espeak','-v','es','-s','155','-w',str(x),part])
      else:
       key=hashlib.sha256(json.dumps({'text':part,'voice':a.voice,'lang':'es','speed':0.94,'model':'kokoro-v1.0-20260818-fp32','editorial_version':'v06'},sort_keys=True,ensure_ascii=False).encode()).hexdigest()
       cache=voice_cache/(key+'.wav')
       if cache.exists() and not a.no_voice_cache:
        samples,sr=sf.read(str(cache),dtype='float32')
       else:
        samples,sr=model.create(part,voice=a.voice,speed=0.94,lang='es')
       samples=np.asarray(samples,dtype=np.float32)
       if len(samples)<sr*0.20 or not np.isfinite(samples).all() or float(np.sqrt(np.mean(samples*samples)))<0.003:raise RuntimeError('La síntesis de voz es demasiado corta, inválida o silenciosa. No publicar.')
       sf.write(str(x),samples,sr,subtype='PCM_16')
       if not a.no_voice_cache and not cache.exists():
        temp=cache.with_suffix('.tmp');shutil.copyfile(x,temp);temp.replace(cache)
      run([ff,'-hide_banner','-loglevel','error','-y','-i',str(x),'-ar','22050','-ac','1','-c:a','pcm_s16le',str(y)])
      with wave.open(str(y),'rb') as f:data=f.readframes(f.getnframes())
      count=len(data)//2;nf=math.ceil((count/22050+.08)*F);needed=round((n+nf)*22050/F)-round(n*22050/F);out.writeframes(data+b'\0\0'*max(0,needed-count))
      seg.append((n-start,n-start+nf,part));idx+=1;srt.append(f'{idx}\n{stamp(n/F)} --> {stamp((n+nf)/F)}\n{part}\n');n+=nf
    plan.append((i,n-start,seg))
  O.with_suffix('.srt').write_text('\n'.join(srt),encoding='utf-8')
  cmd=[ff,'-hide_banner','-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s',f'{W}x{H}','-r',str(F),'-i','pipe:0','-i',str(audio)]
  if not a.no_ambience:
   bed=td/'original_ambience.wav';ambience(bed,n/F);cmd+=['-i',str(bed),'-filter_complex','[1:a]loudnorm=I=-16:TP=-2:LRA=11[voice];[2:a]aresample=48000[bed];[voice][bed]amix=inputs=2:duration=first:normalize=0,alimiter=limit=0.85:level=false[a]','-map','0:v','-map','[a]']
  else:cmd+=['-map','0:v','-map','1:a','-af','loudnorm=I=-16:TP=-1.5:LRA=11']
  cmd+=['-c:v','libx264','-threads','3','-preset','ultrafast' if a.preview else 'fast','-crf','23' if a.preview else '18','-pix_fmt','yuv420p','-r','24','-c:a','aac','-b:a','128k','-movflags','+faststart',str(O)]
  candidate=O.with_name(O.stem+'.partial.mp4');cmd[-1]=str(candidate)
  proc=subprocess.Popen(cmd,stdin=subprocess.PIPE)
  shot_counts={'stock_frames':0,'graphic_frames':0};stock_per_scene={}
  try:
   for i,nf,seg in plan:
    print(f'Escena {i+1}/{len(plan)}: {nf/F:.1f} s',flush=True);j=0
    for k in range(nf):
     while j+1<len(seg) and k>=seg[j][1]:j+=1
     footage=stock.get(i,k,nf) if stock else None
     shot_counts['stock_frames' if footage is not None else 'graphic_frames']+=1
     stock_per_scene[i]=stock_per_scene.get(i,0)+int(footage is not None)
     proc.stdin.write(frame(scenes[i],i,k/F,nf/F,seg[j][2],footage).tobytes())
  finally:
   proc.stdin.close()
   if stock:stock.close()
  if proc.wait():raise RuntimeError('FFmpeg no pudo renderizar')
  candidate.replace(O)
  meta={'preview':a.preview,'fixture':bool(a.broll_fixture),'voice':('espeak temporal' if a.preview else a.voice),'stock_sources_used':sorted(stock.used) if stock and not a.broll_fixture else [],'fixture_slots_exercised':sorted(stock.used) if stock and a.broll_fixture else [],'rendered_scenes':len(plan),'visual_style':'v06_full_bleed','stock_seconds':round(shot_counts['stock_frames']/F,3) if not a.broll_fixture else 0.0,'full_bleed_stock_seconds':round(shot_counts['stock_frames']/F,3) if not a.broll_fixture else 0.0,'fixture_seconds':round(shot_counts['stock_frames']/F,3) if a.broll_fixture else 0.0,'graphics_seconds':round(shot_counts['graphic_frames']/F,3),'scene_stock_seconds':{str(k):round(v/F,3) for k,v in stock_per_scene.items()},'planned_audio_seconds':round(n/F,3),'width':W,'height':H,'frame_rate':24,'ready_for_human_review':not a.preview and not a.broll_fixture and stock is not None,'publication_authorized':False}
  if stock and not a.broll_fixture:O.with_suffix('.creditos.txt').write_text(stock.credits(),encoding='utf-8')
  elif a.broll_fixture:O.with_suffix('.creditos.txt').write_text('Ensayo sintético: no contiene ningún clip Pexels. No publicar.\n',encoding='utf-8')
  meta['video_sha256']=sha256(O)
  meta['subtitle_sha256']=sha256(O.with_suffix('.srt'))
  if stock and not a.broll_fixture:
   meta['credits_sha256']=sha256(O.with_suffix('.creditos.txt'))
   for kind in ('stock','voices'):
    provenance=B/kind/'provenance.json'
    dest=O.with_suffix('.'+kind+'-provenance.json')
    shutil.copyfile(provenance,dest)
    meta[kind+'_provenance_sha256']=sha256(dest)
  O.with_suffix('.render.json').write_text(json.dumps(meta,indent=2,ensure_ascii=False),encoding='utf-8')
  O.with_suffix('.chapters.txt').write_text(youtube_chapters(chap),encoding='utf-8')
  print(f'LISTO: {O}; {n/F:.2f} s; {W}x{H}',flush=True)
if __name__=='__main__':main()
