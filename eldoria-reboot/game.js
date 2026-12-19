'use strict';
const cv=document.getElementById('game'),ctx=cv.getContext('2d');
let W=0,H=0,DPR=1;
function resize(){const r=cv.parentElement.getBoundingClientRect();W=r.width;H=r.height;DPR=Math.min(2,devicePixelRatio||1);cv.width=W*DPR;cv.height=H*DPR}
addEventListener('resize',resize);resize();
const DEF={wood:850,stone:420,food:960,troops:12,power:1240,obj:0,levels:{bastion:1,cuartel:1,aserradero:1,granero:1},wins:0,gathered:0,muted:false};
let S;try{S={...DEF,...JSON.parse(localStorage.getItem('eldoria-reboot-v2')||'{}')}}catch(e){S={...DEF}}
const save=()=>localStorage.setItem('eldoria-reboot-v2',JSON.stringify(S));
const OBJ=['Toca el Cuartel de Valoria','Entrena arqueros para la expedición','Sal al Mundo por la puerta sur','Derrota a los Corruptos de La Brecha','Vuelve a Valoria y reclama el Arcón','Capítulo I completado · Valoria respira'];
let AC=null;function tone(f,d=.15,type='sine',g=.12,when=0){if(S.muted)return;try{AC=AC||new(window.AudioContext||window.webkitAudioContext)();const o=AC.createOscillator(),v=AC.createGain(),t=AC.currentTime+when;o.type=type;o.frequency.setValueAtTime(f,t);v.gain.setValueAtTime(g,t);v.gain.exponentialRampToValueAtTime(.001,t+d);o.connect(v).connect(AC.destination);o.start(t);o.stop(t+d)}catch(e){}}
const sTap=()=>{tone(520,.08,'triangle',.08);tone(780,.1,'sine',.05,.04)},
sCoin=()=>{[880,1174,1568].forEach((f,i)=>tone(f,.16,'triangle',.09,i*.07))},
sHorn=()=>{[196,262,392].forEach((f,i)=>tone(f,.5,'sawtooth',.045,i*.12))},
sHit=()=>tone(120+Math.random()*60,.12,'square',.06),
sWin=()=>{[523,659,784,1046].forEach((f,i)=>tone(f,.35,'triangle',.1,i*.13))};
const IMG={};const SRC={bastion:'ocaso-bastion-i',cuartel:'main-barracks',aserradero:'sawmill',granero:'granary',cantera:'stoneworks',casas:'main-casas-oficio',casas2:'casas-camino',lonja:'lonja',pozo:'pozo',carro:'carro',pine0:'pine0',pine1:'pine1',bush:'bush0',ruin:'ruin',portal:'portales',huertos:'huertos',muro:'muro'};
let loaded=0;for(const k in SRC){const im=new Image();im.onload=im.onerror=()=>{if(++loaded>=Object.keys(SRC).length)setTimeout(()=>{const l=document.getElementById('loading');if(l){l.style.opacity=0;setTimeout(()=>l.remove(),650)}},250)};im.src='assets/game/'+SRC[k]+'.webp';IMG[k]=im}
let scene='city',sel=null,selNode=null,time=0;
const cam={x:620,y:860,z:.58,tx:620,ty:860,tz:.58,vx:0,vy:0};
const BOUNDS={city:{w:1240,h:1580},world:{w:1240,h:1680}};
function clampCam(){const b=BOUNDS[scene],vw=W/cam.tz,vh=H/cam.tz;cam.tx=Math.max(Math.min(cam.tx,b.w-vw/2+90),vw/2-90);cam.ty=Math.max(Math.min(cam.ty,b.h-vh/2+130),vh/2-170)}
const sx=x=>(x-cam.x)*cam.z+W/2, sy=y=>(y-cam.y)*cam.z+H/2;
const wx=x=>(x-W/2)/cam.z+cam.x, wy=y=>(y-H/2)/cam.z+cam.y;
function flyTo(x,y,z){cam.tx=x;cam.ty=y;if(z)cam.tz=z;clampCam()}
const BUILDINGS=[
{id:'bastion',name:'Bastión',img:'bastion',x:620,y:475,w:690,desc:'El corazón de Valoria. Su sol-reloj marca la hora de reconstruir.',act:'Mejorar Bastión'},
{id:'casas',name:'Casas de oficio',img:'casas',x:200,y:680,w:325,desc:'Familias que han vuelto a encender sus hogares entre las ruinas.',act:'Visitar vecinos'},
{id:'lonja',name:'Lonja del mercado',img:'lonja',x:1045,y:690,w:335,desc:'Puestos, trueque y noticias que llegan por el río.',act:'Comerciar'},
{id:'cuartel',name:'Cuartel',img:'cuartel',x:315,y:935,w:455,desc:'Arqueros de Valoria. Entrena tropas para marchar al Mundo.',act:'Entrenar 5 arqueros'},
{id:'aserradero',name:'Aserradero',img:'aserradero',x:935,y:930,w:425,desc:'Troncos del bosque convertidos en vigas para la ciudad.',act:'Recolectar madera'},
{id:'granero',name:'Granero',img:'granero',x:295,y:1255,w:345,desc:'Grano y provisiones para que Valoria no pase hambre.',act:'Recolectar comida'},
{id:'cantera',name:'Cantera',img:'cantera',x:950,y:1245,w:415,locked:true,desc:'Sellada entre escombros. Se abrirá cuando el Bastión alcance el nivel V.',act:'Bloqueada · Bastión V'}];
const TREES=[];let seed=7;const rnd=()=>{seed=(seed*16807)%2147483647;return seed/2147483647};
for(let i=0;i<95;i++){const x=25+rnd()*1190,y=100+rnd()*1400;if(Math.abs(x-620)<345&&y<770)continue;if(y>790&&y<1340&&Math.abs(x-620)<480&&rnd()<.78)continue;TREES.push({x,y,s:.55+rnd()*.85,t:rnd()<.5?'pine0':'pine1'})}
const NPCS=[];const ROUTES=[[[620,770],[620,995],[365,1015],[330,970]],[[935,1015],[685,1025],[620,995],[620,1250],[620,1420]],[[300,1330],[560,1085],[620,995],[900,1035]],[[205,770],[470,905],[620,995],[1045,800]],[[620,1420],[620,1090],[385,905],[620,770]]];
const SKIN=['#e8b48c','#c98a5e','#f0c8a0'],CLOTH=['#17685e','#8a4b2a','#31527e','#7a2e35','#5b6e35'];
for(let i=0;i<16;i++)NPCS.push({r:i%ROUTES.length,p:rnd(),sp:.016+rnd()*.02,dir:1,skin:SKIN[i%3],cloth:CLOTH[i%5],carry:i%3,guard:i>12,x:620,y:900});
const smoke=[],embers=[],birds=[],floats=[];
for(let i=0;i<26;i++)embers.push({x:rnd()*1240,y:rnd()*1500,p:rnd()*9});
for(let i=0;i<7;i++)birds.push({x:rnd()*1240,y:80+rnd()*260,sp:18+rnd()*22,p:rnd()*9});
const NODES=[
{id:'valoria',name:'Valoria',img:'bastion',x:620,y:1390,w:330,desc:'Tu ciudad. Toca Ciudad para volver.',kind:'city'},
{id:'bosque',name:'Bosque de pinos',img:'pine0',x:240,y:1040,w:190,desc:'Madera para reconstruir. Envía una marcha de recolección.',kind:'gather',res:'wood',amt:260},
{id:'granja',name:'Huertos del río',img:'huertos',x:980,y:1090,w:330,desc:'Comida para Valoria. Envía una marcha de recolección.',kind:'gather',res:'food',amt:300},
{id:'ruina',name:'Ruinas imperiales',img:'ruin',x:250,y:625,w:230,desc:'Piedra antigua entre columnas caídas.',kind:'gather',res:'stone',amt:220},
{id:'corruptos',name:'Corruptos',img:'ruin',x:900,y:565,w:260,desc:'Una manada corrupta bloquea el camino a La Brecha.',kind:'fight',hp:100},
{id:'brecha',name:'La Brecha',img:'portal',x:620,y:275,w:560,desc:'La herida violeta del mundo. Algo respira al otro lado.',kind:'fight',hp:160}];
let march=null,combat=null,train=null;
const $=id=>document.getElementById(id);
function hud(){$('power').textContent='Poder · '+S.power.toLocaleString('es')+' · ⚔ '+S.troops;
$('res').innerHTML=[['madera',S.wood],['piedra',S.stone],['comida',S.food]].map(([i,v])=>`<div class="pill"><img src="assets/${i}.png">${v.toLocaleString('es')}<small>+</small></div>`).join('');
$('objText').textContent=OBJ[Math.min(S.obj,5)];$('objBar').style.width=(Math.min(S.obj,5)/5*100)+'%';
$('worldLbl').textContent=scene==='city'?'MUNDO':'CIUDAD';$('soundLbl').textContent=S.muted?'Silencio':'Sonido';save()}
let toastT;function toast(m){const t=$('toast');t.textContent=m;t.classList.add('show');clearTimeout(toastT);toastT=setTimeout(()=>t.classList.remove('show'),2600)}
function advance(n){if(S.obj===n){S.obj++;hud();toast('Objetivo cumplido · '+OBJ[Math.min(S.obj,5)]);sCoin()}}
function gain(res,amt,x,y){S[res]+=amt;S.power+=Math.round(amt/10);floats.push({x,y,txt:'+'+amt+' '+(res==='wood'?'madera':res==='stone'?'piedra':'comida'),t:0,col:'#ffd98a'});hud()}
function openPanel(title,body,actions,prog){$('pTitle').innerHTML=title;$('pBody').textContent=body;
$('pProgWrap').style.display=prog?'block':'none';if(!prog)$('pProg').style.width='0%';
$('pActions').innerHTML='';actions.forEach(a=>{const b=document.createElement('button');b.className='act '+(a.gold?'gold':'');b.disabled=!!a.dis;b.innerHTML=a.label+(a.sub?`<small>${a.sub}</small>`:'');b.onclick=()=>{sTap();a.fn()};$('pActions').appendChild(b)});
$('panel').classList.add('open')}
function closePanel(){$('panel').classList.remove('open');sel=null;selNode=null}
$('close').onclick=closePanel;
function buildingPanel(b){sel=b;selNode=null;flyTo(b.x,b.y-70,Math.max(cam.tz,.76));
if(b.id==='cuartel')advance(0);
const lvl=S.levels[b.id]?` <span>NIVEL ${['','I','II','III'][S.levels[b.id]]}</span>`:'';
let act;
if(b.locked)act={label:'🔒 '+b.act,dis:true,fn(){}};
else if(b.id==='cuartel')act={label:train?'Entrenando arqueros…':'🏹 Entrenar 5 arqueros',sub:'Coste 60 comida · 40 madera',gold:true,dis:!!train||S.food<60||S.wood<40,fn:startTrain};
else if(b.id==='aserradero')act={label:'🪓 Recolectar',sub:'+180 madera',gold:true,fn:()=>{gain('wood',180,b.x,b.y-230);sCoin();buildingPanel(b)}};
else if(b.id==='granero')act={label:'🌾 Recolectar',sub:'+200 comida',gold:true,fn:()=>{gain('food',200,b.x,b.y-270);sCoin();buildingPanel(b)}};
else if(b.id==='bastion')act={label:'☀ Mejorar Bastión',sub:'300 madera · 220 piedra',gold:true,dis:S.wood<300||S.stone<220,fn:()=>{S.wood-=300;S.stone-=220;S.levels.bastion=Math.min(3,S.levels.bastion+1);S.power+=180;hud();sWin();toast('El Bastión asciende · Nivel '+S.levels.bastion);buildingPanel(b)}};
else act={label:b.act,sub:'+40 comida · la ciudad vive',gold:true,fn:()=>{gain('food',40,b.x,b.y-190);sCoin();buildingPanel(b)}};
openPanel(b.name+lvl,b.desc+(b.id==='cuartel'?` Tropas disponibles: ${S.troops}.`:''),[act],!!train&&b.id==='cuartel')}
function startTrain(){if(train)return;S.food-=60;S.wood-=40;train={t:0,dur:6};hud();buildingPanel(BUILDINGS[3]);toast('Los arqueros ocupan el patio de entrenamiento')}
function nodePanel(n){selNode=n;sel=null;flyTo(n.x,n.y-50,Math.max(cam.tz,.7));
let act;
if(n.kind==='city')act={label:'Entrar en Valoria',gold:true,fn:()=>goScene('city')};
else if(march)act={label:'Marcha en curso…',dis:true,fn(){}};
else if(S.troops<5)act={label:'Necesitas 5 arqueros',sub:'Entrénalos en el Cuartel',dis:true,fn(){}};
else act={label:n.kind==='fight'?'⚔ Enviar marcha de ataque':'🧭 Enviar marcha',sub:S.troops+' arqueros · Aldric al mando',gold:true,fn:()=>sendMarch(n)};
openPanel(n.name,n.desc,[act])}
function sendMarch(n){closePanel();sHorn();const from=NODES[0];march={node:n,x:from.x,y:from.y-50,fx:from.x,fy:from.y-50,t:0,phase:'out',dur:Math.max(4,Math.hypot(n.x-from.x,n.y-from.y)/110)};
toast('Marcha en camino a '+n.name);flyTo((from.x+n.x)/2,(from.y+n.y)/2,.52)}
function goScene(next){if(scene===next)return;$('fade').style.opacity=1;sHorn();
setTimeout(()=>{scene=next;closePanel();cam.x=cam.tx=620;cam.y=cam.ty=next==='city'?860:920;cam.z=cam.tz=next==='city'?.58:.52;clampCam();hud();
if(next==='world')advance(2);if(next==='city'&&S.obj===4){advance(4);S.wood+=300;S.food+=300;hud()}
$('fade').style.opacity=0;toast(next==='world'?'El Mundo · Región 1':'Valoria · Bastión I')},470)}
$('worldBtn').onclick=()=>goScene(scene==='city'?'world':'city');
document.querySelectorAll('[data-nav]').forEach(b=>b.onclick=()=>{sTap();const k=b.dataset.nav;
if(k==='ejercito'){const was=scene;if(scene!=='city')goScene('city');setTimeout(()=>buildingPanel(BUILDINGS[3]),was==='city'?0:560)}
else if(k==='heroes')openPanel('Héroes','Aldric guía a Valoria. Lyra y Maelis se unirán por la historia, nunca como recompensa genérica.',[{label:'Aldric · Nivel I',gold:true,fn:closePanel}]);
else if(k==='misiones')openPanel('Misiones · Capítulo I',OBJ[Math.min(S.obj,5)]+'. Progreso del prólogo: Bastión I–X.',[{label:'Ir al objetivo',gold:true,fn:()=>{closePanel();if(S.obj<2){const was=scene;if(scene!=='city')goScene('city');setTimeout(()=>buildingPanel(BUILDINGS[3]),was==='city'?0:560)}else if(scene!=='world')goScene('world')}}]);
else if(k==='arcon'||k==='inventario')openPanel('Arcón','Objetos, materiales y equipo. Las reliquias viven en el Relicario; el saber, en el Códice.',[{label:'Abrir Arcón',gold:true,fn:()=>{gain('stone',80,cam.x,cam.y-200);sCoin();closePanel()}}]);
else openPanel('Correo','Un cuervo trae noticias del río: los Corruptos se mueven cerca de La Brecha.',[{label:'Leer y cerrar',gold:true,fn:closePanel}])});
$('soundBtn').onclick=()=>{S.muted=!S.muted;hud();if(!S.muted)sCoin()};
$('rewardBtn').onclick=()=>{$('reward').style.display='none';sCoin()};
let drag=null,pinch=null;
cv.addEventListener('pointerdown',e=>{cv.setPointerCapture(e.pointerId);drag={x:e.clientX,y:e.clientY,moved:0,t:performance.now()};cam.vx=cam.vy=0});
cv.addEventListener('pointermove',e=>{if(pinch||!drag)return;const dx=e.clientX-drag.x,dy=e.clientY-drag.y;drag.moved+=Math.abs(dx)+Math.abs(dy);
cam.tx-=dx/cam.z;cam.ty-=dy/cam.z;cam.vx=-dx/cam.z;cam.vy=-dy/cam.z;drag.x=e.clientX;drag.y=e.clientY;clampCam()});
cv.addEventListener('pointerup',e=>{if(drag&&drag.moved<9&&performance.now()-drag.t<450)tap(e.clientX,e.clientY);drag=null});
cv.addEventListener('wheel',e=>{e.preventDefault();cam.tz=Math.max(.4,Math.min(1.35,cam.tz*(e.deltaY<0?1.1:.9)));clampCam()},{passive:false});
cv.addEventListener('touchmove',e=>{if(e.touches.length===2){e.preventDefault();const d=Math.hypot(e.touches[0].clientX-e.touches[1].clientX,e.touches[0].clientY-e.touches[1].clientY);
if(pinch)cam.tz=Math.max(.4,Math.min(1.35,cam.tz*d/pinch));pinch=d;clampCam()}},{passive:false});
cv.addEventListener('touchend',()=>pinch=null);
function tap(px,py){const r=cv.getBoundingClientRect(),X=wx(px-r.left),Y=wy(py-r.top);sTap();
const list=scene==='city'?BUILDINGS:NODES;
for(let i=list.length-1;i>=0;i--){const b=list[i],im=IMG[b.img],h=b.w*((im.naturalHeight||300)/Math.max(1,im.naturalWidth||300));
if(Math.abs(X-b.x)<b.w*.42&&Y<b.y+34&&Y>b.y-h*.94){scene==='city'?buildingPanel(b):nodePanel(b);return}}
closePanel()}
function poly(pts,fill){ctx.beginPath();pts.forEach((p,i)=>i?ctx.lineTo(sx(p[0]),sy(p[1])):ctx.moveTo(sx(p[0]),sy(p[1])));ctx.closePath();ctx.fillStyle=fill;ctx.fill()}
function ellipse(x,y,rx,ry,fill){ctx.beginPath();ctx.ellipse(sx(x),sy(y),Math.max(.1,rx*cam.z),Math.max(.1,ry*cam.z),0,0,7);ctx.fillStyle=fill;ctx.fill()}
function sprite(img,x,y,w,alpha=1){if(!img.complete||!img.naturalWidth)return 0;const h=w*img.naturalHeight/img.naturalWidth;ctx.globalAlpha=alpha;
ctx.drawImage(img,sx(x-w/2),sy(y-h),w*cam.z,h*cam.z);ctx.globalAlpha=1;return h}
function shadow(x,y,w){ellipse(x,y,w*.46,w*.11,'rgba(20,12,8,.38)')}
function street(pts,width){ctx.lineCap='round';ctx.lineJoin='round';
ctx.beginPath();pts.forEach((p,i)=>i?ctx.lineTo(sx(p[0]),sy(p[1])):ctx.moveTo(sx(p[0]),sy(p[1])));
ctx.strokeStyle='#8d7a5f';ctx.lineWidth=width*cam.z;ctx.stroke();
ctx.strokeStyle='#a89272';ctx.lineWidth=width*.82*cam.z;ctx.stroke();
ctx.strokeStyle='rgba(70,55,40,.35)';ctx.lineWidth=2;ctx.setLineDash([14*cam.z,18*cam.z]);ctx.stroke();ctx.setLineDash([])}
function figure(x,y,s,cloth,skin,carry,guard,phase,flip){const X=sx(x),Y=sy(y),u=cam.z*s;
ctx.beginPath();ctx.ellipse(X,Y,13*u,4*u,0,0,7);ctx.fillStyle='rgba(0,0,0,.35)';ctx.fill();
ctx.strokeStyle='#3a2a1e';ctx.lineWidth=5*u;ctx.lineCap='round';const sw=Math.sin(phase)*8*u;
ctx.beginPath();ctx.moveTo(X,Y-24*u);ctx.lineTo(X+sw,Y-2*u);ctx.moveTo(X,Y-24*u);ctx.lineTo(X-sw,Y-2*u);ctx.stroke();
ctx.fillStyle=cloth;ctx.beginPath();ctx.moveTo(X-10*u,Y-52*u);ctx.lineTo(X+10*u,Y-52*u);ctx.lineTo(X+13*u,Y-20*u);ctx.lineTo(X-13*u,Y-20*u);ctx.closePath();ctx.fill();
ctx.fillStyle='#e8bd6a';ctx.fillRect(X-10*u,Y-34*u,20*u,3*u);
ctx.beginPath();ctx.arc(X,Y-61*u,9*u,0,7);ctx.fillStyle=skin;ctx.fill();
ctx.fillStyle=guard?'#9fb4c4':'#4a3220';ctx.beginPath();ctx.arc(X,Y-64*u,9.5*u,Math.PI,0);ctx.fill();
ctx.strokeStyle=cloth;ctx.lineWidth=5*u;ctx.beginPath();ctx.moveTo(X-9*u,Y-48*u);ctx.lineTo(X-16*u+(flip?4*u:0),Y-30*u+sw*.4);ctx.moveTo(X+9*u,Y-48*u);ctx.lineTo(X+16*u,Y-30*u-sw*.4);ctx.stroke();
if(carry===1){ctx.fillStyle='#8a5a30';ctx.fillRect(X-22*u,Y-58*u,30*u,8*u);ctx.fillStyle='#c99a5e';ctx.beginPath();ctx.arc(X+8*u,Y-54*u,4*u,0,7);ctx.fill()}
if(carry===2){ctx.fillStyle='#c9a35e';ctx.beginPath();ctx.ellipse(X+17*u,Y-38*u,9*u,12*u,.3,0,7);ctx.fill()}
if(guard){ctx.strokeStyle='#d7e4ee';ctx.lineWidth=3*u;ctx.beginPath();ctx.moveTo(X+17*u,Y-78*u);ctx.lineTo(X+17*u,Y-14*u);ctx.stroke();
ctx.fillStyle='#17685e';ctx.beginPath();ctx.moveTo(X+17*u,Y-78*u);ctx.lineTo(X+34*u,Y-70*u);ctx.lineTo(X+17*u,Y-62*u);ctx.fill()}}
function label(x,y,txt,icon){ctx.font=`700 ${Math.max(11,15*cam.z)}px system-ui`;const w=ctx.measureText(txt).width+38*cam.z,X=sx(x)-w/2,Y=sy(y);
ctx.fillStyle='rgba(10,28,32,.78)';ctx.strokeStyle='rgba(232,189,106,.8)';ctx.lineWidth=1;
ctx.beginPath();ctx.roundRect(X,Y-15*cam.z,w,28*cam.z,14*cam.z);ctx.fill();ctx.stroke();
ctx.fillStyle='#fff3d6';ctx.textAlign='center';ctx.fillText((icon?icon+' ':'')+txt,sx(x),Y+4*cam.z)}
function badge(x,y,txt,col){const X=sx(x),Y=sy(y)+Math.sin(time*3+x)*4*cam.z;ctx.beginPath();ctx.arc(X,Y,17*cam.z,0,7);
ctx.fillStyle=col;ctx.fill();ctx.lineWidth=2.5;ctx.strokeStyle='#ffe9bd';ctx.stroke();
ctx.fillStyle='#fff';ctx.font=`900 ${18*cam.z}px system-ui`;ctx.textAlign='center';ctx.fillText(txt,X,Y+6*cam.z)}
function drawCity(){
const g=ctx.createLinearGradient(0,0,0,H);g.addColorStop(0,'#f2a65e');g.addColorStop(.3,'#7d5a4a');g.addColorStop(.55,'#49603c');g.addColorStop(1,'#2d4429');
ctx.fillStyle=g;ctx.fillRect(0,0,W,H);
let sg=ctx.createRadialGradient(sx(980),sy(40),10,sx(980),sy(40),430*cam.z);sg.addColorStop(0,'rgba(255,214,140,.95)');sg.addColorStop(.18,'rgba(255,160,80,.45)');sg.addColorStop(1,'rgba(255,140,60,0)');
ctx.fillStyle=sg;ctx.fillRect(0,0,W,H);
poly([[-100,440],[180,150],[390,440]],'#5d4a5e');poly([[250,440],[560,105],[820,440]],'#6b5468');poly([[700,440],[1010,135],[1340,440]],'#54425c');
poly([[505,200],[560,105],[620,200],[575,175],[540,210]],'#f4e3d0');poly([[955,220],[1010,135],[1065,220],[1025,195],[990,230]],'#f4e3d0');
poly([[40,430],[620,305],[1200,430],[1240,1320],[980,1500],[260,1500],[0,1320]],'#5d7a3e');
for(let i=0;i<240;i++){const x=(i*173)%1240,y=365+(i*291)%1120;ellipse(x,y,26+(i%5)*9,9+(i%3)*4,i%2?'rgba(126,158,78,.35)':'rgba(62,92,45,.35)')}
poly([[170,705],[620,590],[1070,705],[1130,1305],[900,1425],[340,1425],[110,1305]],'#77684c');
poly([[215,730],[620,625],[1025,730],[1075,1285],[880,1390],[360,1390],[165,1285]],'#8a795a');
for(let i=0;i<420;i++){const x=170+(i*137)%900,y=655+(i*211)%720;ellipse(x,y,13,5,i%3?'rgba(190,168,128,.28)':'rgba(90,72,50,.28)')}
street([[620,765],[620,995],[620,1455]],92);street([[620,995],[330,1015]],70);street([[620,995],[930,1015]],70);
street([[620,825],[250,765]],54);street([[620,825],[1010,765]],54);
ellipse(620,995,190,74,'#9b8663');ellipse(620,995,158,58,'#b39b72');
for(let i=0;i<28;i++){const a=i/28*Math.PI*2;ellipse(620+Math.cos(a)*168,995+Math.sin(a)*64,17,7,'rgba(70,55,40,.35)')}
ctx.beginPath();ctx.moveTo(sx(-40),sy(1440));ctx.bezierCurveTo(sx(320),sy(1385),sx(760),sy(1495),sx(1280),sy(1420));
ctx.lineTo(sx(1280),sy(1620));ctx.lineTo(sx(-40),sy(1620));ctx.closePath();
const rg=ctx.createLinearGradient(0,sy(1385),0,sy(1580));rg.addColorStop(0,'#3fa7a0');rg.addColorStop(.5,'#176d7d');rg.addColorStop(1,'#0d4358');ctx.fillStyle=rg;ctx.fill();
ctx.strokeStyle='rgba(255,230,180,.65)';ctx.lineWidth=2.4;
for(let i=0;i<26;i++){const x=((i*173+time*46)%1320)-40,y=1450+(i*47)%120;ctx.beginPath();ctx.moveTo(sx(x),sy(y));ctx.quadraticCurveTo(sx(x+26),sy(y-6),sx(x+58),sy(y));ctx.stroke()}
poly([[548,1395],[692,1395],[716,1525],[524,1525]],'#7b6a52');
for(let i=0;i<7;i++)street([[552,1417+i*17],[688,1417+i*17]],9);
ctx.strokeStyle='#5a4630';ctx.lineWidth=7*cam.z;ctx.beginPath();ctx.moveTo(sx(548),sy(1400));ctx.lineTo(sx(528),sy(1520));ctx.moveTo(sx(692),sy(1400));ctx.lineTo(sx(712),sy(1520));ctx.stroke();
for(const side of[-1,1])for(let i=0;i<6;i++){const x=620+side*(300+i*105),y=1340+Math.abs(i-1)*16;sprite(IMG.muro,x,y,150)}
const draw=[];
TREES.forEach(t=>draw.push({y:t.y,f:()=>{shadow(t.x,t.y,90*t.s);sprite(IMG[t.t],t.x,t.y,105*t.s)}}));
BUILDINGS.forEach(b=>draw.push({y:b.y,f:()=>{
shadow(b.x,b.y,b.w*.92);
if(sel===b){ctx.beginPath();ctx.ellipse(sx(b.x),sy(b.y-8),(b.w*.5+Math.sin(time*5)*7)*cam.z,b.w*.16*cam.z,0,0,7);
ctx.strokeStyle='#ffd98a';ctx.lineWidth=4;ctx.stroke();ctx.strokeStyle='rgba(55,200,174,.75)';ctx.lineWidth=2;ctx.stroke()}
sprite(IMG[b.img],b.x,b.y,b.w,b.locked?.72:1);
if(b.locked){ctx.fillStyle='rgba(16,20,34,.30)';ctx.beginPath();ctx.ellipse(sx(b.x),sy(b.y-90),b.w*.42*cam.z,120*cam.z,0,0,7);ctx.fill()}
const im=IMG[b.img],h=b.w*(im.naturalHeight||300)/Math.max(1,im.naturalWidth||300);
label(b.x,b.y-h-18,b.name+(S.levels[b.id]?' · '+'I'.repeat(S.levels[b.id]):''));
if(b.id==='cuartel'&&S.obj===0)badge(b.x+b.w*.34,b.y-h*.72,'!','#d83a2e');
if(b.id==='cuartel'&&train)badge(b.x+b.w*.34,b.y-h*.72,'◷','#17685e');
if((b.id==='aserradero'||b.id==='granero')&&Math.sin(time*.7+b.x)>0)badge(b.x+b.w*.34,b.y-h*.7,'↑','#1e8a76');
if(b.locked)badge(b.x,b.y-h*.55,'🔒','#39415e')}}));
draw.push({y:1070,f:()=>{shadow(620,1070,190);sprite(IMG.pozo,620,1070,175);
for(let i=0;i<12;i++){const a=time*2+i;ellipse(620+Math.cos(a)*34,960+Math.sin(a*1.7)*10,4,3,'rgba(190,240,255,.85)')}}});
draw.push({y:1165,f:()=>{shadow(470,1165,180);sprite(IMG.carro,470,1165,190)}});
NPCS.forEach(n=>draw.push({y:n.y,f:()=>figure(n.x,n.y,1.05,n.cloth,n.skin,n.carry,n.guard,time*7+n.p*20,n.dir<0)}));
draw.sort((a,b)=>a.y-b.y).forEach(d=>d.f());
if(Math.random()<.3)smoke.push({x:835+Math.random()*30,y:305,t:0});if(Math.random()<.18)smoke.push({x:205,y:565,t:0});
for(let i=smoke.length-1;i>=0;i--){const p=smoke[i];p.t+=.016;p.y-=.45;p.x+=Math.sin(time+p.t*3)*.4;
ellipse(p.x,p.y,12+p.t*22,8+p.t*14,`rgba(240,230,220,${Math.max(0,.32-p.t*.11)})`);if(p.t>3)smoke.splice(i,1)}
atmosphere();
}
function drawWorld(){
const g=ctx.createLinearGradient(0,0,0,H);g.addColorStop(0,'#3a2b4d');g.addColorStop(.35,'#6d5a4a');g.addColorStop(.62,'#4d6b3d');g.addColorStop(1,'#2e4d33');
ctx.fillStyle=g;ctx.fillRect(0,0,W,H);
poly([[-80,365],[220,90],[470,365]],'#55465f');poly([[330,365],[650,40],[950,365]],'#63506a');poly([[800,365],[1090,110],[1330,365]],'#4c3f58');
poly([[590,135],[650,40],[712,135],[668,108],[628,150]],'#f2e2d2');
const pulse=.65+Math.sin(time*2.4)*.2;let bg=ctx.createRadialGradient(sx(620),sy(255),10,sx(620),sy(255),430*cam.z);
bg.addColorStop(0,`rgba(190,90,255,${.55*pulse})`);bg.addColorStop(.45,'rgba(110,40,190,.28)');bg.addColorStop(1,'rgba(80,20,150,0)');
ctx.fillStyle=bg;ctx.fillRect(0,0,W,H);
poly([[60,435],[620,325],[1180,435],[1240,1455],[900,1625],[340,1625],[0,1455]],'#55703d');
for(let i=0;i<300;i++){const x=(i*149)%1240,y=405+(i*239)%1180;ellipse(x,y,30+(i%4)*11,10+(i%3)*4,i%2?'rgba(126,158,78,.32)':'rgba(54,84,42,.34)')}
ctx.beginPath();ctx.moveTo(sx(1050),sy(385));ctx.bezierCurveTo(sx(820),sy(705),sx(1010),sy(1055),sx(760),sy(1645));
ctx.strokeStyle='#1d7d8c';ctx.lineWidth=64*cam.z;ctx.lineCap='round';ctx.stroke();
ctx.strokeStyle='rgba(255,235,190,.55)';ctx.lineWidth=3;ctx.setLineDash([26*cam.z,34*cam.z]);ctx.lineDashOffset=-time*60;ctx.stroke();ctx.setLineDash([]);
street([[620,1330],[620,1040],[760,825],[900,625]],46);street([[620,1040],[380,990],[250,705]],40);
street([[760,825],[650,525],[620,355]],40);street([[620,1040],[900,1070]],38);
ctx.strokeStyle=`rgba(196,110,255,${pulse})`;ctx.lineWidth=7*cam.z;ctx.shadowColor='#a855f7';ctx.shadowBlur=24;
ctx.beginPath();ctx.moveTo(sx(430),sy(435));ctx.lineTo(sx(560),sy(385));ctx.lineTo(sx(620),sy(445));ctx.lineTo(sx(720),sy(375));ctx.lineTo(sx(830),sy(430));ctx.stroke();ctx.shadowBlur=0;
for(let i=0;i<16;i++){const x=450+i*24,y=425+Math.sin(i*2.1)*34,h=34+(i%4)*18;
poly([[x-11,y],[x,y-h],[x+12,y]],i%2?'#7e3fb8':'#a86be0')}
const draw=[];
for(let i=0;i<110;i++){const x=35+(i*181)%1170,y=435+(i*263)%1150;
if(NODES.some(n=>Math.hypot(n.x-x,n.y-y)<195))continue;
draw.push({y,f:()=>{shadow(x,y,80);sprite(IMG[i%2?'pine0':'pine1'],x,y,92+(i%4)*14)}})}
NODES.forEach(n=>draw.push({y:n.y,f:()=>{
shadow(n.x,n.y,n.w);
if(selNode===n){ctx.beginPath();ctx.ellipse(sx(n.x),sy(n.y-6),(n.w*.52+Math.sin(time*5)*7)*cam.z,n.w*.17*cam.z,0,0,7);ctx.strokeStyle='#ffd98a';ctx.lineWidth=4;ctx.stroke()}
if(n.id==='bosque'){for(let i=-2;i<=2;i++)sprite(IMG[i%2?'pine0':'pine1'],n.x+i*62,n.y+Math.abs(i)*16,190-Math.abs(i)*22)}
else sprite(IMG[n.img],n.x,n.y,n.w);
const im=IMG[n.img],h=n.w*(im.naturalHeight||300)/Math.max(1,im.naturalWidth||300);
label(n.x,n.y-h-16,n.name);
if(n.kind==='fight'){badge(n.x+n.w*.36,n.y-h*.75,'⚔','#8e2434');
if(!combat||combat.node!==n)for(let i=0;i<5;i++)figure(n.x-90+i*44,n.y+36+(i%2)*24,.95,'#3d2438','#a88bb0',0,false,time*3+i,i%2)}
if(n.kind==='gather')badge(n.x+n.w*.36,n.y-h*.72,'↑','#1e8a76')}}));
draw.sort((a,b)=>a.y-b.y).forEach(d=>d.f());
if(march){ctx.strokeStyle='rgba(255,217,138,.85)';ctx.lineWidth=4;ctx.setLineDash([12,12]);ctx.lineDashOffset=-time*50;
ctx.beginPath();ctx.moveTo(sx(march.fx),sy(march.fy));ctx.lineTo(sx(march.phase==='out'?march.node.x:NODES[0].x),sy(march.phase==='out'?march.node.y:NODES[0].y));ctx.stroke();ctx.setLineDash([]);
for(let i=0;i<7;i++)figure(march.x+(i%3-1)*38,march.y+Math.floor(i/3)*34,1.02,i?'#17685e':'#8a6a1d','#e8b48c',0,i===0,time*8+i,march.phase==='back');
if(march.phase!=='fight')label(march.x,march.y-122,'Marcha · '+Math.max(0,Math.ceil(march.dur-march.t))+'s','🧭')}
if(combat)drawCombat();
atmosphere();
}
function drawCombat(){const n=combat.node;
combat.arrows.forEach(a=>{ctx.strokeStyle='#ffe9bd';ctx.lineWidth=3;
ctx.beginPath();ctx.moveTo(sx(a.x),sy(a.y));ctx.lineTo(sx(a.x-26),sy(a.y+12));ctx.stroke()});
for(let i=0;i<5;i++){if(combat.enemyHp<=i*(combat.maxHp/5))continue;const x=n.x-90+i*44,y=n.y+36+(i%2)*24;
figure(x,y,1,'#3d2438','#a88bb0',0,false,time*9+i,true);
if(combat.flash>0&&i===combat.hitI){ctx.beginPath();ctx.arc(sx(x),sy(y-48),30*cam.z,0,7);ctx.fillStyle='rgba(255,190,80,.55)';ctx.fill()}}
const bw=240;ctx.fillStyle='rgba(0,0,0,.65)';ctx.beginPath();ctx.roundRect(sx(n.x-bw/2),sy(n.y-335),bw*cam.z,20*cam.z,9);ctx.fill();
ctx.fillStyle='#d83a2e';ctx.beginPath();ctx.roundRect(sx(n.x-bw/2)+3,sy(n.y-335)+3,Math.max(0,(bw*cam.z-6)*combat.enemyHp/combat.maxHp),14*cam.z,7);ctx.fill();
label(n.x,n.y-357,n.name+' · '+Math.ceil(Math.max(0,combat.enemyHp))+' PV','⚔')}
function atmosphere(){
embers.forEach(e=>{e.y-=.22;e.x+=Math.sin(time+e.p)*.35;if(e.y<cam.y-H/cam.z/2){e.y=cam.y+H/cam.z/2;e.x=cam.x+(rnd()-.5)*W/cam.z}
ctx.beginPath();ctx.arc(sx(e.x),sy(e.y),2.2,0,7);ctx.fillStyle='rgba(255,190,100,.75)';ctx.fill()});
birds.forEach(b=>{b.x+=b.sp*.016;if(b.x>1320)b.x=-80;const X=sx(b.x),Y=sy(b.y+Math.sin(time+b.p)*12),f=Math.sin(time*9+b.p)*7*cam.z;
ctx.strokeStyle='rgba(30,22,28,.8)';ctx.lineWidth=2.4;ctx.beginPath();ctx.moveTo(X-13*cam.z,Y+f);ctx.quadraticCurveTo(X,Y-5*cam.z,X+2,Y);ctx.quadraticCurveTo(X+6,Y-5*cam.z,X+16*cam.z,Y+f);ctx.stroke()});
const vg=ctx.createRadialGradient(W/2,H*.46,H*.28,W/2,H*.55,H*.85);vg.addColorStop(0,'rgba(255,150,70,0)');vg.addColorStop(1,'rgba(24,8,20,.42)');
ctx.fillStyle=vg;ctx.fillRect(0,0,W,H);
floats.forEach(f=>{ctx.font='800 19px system-ui';ctx.textAlign='center';ctx.fillStyle=f.col;ctx.shadowColor='#000';ctx.shadowBlur=6;
ctx.fillText(f.txt,sx(f.x),sy(f.y-f.t*55));ctx.shadowBlur=0});
}
let last=performance.now();
function step(now){const dt=Math.min(.05,(now-last)/1000);last=now;time+=dt;
if(!drag&&(Math.abs(cam.vx)>.4||Math.abs(cam.vy)>.4)){cam.tx+=cam.vx;cam.ty+=cam.vy;cam.vx*=.92;cam.vy*=.92;clampCam()}
cam.x+=(cam.tx-cam.x)*Math.min(1,dt*5);cam.y+=(cam.ty-cam.y)*Math.min(1,dt*5);cam.z+=(cam.tz-cam.z)*Math.min(1,dt*5);
NPCS.forEach(n=>{n.p+=n.sp*dt*n.dir;if(n.p>1){n.p=1;n.dir=-1}if(n.p<0){n.p=0;n.dir=1}
const r=ROUTES[n.r],seg=Math.min(r.length-2,Math.floor(n.p*(r.length-1))),f=n.p*(r.length-1)-seg;
n.x=r[seg][0]+(r[seg+1][0]-r[seg][0])*f+Math.sin(n.p*40)*12;n.y=r[seg][1]+(r[seg+1][1]-r[seg][1])*f});
if(train){train.t+=dt;const p=$('pProg');if(p)p.style.width=Math.min(100,train.t/train.dur*100)+'%';
if(train.t>=train.dur){train=null;S.troops+=5;S.power+=90;hud();sWin();toast('5 arqueros listos · Tropas: '+S.troops);advance(1);buildingPanel(BUILDINGS[3])}}
if(march&&march.phase!=='fight'){march.t+=dt;const k=Math.min(1,march.t/march.dur),e=k<.5?2*k*k:1-Math.pow(-2*k+2,2)/2;
const tx=march.phase==='out'?march.node.x:NODES[0].x,ty=(march.phase==='out'?march.node.y:NODES[0].y)-30;
march.x=march.fx+(tx-march.fx)*e;march.y=march.fy+(ty-march.fy)*e;
if(k>=1){if(march.phase==='out'){const n=march.node;
if(n.kind==='fight'){march.phase='fight';march.x=n.x-280;march.y=n.y+90;combat={node:n,enemyHp:n.hp,maxHp:n.hp,t:0,arrows:[],flash:0,hitI:0};toast('¡Contacto! Los arqueros disparan');flyTo(n.x,n.y-130,.82)}
else{gain(n.res,n.amt,n.x,n.y-250);S.gathered++;sCoin();toast('Recolección completada en '+n.name);march.phase='back';march.fx=march.x;march.fy=march.y;march.t=0;march.dur=Math.max(4,Math.hypot(NODES[0].x-n.x,NODES[0].y-n.y)/110)}}
else{march=null;toast('La marcha ha vuelto a Valoria');sCoin()}}}
if(combat){combat.t+=dt;combat.flash-=dt;
if(Math.random()<dt*5){combat.arrows.push({x:march?march.x:combat.node.x-260,y:(march?march.y:combat.node.y)-75,t:0});tone(900,.08,'triangle',.03)}
combat.arrows.forEach(a=>{a.t+=dt*1.7;a.x+=340*dt;a.y-=80*dt});
combat.arrows=combat.arrows.filter(a=>a.t<1);
if(combat.t>.55){combat.t=0;const dmg=9+S.troops*.55+Math.random()*8;combat.enemyHp-=dmg;combat.flash=.22;combat.hitI=Math.floor(Math.random()*5);sHit();
floats.push({x:combat.node.x+(Math.random()-.5)*160,y:combat.node.y-195,txt:'-'+Math.round(dmg),t:0,col:'#ffb0a0'})}
if(combat.enemyHp<=0){const n=combat.node;combat=null;S.wins++;S.power+=160;sWin();
if(S.obj===3)advance(3);
$('rewardText').innerHTML=`${n.name} ha caído ante los arqueros de Valoria.<br><b>+320 madera · +260 comida · +120 piedra</b>`;
S.wood+=320;S.food+=260;S.stone+=120;hud();$('reward').style.display='grid';
if(march){march.phase='back';march.fx=march.x;march.fy=march.y;march.t=0;march.dur=Math.max(4,Math.hypot(NODES[0].x-n.x,NODES[0].y-n.y)/110)}}}
for(let i=floats.length-1;i>=0;i--){floats[i].t+=dt;if(floats[i].t>2.2)floats.splice(i,1)}
ctx.setTransform(DPR,0,0,DPR,0,0);ctx.clearRect(0,0,W,H);
scene==='city'?drawCity():drawWorld();
requestAnimationFrame(step)}
hud();clampCam();requestAnimationFrame(step);
setTimeout(()=>toast('Arrastra para explorar · toca el Cuartel'),900);
