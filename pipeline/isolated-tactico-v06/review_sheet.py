#!/usr/bin/env python3
"""Create a timestamped contact sheet from the actual MP4 for human review."""
import argparse,io,json,shutil,subprocess
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
p=argparse.ArgumentParser();p.add_argument('video');p.add_argument('--samples',type=int,default=24);a=p.parse_args();video=Path(a.video).resolve()
ff=shutil.which('ffmpeg')
if not ff:
 import imageio_ffmpeg
 ff=imageio_ffmpeg.get_ffmpeg_exe()
qa=json.loads(video.with_suffix('.qa.json').read_text(encoding='utf-8'));duration=qa['duration_seconds']
if not duration or not 1<=a.samples<=48:raise SystemExit('Duración o muestras inválidas')
w,h=384,216; cols=4;rows=(a.samples+cols-1)//cols; pad=14;head=64
sheet=Image.new('RGB',(cols*(w+pad)+pad,head+rows*(h+40+pad)+pad),'#111419');d=ImageDraw.Draw(sheet);font=ImageFont.load_default(size=17);heading=ImageFont.load_default(size=26)
for root,name in [(Path('/usr/share/fonts/truetype/dejavu'),'DejaVuSans.ttf'),(Path('C:/Windows/Fonts'),'segoeui.ttf'),(Path('/System/Library/Fonts/Supplemental'),'Arial.ttf')]:
 if (root/name).is_file():font=ImageFont.truetype(str(root/name),17);heading=ImageFont.truetype(str(root/name),26);break
d.text((pad,10),'REVISIÓN DEL MP4 · FOTOGRAMAS REALES',font=heading,fill='#F1EDE5');d.text((pad,40),f'{video.name} · {a.samples} muestras · {duration:.2f} s',font=font,fill='#D8B77E')
for i in range(a.samples):
 t=duration*(i+.5)/a.samples;r=subprocess.run([ff,'-v','error','-ss',f'{t:.3f}','-i',str(video),'-frames:v','1','-vf',f'scale={w}:{h}','-f','image2pipe','-c:v','png','-'],capture_output=True,check=True)
 im=Image.open(io.BytesIO(r.stdout)).convert('RGB');x=pad+(i%cols)*(w+pad);y=head+(i//cols)*(h+40+pad);sheet.paste(im,(x,y));d.text((x,y+h+7),f'{i+1:02d} · {int(t)//60:02d}:{t%60:05.2f}',font=font,fill='#D8B77E')
out=video.with_suffix('.review.jpg');sheet.save(out,quality=91);print(out)
