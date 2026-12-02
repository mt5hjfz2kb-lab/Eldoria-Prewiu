#!/usr/bin/env python3
"""Isolated hosted voice revision. No artifacts or private URLs are written to git."""
import os, sys, json, time, base64, hashlib, subprocess, tempfile, pathlib, re, math, wave, shutil
import requests, numpy as np
from cryptography.hazmat.primitives import serialization, hashes
from cryptography.hazmat.primitives.asymmetric import rsa,padding
from cryptography.hazmat.primitives.ciphers.aead import AESGCM
from piper import PiperVoice, SynthesisConfig
P=pathlib.Path
REPO=os.environ["GITHUB_REPOSITORY"]; SHA=os.environ["GITHUB_SHA"]; RID=os.environ["GITHUB_RUN_ID"]
REF="ops/local-media-preflight-20261201"
BASE="https://api.github.com/repos/"+REPO
TOKEN=os.environ["GITHUB_TOKEN"]
HEAD={"Authorization":"Bearer "+TOKEN,"Accept":"application/vnd.github+json","User-Agent":"voice-revision"}
MASTER_HASH="3c2d1f2cb67b0760e2a4265193a9e43cb65af40f901f213c251334037424230a"
SRT_HASH="e25618e13286d9adbab4a2174c806b9965947596498e0beeca1b0b8c62f3a530"
MODEL_HASH="d2c9224e122321aac3c33343957fff4d0f465226cb74c66b0f520ca3f8c0dd07"
MODEL_BASE="https://huggingface.co/rhasspy/piper-voices/resolve/cf910fb59f1d79ab3b625a63993a108751c6c25d/es/es_ES/davefx/medium/"
def need(ok,msg):
 if not ok: raise RuntimeError(msg)
def sha(f): return hashlib.file_digest(open(f,"rb"),"sha256").hexdigest()
def status(k,v,state="pending"):
 r=requests.post(BASE+"/statuses/"+SHA,headers=HEAD,json={"state":state,"context":"voice-v07/"+k,"description":str(v)},timeout=20);need(r.status_code==201,"Status transport unavailable")
def command(args,cwd=None):
 r=subprocess.run(args,cwd=cwd,stdout=subprocess.PIPE,stderr=subprocess.PIPE,check=False);need(r.returncode==0,"Media command failed");return r.stdout
def fetch_envelope(kind,key,wait=180):
 deadline=time.monotonic()+wait
 while time.monotonic()<deadline:
  try:
   u=BASE+"/contents/tools/tactico-cloud-v07/"+kind+"-"+RID+".sealed.json"
   r=requests.get(u,params={"ref":REF,"ts":int(time.time())},headers=HEAD,timeout=12)
   if r.status_code==404:time.sleep(2);continue
   need(r.status_code==200,"Envelope access denied")
   e=json.loads(base64.b64decode(r.json()["content"]))
   need(e.get("run")==RID and e.get("kind")==kind,"Envelope scope mismatch")
   a=key.decrypt(base64.b64decode(e["key"],validate=True),padding.OAEP(mgf=padding.MGF1(hashes.SHA256()),algorithm=hashes.SHA256(),label=None))
   data=AESGCM(a).decrypt(base64.b64decode(e["nonce"],validate=True),base64.b64decode(e["cipher"],validate=True),(RID+":"+kind).encode())
   obj=json.loads(data);need(isinstance(obj,dict),"Envelope must be object");return obj
  except requests.exceptions.RequestException:time.sleep(2)
 raise RuntimeError("Authorized transfer envelope not received")
def safe_download(url,dest,limit,expected=None):
 from urllib.parse import urlparse
 parsed=urlparse(url);need(parsed.scheme=="https" and not parsed.username and not parsed.password,"Unapproved download URL")
 if expected: need(parsed.netloc=="storage.googleapis.com" and parsed.path.startswith("/vidiq-user-videos/") and bool(parsed.query),"Wrong media origin")
 else: need(parsed.netloc=="huggingface.co","Wrong model origin")
 with requests.get(url,stream=True,timeout=(15,120),allow_redirects=not expected) as r:
  need(r.status_code==200,"Download refused")
  n=0
  with open(dest,"wb") as f:
   for c in r.iter_content(1024*1024):
    n+=len(c);need(n<=limit,"Input exceeds expected size");f.write(c)
 if expected:need(n==expected and sha(dest)==MASTER_HASH,"Recovered master differs")
def chunks(text):
 w=text.split();out=[]
 while w:
  n=min(14,len(w))
  while n>1 and len(" ".join(w[:n]))>86:n-=1
  if n<len(w):
   opt=[j for j in range(max(5,n-4),n+1) if w[j-1].endswith((".",",",";",":","?","!"))]
   if opt:n=opt[-1]
  out.append(" ".join(w[:n]));w=w[n:]
 return out
def stamp(n,ass=False):
 ms=round(n/24*1000);h,ms=divmod(ms,3600000);m,ms=divmod(ms,60000);s,ms=divmod(ms,1000)
 return f"{h}:{m:02}:{s:02}.{ms//10:02}" if ass else f"{h:02}:{m:02}:{s:02},{ms:03}"
def srt_text(boundaries,cues):
 return "\n".join(f"{i+1}\n{stamp(boundaries[i])} --> {stamp(boundaries[i+1])}\n{t}\n" for i,t in enumerate(cues))
def srt_hash_matches(bounds,cues):
 s=srt_text(bounds,cues)
 return any(hashlib.sha256(x.encode("utf-8")).hexdigest()==SRT_HASH for x in (s,s.replace("\n","\r\n")))
def probe(f):return json.loads(command(["ffprobe","-v","error","-show_streams","-show_format","-of","json",str(f)]))
def get_original_cues(master,cues,estimates=None):
 # Original captions are already burned into the master. Detect text-mask
 # changes, not OCR, and accept only the exact independently recorded SRT hash.
 p=subprocess.Popen(["ffmpeg","-v","error","-i",str(master),"-an","-vf","crop=1920:126:0:930","-pix_fmt","gray","-f","rawvideo","-"],stdout=subprocess.PIPE,stderr=subprocess.DEVNULL)
 n=1920*126;prev=None;metrics={t:[] for t in (190,200,210,220,230)};count=0
 while True:
  b=p.stdout.read(n)
  if not b:break
  need(len(b)==n,"Short decoded frame")
  x=np.frombuffer(b,dtype=np.uint8).reshape((126,1920))
  if prev is not None:
   for t,a in metrics.items():
    u=x>t;v=prev>t
    a.append(float(np.count_nonzero(u^v))/max(1,np.count_nonzero(u|v)))
  prev=x.copy();count+=1
 need(p.wait()==0 and 6300<count<6500,"Original decoded frame count mismatch")
 def valid(bounds):
  return len(bounds)==66 and srt_hash_matches(bounds,cues)
 for t,values in metrics.items():
  values=np.array(values);indices=np.argsort(values)[::-1]
  for spacing in (3,5,7,9,12):
   keep=[]
   for ix in indices:
    f=int(ix)+1
    if all(abs(f-a)>=spacing for a in keep):keep.append(f)
    if len(keep)==64:break
   bounds=[0]+sorted(keep)+[count]
   if valid(bounds):return bounds
 # A deterministic estimate from the exact previous model narrows the
 # search without accepting an approximation as the original.
 if estimates is not None:
  for t,values in metrics.items():
   for radius in (2,3,5,8,12,16,24):
    trial=[0]
    for f in estimates[1:-1]:
     low=max(trial[-1]+1,f-radius,1);high=min(count-1,f+radius)
     if low>high:break
     peak=max(range(low,high+1),key=lambda j:values[j-1])
     trial.append(peak)
    trial.append(count)
    if valid(trial):return trial
 raise RuntimeError("Exact original caption timing not reconstructed; authentic SRT required")
def original_timing(cues,td):
 from kokoro_onnx import Kokoro
 import soundfile as sf
 release="https://github.com/thewh1teagle/kokoro-onnx/releases/download/model-files-v1.1/"
 files={"kokoro-v1.0.onnx":"beb0d1848dee9a49da392cc3df26958d46cfa35d321edf434f52949153f0df3a","voices-v1.0.bin":"bca610b8308e8d99f32e6fe4197e7ec01679264efed0cac9140fe9c29f1fbf7d"}
 for n,digest in files.items():
  file=td/n
  with requests.get(release+n,stream=True,timeout=(20,180)) as r:
   need(r.status_code==200,"Original timing model download refused")
   count=0
   with file.open("wb") as w:
    for c in r.iter_content(1024*1024):
     count+=len(c);need(count<=600*1024*1024,"Model exceeds limit");w.write(c)
  need(sha(file)==digest,"Original timing model hash mismatch")
 os.environ.setdefault("ONNX_PROVIDER","CPUExecutionProvider")
 model=Kokoro(str(td/"kokoro-v1.0.onnx"),str(td/"voices-v1.0.bin"))
 bounds=[0]
 for text in cues:
  samples,sr=model.create(text,voice="em_alex",speed=.94,lang="es")
  w=td/"timing.wav";sf.write(str(w),np.asarray(samples,dtype=np.float32),sr,subtype="PCM_16")
  pcm=command(["ffmpeg","-v","error","-i",str(w),"-ar","22050","-ac","1","-c:a","pcm_s16le","-f","s16le","-"])
  nf=math.ceil((len(pcm)//2/22050+.08)*24);bounds.append(bounds[-1]+nf)
 return bounds
def bed(path,seconds):
 sr=22050;n=round(seconds*sr);t=np.arange(n,dtype=np.float64)/sr
 env=np.minimum(1,np.minimum(t/2,(seconds-t)/2)).clip(0,1)
 sig=(np.sin(2*np.pi*73.42*t+.2*np.sin(t*.3))*.45+np.sin(2*np.pi*110*t)*.20+np.sin(2*np.pi*146.84*t)*.12+np.sin(2*np.pi*220*t)*.07)
 pulse=(.62+.38*np.sin(t*2*np.pi/7)**2)*(.9+.1*np.sin(t*.29))
 with wave.open(str(path),"wb") as w:w.setparams((1,2,sr,0,"NONE","not compressed"));w.writeframes((sig*env*pulse*.035*32767).astype("<i2").tobytes())
def make_voice(voice,text,path,scale):
 with wave.open(str(path),"wb") as w:voice.synthesize_wav(text,w,syn_config=SynthesisConfig(length_scale=scale,noise_scale=.5,noise_w_scale=.333,volume=.83))
 with wave.open(str(path),"rb") as w:
  d=np.frombuffer(w.readframes(w.getnframes()),dtype="<i2").astype(np.float32)/32768
  rate=w.getframerate()
  need(d.size>rate*.2 and np.isfinite(d).all() and float(np.sqrt(np.mean(d*d)))>.003,"Invalid narration audio")
  return len(d)/rate
def https_transfer(out,td,receiver):
 import http.server, threading, secrets
 binary=td/"cloudflared"
 release="https://github.com/cloudflare/cloudflared/releases/download/2026.11.2/cloudflared-linux-amd64"
 with requests.get(release,stream=True,timeout=(15,120)) as r:
  need(r.status_code==200,"Tunnel package download failed")
  with binary.open("wb") as w:
   for c in r.iter_content(1024*1024):w.write(c)
 need(sha(binary)=="56f13335143ec0e22772963290683a84a04114a35ec64cbc794a4d39ff9bb8cf","Tunnel binary checksum mismatch")
 binary.chmod(0o700)
 secret="/"+secrets.token_hex(32)+"/revision.mp4"
 done=threading.Event()
 class Handler(http.server.BaseHTTPRequestHandler):
  def log_message(self,*a):pass
  def serve(self,body):
   if self.path!=secret:self.send_error(404);return
   self.send_response(200);self.send_header("Content-Type","video/mp4")
   self.send_header("Content-Length",str(out.stat().st_size))
   self.send_header("Cache-Control","private, no-store")
   self.send_header("X-Robots-Tag","noindex, nofollow")
   self.end_headers()
   if body:
    try:
     with out.open("rb") as f:shutil.copyfileobj(f,self.wfile,1024*1024)
     self.wfile.flush();done.set()
    except (BrokenPipeError,ConnectionResetError):pass
  def do_HEAD(self):self.serve(False)
  def do_GET(self):self.serve(True)
 server=http.server.ThreadingHTTPServer(("127.0.0.1",0),Handler)
 worker=threading.Thread(target=server.serve_forever,daemon=True);worker.start()
 base="http://127.0.0.1:"+str(server.server_port)
 need(requests.get(base+"/",timeout=10).status_code==404,"Local access control failed")
 h=requests.head(base+secret,timeout=10);need(h.status_code==200 and int(h.headers["Content-Length"])==out.stat().st_size,"Local media check failed")
 log=td/"tunnel.log"
 proc=None
 try:
  with log.open("wb") as w:
   proc=subprocess.Popen([str(binary),"tunnel","--no-autoupdate","--protocol","http2","--url",base],stdout=w,stderr=w,env={**os.environ,"HOME":str(td)})
   remote=None
   for _ in range(60):
    m=re.search(r"https://[a-z0-9-]+\.trycloudflare\.com",log.read_text(errors="replace"))
    if m:remote=m.group(0);break
    need(proc.poll() is None,"Tunnel stopped");time.sleep(1)
   need(remote is not None,"HTTPS endpoint unavailable")
   ready=False
   for _ in range(30):
    try:
     q=requests.get(remote+"/",timeout=8,allow_redirects=False)
     if q.status_code==404:ready=True;break
     need(q.status_code not in (401,403,407,451),"Endpoint access denied")
    except requests.RequestException:pass
    time.sleep(2)
   need(ready,"Unauthenticated endpoint not verified")
   h=requests.head(remote+secret,timeout=15,allow_redirects=False)
   need(h.status_code==200 and int(h.headers["Content-Length"])==out.stat().st_size and h.headers.get("Content-Type")=="video/mp4","HTTPS media check failed")
   c=base64.b64encode(receiver.encrypt((remote+secret).encode(),padding.OAEP(mgf=padding.MGF1(hashes.SHA256()),algorithm=hashes.SHA256(),label=None))).decode()
   parts=[c[i:i+110] for i in range(0,len(c),110)]
   for i,x in enumerate(parts):status(f"output-{i+1:02}-of-{len(parts):02}",x)
   status("phase","HTTPS_PRIVATE_CANDIDATE_READY")
   need(done.wait(240),"No complete authorized media transfer received")
   time.sleep(12)
 finally:
  if proc is not None:
   proc.terminate()
   try:proc.wait(timeout=10)
   except subprocess.TimeoutExpired:proc.kill();proc.wait()
  server.shutdown();server.server_close()

def upload_candidate(e,out):
 # Provider-issued signed PUT URL, never echo it or run arbitrary commands.
 from urllib.parse import urlparse
 u=e["url"];q=urlparse(u);need(q.scheme=="https" and q.netloc=="storage.googleapis.com" and q.path.startswith("/vidiq-user-videos/") and q.query,"Unexpected upload destination")
 h=e.get("headers",{});need(isinstance(h,dict) and set(k.lower() for k in h)<= {"content-type","content-length","x-goog-content-length-range","x-goog-resumable","x-goog-content-sha256"},"Unexpected upload headers")
 h["Content-Type"]="video/mp4";h["Content-Length"]=str(out.stat().st_size)
 with out.open("rb") as f:r=requests.put(u,data=f,headers=h,timeout=(20,180),allow_redirects=False)
 need(r.status_code in (200,201,204),"Private upload failed")
def main():
 need(REPO=="mt5hjfz2kb-lab/Eldoria-Prewiu" and os.environ.get("GITHUB_REF")=="refs/heads/"+REF and os.environ.get("RUNNER_ENVIRONMENT")=="github-hosted","Wrong execution environment")
 key=rsa.generate_private_key(public_exponent=65537,key_size=4096)
 pub=base64.b64encode(key.public_key().public_bytes(serialization.Encoding.DER,serialization.PublicFormat.SubjectPublicKeyInfo)).decode()
 parts=[pub[i:i+110] for i in range(0,len(pub),110)]
 for i,p in enumerate(parts):status(f"key-{i+1:02}-of-{len(parts):02}",p)
 status("phase","INPUT_KEY_READY; no private data in git")
 with tempfile.TemporaryDirectory(prefix="voice-v07-") as d:
  td=P(d);master=td/"master.mp4";candidate=td/"revision.mp4"
  e=fetch_envelope("input",key)
  receiver=serialization.load_der_public_key(base64.b64decode(e["receiver_pub"],validate=True))
  need(isinstance(receiver,rsa.RSAPublicKey) and receiver.key_size==4096,"Invalid receiver key")
  safe_download(e["url"],master,107449113,107449113)
  del e
  pr=probe(master);v=next(x for x in pr["streams"] if x["codec_type"]=="video")
  need(v["width"]==1920 and v["height"]==1080 and v["avg_frame_rate"]=="24/1","Wrong original video geometry")
  source=P("pipeline/isolated-tactico-v06/episodio.json")
  need(hashlib.sha1(b"blob "+str(source.stat().st_size).encode()+b"\0"+source.read_bytes()).hexdigest()=="5ed73d999222ca287fb4ac3fa4ab1f6ff0b2a5ab","Wrong original source")
  scenes=json.loads(source.read_text(encoding="utf-8"));original=[x for s in scenes for line in s["lines"] for x in chunks(line)]
  need(len(original)==65,"Original cue count mismatch")
  status("phase","ORIGINAL_SHA256_VERIFIED")
  model=td/"es_ES-davefx-medium.onnx";config=P(str(model)+".json")
  safe_download(MODEL_BASE+model.name,model,64000000);need(sha(model)==MODEL_HASH,"Voice model hash mismatch")
  safe_download(MODEL_BASE+config.name,config,100000)
  voice=PiperVoice.load(str(model),config_path=str(config))
  sample=td/"sample.wav";sampledur=make_voice(voice,"Observar es útil. Interpretar exige contexto. Y concluir exige evidencias.",sample,1.0)
  status("phase",f"PIPER_DAVEFX_REAL_SYNTHESIS_OK {sampledur:.2f}s")
  try:bounds=get_original_cues(master,original)
  except RuntimeError:
   status("phase","RECONSTRUCTING_TIMING_FROM_EXACT_ORIGINAL_MODEL")
   estimates=original_timing(original,td)
   if srt_hash_matches(estimates,original):bounds=estimates
   else:bounds=get_original_cues(master,original,estimates)
  status("phase","ORIGINAL_65_CUES_SHA256_VERIFIED")
  cues=original[:63]+["Esto es El Táctico Invisible.","Si quieres más contenido como este, dale a Me gusta y suscríbete al canal.","Nos vemos en el próximo expediente."]
  schedule=[];raw=td/"voice.pcm";cursor=0
  with raw.open("wb") as out:
   for i,text in enumerate(cues):
    w=td/"line.wav";natural=make_voice(voice,text,w,1.0)
    if i<63:
     old=(bounds[i+1]-bounds[i])/24;scale=max(.85,min(1.15,(old-.08)/natural))
     if abs(scale-1)>.035:natural=make_voice(voice,text,w,scale)
     nf=bounds[i+1]-bounds[i];tempo=natural/max(nf/24-.08,.12)
     if not .82<=tempo<=1.18:
      target=natural/(1.18 if tempo>1.18 else .82)+.08
      nf=max(1,round(target*24));tempo=natural/max(nf/24-.08,.12)
      need(.72<=nf/(bounds[i+1]-bounds[i])<=1.40 and .79<=tempo<=1.21,"Editorial retiming required")
    else:nf=max(1,math.ceil((natural+.16)*24));tempo=1.0
    samples=nf*2000
    pcm=command(["ffmpeg","-v","error","-i",str(w),"-af",f"atempo={tempo:.8f},aresample=48000,apad,atrim=end_sample={samples}","-ac","1","-ar","48000","-f","s16le","-"])
    need(len(pcm)==samples*2,"Narration duration mismatch");out.write(pcm)
    schedule.append((cursor,cursor+nf,text,tempo));cursor+=nf
  final_frames=cursor;cta=schedule[63][0]/24;duration=final_frames/24
  # Preserve original visuals and cue ordering; small retiming only where needed.
  ratios=[];expr="N"
  for i in range(63):
   length=bounds[i+1]-bounds[i];new=schedule[i][1]-schedule[i][0];delta=new/length-1
   if abs(delta)>1e-8:expr+=f"+({delta:.10f})*min(max(N-{bounds[i]},0),{length})"
  tail=bounds[-1]-bounds[63];new=final_frames-schedule[63][0];expr+=f"+({new/tail-1:.10f})*min(max(N-{bounds[63]},0),{tail})"
  bed(td/"bed.wav",duration)
  style="[Script Info]\nScriptType: v4.00+\nPlayResX: 1280\nPlayResY: 720\n[V4+ Styles]\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\nStyle: CTA,DejaVu Sans,26,&H00E5EDF1,&H000000FF,&H0017100B,&H0017100B,0,0,0,0,100,100,0,0,3,7,0,2,110,110,26,1\n[Events]\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\n"
  events="\n".join(f"Dialogue: 0,{stamp(a,True)},{stamp(b,True)},CTA,,0,0,0,,{t}" for a,b,t,_ in schedule[63:])
  (td/"closing.ass").write_text(style+events+"\n",encoding="utf-8")
  filt=f"setpts='({expr})/(24*TB)',fps=24,tpad=stop_mode=clone:stop_duration=0.25,trim=end_frame={final_frames},drawbox=x=0:y=ih*0.875:w=iw:h=ih*0.125:color=0x090D13:t=fill:enable='gte(t,{cta:.9f})',subtitles=closing.ass"
  status("phase",f"NARRATION_66_CUES_READY duration={duration:.2f}s")
  command(["ffmpeg","-v","error","-i",str(master),"-f","s16le","-ar","48000","-ac","1","-i","voice.pcm","-i","bed.wav","-filter_complex_threads","2","-filter_complex","[0:v]"+filt+"[v];[1:a]loudnorm=I=-16:TP=-2:LRA=11[voice];[2:a]aresample=48000[bed];[voice][bed]amix=inputs=2:duration=first:normalize=0,alimiter=limit=0.85:level=false[a]","-map","[v]","-map","[a]","-c:v","libx264","-threads","4","-preset","fast","-crf","18","-pix_fmt","yuv420p","-c:a","aac","-b:a","192k","-movflags","+faststart","-t",str(duration),str(candidate)],td)
  q=probe(candidate);v=next(x for x in q["streams"] if x["codec_type"]=="video");a=next(x for x in q["streams"] if x["codec_type"]=="audio")
  need(v["width"]==1920 and v["height"]==1080 and abs(float(q["format"]["duration"])-duration)<.15,"Candidate duration or resolution mismatch")
  command(["ffmpeg","-v","error","-xerror","-i",str(candidate),"-f","null","-"])
  need(sha(master)==MASTER_HASH,"Original master was modified")
  status("size",str(candidate.stat().st_size));status("sha256",sha(candidate));status("duration",f"{duration:.3f}");status("file",str(candidate));status("phase","CANDIDATE_DECODED_WAITING_PRIVATE_UPLOAD")
  https_transfer(candidate,td,receiver)
  status("phase","PRIVATE_CANDIDATE_UPLOAD_COMPLETE","success")
  print("PRIVATE_CANDIDATE_UPLOAD_COMPLETE; human review required; no YouTube publication",flush=True)
if __name__=="__main__":
 try:main()
 except Exception as e:
  # No URL, headers, response body or private file bytes in public logs.
  try:status("phase","STOPPED: "+(str(e)[:100] if isinstance(e,RuntimeError) else type(e).__name__),"failure")
  except Exception:pass
  print("STOPPED: "+(str(e)[:100] if isinstance(e,RuntimeError) else type(e).__name__),flush=True);sys.exit(1)
