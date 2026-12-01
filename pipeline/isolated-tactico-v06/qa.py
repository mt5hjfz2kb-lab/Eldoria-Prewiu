#!/usr/bin/env python3
"""Technical quality gate; never confuses technical validity with editorial approval."""
import argparse,json,re,shutil,subprocess,sys
from pathlib import Path
from preflight import sha256
ap=argparse.ArgumentParser();ap.add_argument('video');ap.add_argument('--production',action='store_true');args=ap.parse_args()
p=Path(args.video).resolve();ff=shutil.which('ffmpeg')
if not ff:
 import imageio_ffmpeg
 ff=imageio_ffmpeg.get_ffmpeg_exe()
r=subprocess.run([ff,'-hide_banner','-xerror','-i',str(p),'-vf','blackdetect=d=0.5:pix_th=0.05,freezedetect=n=-50dB:d=8','-af','silencedetect=n=-45dB:d=2,volumedetect','-f','null','-'],capture_output=True,text=True,errors='replace')
log=r.stderr;black=re.findall(r'black_start:[\d.]+\s+black_end:[\d.]+\s+black_duration:[\d.]+',log);freeze=re.findall(r'freeze_duration: ([\d.]+)',log);silence=re.findall(r'silence_duration:\s*([\d.]+)',log)
mean=re.search(r'mean_volume:\s*(-?[\d.]+) dB',log);peak=re.search(r'max_volume:\s*(-?[\d.]+) dB',log)
dur=re.search(r'Duration:\s*(\d+):(\d+):([\d.]+)',log);duration=(int(dur[1])*3600+int(dur[2])*60+float(dur[3])) if dur else None
checks={'decode_ok':r.returncode==0,'video_present':bool(re.search(r'Stream #\d+:\d+.*Video:',log)),'audio_present':bool(re.search(r'Stream #\d+:\d+.*Audio:',log)),'black_intervals':black,'freeze_seconds':list(map(float,freeze)),'silence_seconds':list(map(float,silence)),'mean_db':float(mean[1]) if mean else None,'peak_db':float(peak[1]) if peak else None,'duration_seconds':duration,'subtitle_file_present':p.with_suffix('.srt').is_file()}
def sec(s):
 h,m,v=s.split(':');return int(h)*3600+int(m)*60+float(v.replace(',','.'))
sub=p.with_suffix('.srt');errors=[];last=0;count=0;spoken=[];cps=[]
if sub.exists():
 for b in re.split(r'\n\s*\n',sub.read_text(encoding='utf-8').strip()):
  rows=b.splitlines();m=re.fullmatch(r'(\d\d:\d\d:\d\d,\d{3}) --> (\d\d:\d\d:\d\d,\d{3})',rows[1]) if len(rows)>=3 else None
  if not m:errors.append('bloque inválido');continue
  start,end=map(sec,m.groups());count+=1
  words=' '.join(rows[2:]);spoken.append(words);cps.append(len(words)/max(.001,end-start))
  if start<last-.01 or end<=start or not ''.join(rows[2:]).strip():errors.append(f'timing inválido #{count}')
  last=end
else:errors.append('SRT ausente')
if duration is not None and abs(last-duration)>.8:errors.append('SRT no cubre duración')
episode=json.loads(Path(__file__).with_name('episodio.json').read_text(encoding='utf-8'))
expected=' '.join(' '.join(s['lines']) for s in episode)
checks.update(subtitle_count=count,subtitle_errors=errors,subtitle_end=last,script_text_matches_full=' '.join(' '.join(spoken).split())==' '.join(expected.split()),max_subtitle_cps=round(max(cps,default=0),2),subtitle_cues_over_24_cps=sum(v>24 for v in cps))
# Measure real integrated loudness and true peak (not just RMS/sample peak).
meas=subprocess.run([ff,'-hide_banner','-xerror','-i',str(p),'-vn','-af','ebur128=peak=true','-f','null','-'],capture_output=True,text=True,errors='replace')
summary=meas.stderr.rsplit('Summary:',1)[-1]
il=re.search(r'\bI:\s*(-?[\d.]+) LUFS',summary);tp=re.search(r'\bPeak:\s*(-?[\d.]+) dBFS',summary)
checks['integrated_lufs']=float(il[1]) if il else None;checks['true_peak_dbtp']=float(tp[1]) if tp else None
checks['loudness_pass']=bool(meas.returncode==0 and il and tp and -20<=checks['integrated_lufs']<=-12 and checks['true_peak_dbtp']<=-.5)
passed=checks['decode_ok'] and checks['video_present'] and checks['audio_present'] and not black and checks['mean_db'] is not None and -35<checks['mean_db']<-5 and checks['peak_db'] is not None and checks['peak_db']<0 and duration is not None and duration>1 and not errors
checks['technical_pass']=bool(passed);checks['human_review_required']=True;checks['publication_authorized']=False
manifest=p.with_suffix('.render.json');meta=json.loads(manifest.read_text(encoding='utf-8')) if manifest.exists() else None
checks['render_manifest']=meta
video_line=next((x for x in log.splitlines() if re.search(r'Stream #0:\d+.*Video:',x)), '')
res=re.search(r'(?<![\w])([1-9]\d{2,4})x([1-9]\d{2,4})(?![\w])',video_line)
checks['decoded_resolution']=[int(res[1]),int(res[2])] if res else None
checks['video_sha256']=sha256(p)
checks['subtitle_sha256']=sha256(sub) if sub.is_file() else None
checks['manifest_matches_video']=bool(meta and meta.get('video_sha256')==checks['video_sha256'] and meta.get('subtitle_sha256')==checks['subtitle_sha256'])
credits=p.with_suffix('.creditos.txt')
checks['credits_match']=bool(meta and credits.is_file() and meta.get('credits_sha256')==sha256(credits))
checks['provenance_match']={}
for kind in ('stock','voices'):
 f=p.with_suffix('.'+kind+'-provenance.json')
 checks['provenance_match'][kind]=bool(meta and f.is_file() and meta.get(kind+'_provenance_sha256')==sha256(f))
checks['production_gate']=bool(passed and checks['loudness_pass'] and checks['script_text_matches_full'] and all(checks['provenance_match'].values()) and checks['manifest_matches_video'] and checks['credits_match'] and checks['decoded_resolution']==[1920,1080] and meta and meta.get('ready_for_human_review') and not meta.get('preview') and not meta.get('fixture') and meta.get('width')==1920 and meta.get('height')==1080 and meta.get('rendered_scenes')==12 and duration and 240<=duration<=390 and len(meta.get('stock_sources_used',[]))>=15 and meta.get('stock_seconds',0)>=90 and meta.get('full_bleed_stock_seconds',0)/duration>=.35 and abs(duration-meta.get('planned_audio_seconds',-999))<.8)
checks['warnings']=['Congelaciones: revisar manualmente el estilo y los cortes.'] if freeze else []
if silence:checks['warnings'].append('Intervalos silenciosos detectados: revisar escucha.')
if checks['subtitle_cues_over_24_cps']:checks['warnings'].append('Subtítulos rápidos: revisar lectura y sincronía en reproducción.')
p.with_suffix('.qa.json').write_text(json.dumps(checks,indent=2,ensure_ascii=False),encoding='utf-8');print(json.dumps(checks,indent=2,ensure_ascii=False));sys.exit(0 if (checks['production_gate'] if args.production else passed) else 1)
