// Eldoria. Taller del sol. Positive Z is the gate. Units are architectural modules.
export function citadel(T,key,n) {
 const root=new T.Group(),pi=Math.PI,cos=Math.cos,sin=Math.sin
 const snow=0xffefd0,ivory=0xeed4a4,wall=0xd6b684,mid=0xbf9868,slate=0x465269,lead=0x263957,ink=0x171d36,
 bronze=0xc2782e,gold=0xffbe43,light=0xffe491,oak=0xa55428,wood=0x6a3323,cedar=0xd67a34,aqua=0x009b9c,teal=0x00727d,
 roof=0x12537a,sea=0x187599,ruby=0xb82e36,ember=0xff9421,lamp=0xffca4e,indigo=0x573094,gem=0x88ffff
 let seed=2031;const rng=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/4294967296),any=a=>a[Math.floor(rng()*a.length)]
 const cache=new Map(),paint=new Map(),V=T.Vector3
 function grp(p,x=0,y=0,z=0,a=0,s=1){let g=new T.Group();p.add(g);g.position.set(x,y,z);g.rotation.y=a;g.scale.setScalar(s);return g}
 function solid(p,c,geometry,x,y,z,w=1,h=1,d=1){
  if(!paint.has(c))paint.set(c,new T.MeshStandardMaterial({color:c,metalness:[gold,light,bronze].includes(c)?.8:.1,emissive:[gem,lamp,ember,0xec99ff].includes(c)?c:0}))
  let m=new T.Mesh(geometry,paint.get(c));m.position.set(x,y,z);m.scale.set(w,h,d);p.add(m);return m
 }
 const unit=new T.BoxGeometry(),bud=new T.IcosahedronGeometry(1,0),orb=new T.IcosahedronGeometry(1,1)
 const box=(p,c,x,y,z,w,h,d)=>solid(p,c,unit,x,y,z,w,h,d)
 const ball=(p,c,x,y,z,w,h=w,d=w,smooth=false)=>solid(p,c,smooth?orb:bud,x,y,z,w,h,d)
 function tube(p,c,x,y,z,r,h,rt=r,m=12){
  let k=(rt/r).toFixed(4)+'x'+m
  if(!cache.has(k))cache.set(k,new T.CylinderGeometry(rt/r,1,1,m))
  return solid(p,c,cache.get(k),x,y,z,r,h,r)
 }
 function rod(p,c,A,B,w,d=w,round=false){
  let a=new V(...A),b=new V(...B),v=b.clone().sub(a),m=a.add(b).multiplyScalar(.5)
  let s=round?tube(p,c,...m,w*.5,v.length(),w*.5,8):box(p,c,...m,w,v.length(),d)
  s.quaternion.setFromUnitVectors(new V(0,1,0),v.normalize());return s
 }
 function shape(p,c,pts,x,y,z,d){
  let path=new T.Shape(pts.map(([a,b])=>new T.Vector2(a,b)))
  return solid(p,c,new T.ExtrudeGeometry(path,{depth:d,bevelEnabled:false,curveSegments:2}),x,y,z)
 }
 function disk(p,c,x,y,z,r,d,m=20){let f=tube(p,c,x,y,z,r,d,r,m);f.rotation.x=pi/2;return f}
 function ring(p,c,x,y,z,r,t){return solid(p,c,new T.TorusGeometry(r,t,6,40),x,y,z)}
 function arch(p,c,x,y,z,w,h,d){
  let r=w/2,pts=[[-r,0],[r,0]]
  for(let i=0;i<=12;i++)pts.push([cos(i*pi/12)*r,h-r+r*sin(i*pi/12)])
  return shape(p,c,pts,x,y,z,d)
 }
 function window(p,x,y,z,w=.2,h=.44,c=lamp){
  arch(p,mid,x,y,z,w*1.35,h+.04,.05);arch(p,ink,x,y,z+.04,w*1.12,h,.04);arch(p,c,x,y+.035,z+.074,w*.73,h-.08,.018)
  box(p,wood,x,y+h*.42,z+.10,w*.84,.03,.03);if(w>.24)box(p,wood,x,y+h*.45,z+.10,.035,h*.8,.03)
  box(p,snow,x,y,z+.05,w*1.58,.063,.20)
 }
 function sun(p,x,y,z,r,c=gold){
  let g=grp(p,x,y,z,0,r)
  for(let i=0;i<8;i++){let a=grp(g);a.rotation.z=i*pi/4;shape(a,c,[[-.155,.30],[0,i%2?.77:1],[.155,.30]],0,0,0,.09)}
  disk(g,bronze,0,0,.07,.45,.16);disk(g,c,0,0,.18,.37,.11)
 }
 function banner(p,x,y,z,s,c=teal){
  let g=grp(p,x,y,z,0,s)
  rod(g,bronze,[-.54,0,0],[.54,0,0],.09,.09,true)
  for(let a of [-1,1])ball(g,gold,a*.55,0,0,.09)
  for(let [w,t,col] of [[.42,0,gold],[.376,.035,c]])shape(g,col,[[-w,0],[-w,-1.23],[0,-1.60],[w,-1.23],[w,0]],0,0,t,.032)
  sun(g,0,-.64,.08,.33);box(g,light,0,-1.16,.08,.68,.038,.06)
 }
 function flag(p,x,y,z,s=1,c=teal,side=1){
  let g=grp(p,x,y,z,0,s);tube(g,wood,0,.53,0,.035,1.08,.025,8);ball(g,gold,0,1.14,0,.078,.115,.078)
  let f=grp(g,0,1.04,0,side*.18);f.scale.x=side
  shape(f,c,[[0,0],[.4,.035],[.71,-.03],[1,-.005],[.75,-.18],[1,-.33],[.61,-.37],[.35,-.29],[0,-.33]],0,0,0,.034)
  box(f,gold,.055,-.165,.04,.05,.32,.045);sun(f,.33,-.126,.04,.155)
 }
 function spire(p,x,y,z,r,h,c=roof,rich=0,m=8){
  let g=grp(p,x,y,z)
  tube(g,lead,0,.01,0,r*1.04,.10,r*1.025,m)
  tube(g,rich?gold:bronze,0,.075,0,r*1.026,.061,r*1.03,m)
  let steps=5
  for(let j=0;j<steps;j++){
   let size=t=>r*(.035+.965*(1-t)**1.28)
   let r0=size(j/steps),r1=size((j+1)/steps),dh=h/steps
   tube(g,j%2==0?c:(c==roof?0x1d6b8a:c),0,.1+dh*(j+.5),0,r0*1.045,dh+.018,r1,m)
   if(rich)for(let k=0;k<m;k++){
    let a=k*pi*2/m
    rod(g,gold,[r0*sin(a),.1+dh*j,r0*cos(a)],[r1*sin(a),.1+dh*(j+1),r1*cos(a)],.023)
   }
  }
  tube(g,gold,0,h+.14,0,.087,.24,.016,8);ball(g,light,0,h+.23,0,.049)
 }
 function tower(p,x,z,r,h,cap,rich=0){
  let g=grp(p,x,0,z),m=12
  tube(g,slate,0,.18,0,r*1.2,.36,r*1.10,m);tube(g,mid,0,.42,0,r*1.11,.25,r,m)
  tube(g,ivory,0,h/2+.24,0,r,h-.48,r*.95,m)
  for(let [a,t,rad,col]of [[.55,.10,1.06,snow],[h-.52,.075,1,gold],[h-.28,.21,1.1,mid],[h-.15,.10,1.16,snow],[h-.045,.11,1.19,ivory]])tube(g,col,0,a,0,r*rad,t,r*rad,m)
  for(let k=0;k<12;k++){
   let s=grp(g,0,0,0,(k+.5)*pi/6)
   if(k%2===0&&h>1.5)window(s,0,h-.99,r*.92,r*.31,.37,k%4==2?ink:lamp)
   box(s,wall,0,h-.37,r*.99,r*.28,.23,r*.25)
   box(s,snow,0,h+.12,r*1.00,r*.47,.28,r*.34)
   box(s,rich?gold:ivory,0,h+.26,r*1.00,r*.50,.06,r*.38)
   if(k%2==0)box(s,mid,0,h*.46,r*.93,r*.24,.09,.062)
  }
  if(cap>0){
   tube(g,rich?teal:wood,0,h+.21,0,r*.90,.52,r*.9)
   for(let k=0;k<8;k++){let a=k*pi/4;box(grp(g,0,0,0,a),ivory,0,h+.28,r*.89,.065,.43,.075)}
   spire(g,0,h+.43,0,r*1.26,cap,roof,rich)
  }else tube(g,slate,0,h+.01,0,r*.9,.05)
  return g
 }
 function gable(p,x,y,z,w,d,h,c=roof,trim=bronze,rich=0){
  let g=grp(p,x,y,z)
  shape(g,ivory,[[-w*.48,0],[0,h],[w*.48,0]],0,0,-d*.46,d*.92)
  for(let side of [-1,1]){
   let a=Math.atan2(h,w/2),length=Math.hypot(w/2,h)
   let s=grp(g,0,h,0);s.rotation.z=-side*a
   box(s,lead,side*length*.53,-.01,0,length*1.065,.105,d)
   for(let k=0;k<5;k++)box(s,k%2?c:(c==roof?0x1e6785:c),side*length*(k+.53)*.21,.061-k*.007,0,length*.222,.09,d*1.012)
   for(let zz of [-1,1])box(s,trim,side*length*.54,.044,zz*d*.51,length*1.12,.148,.085)
   box(s,rich?gold:oak,side*length*1.06,0,0,.07,.12,d*1.08)
   if(w>1)for(let zz of [-.29,.29])box(s,rich?bronze:lead,side*length*.53,.093,d*zz,length*1.05,.043,.049)
  }
  box(g,trim,0,h+.105,0,.146,.11,d*1.12)
  for(let a of [-1,1])ball(g,rich?light:bronze,0,h+.154,a*d*.555,.073,.12,.073)
  box(g,wood,0,0,.47*d,w,.11,.08);box(g,wood,0,h*.46,.47*d,.09,h*.94,.08)
 }
 function gate(p,y,z,w,h){
  let g=grp(p,0,y,z,0,w)
  let H=h/w
  arch(g,mid,0,0,0,1.31,H+.17,.20);arch(g,snow,0,0,.17,1.16,H+.09,.108)
  arch(g,ink,0,0,.26,1,H,.045);arch(g,wood,0,0,.304,.87,H-.06,.032)
  for(let i=-3;i<=3;i++)box(g,i%2?oak:0xa95827,i*.115,.5*(H-.19),.343,.101,H-.22-i*i*.015,.019)
  for(let a of [.13,.48])box(g,lead,0,a,.366,.87,.067,.054)
  for(let x of [-.35,-.19,.19,.35])for(let a of [.13,.48])ball(g,gold,x,a,.408,.021)
  box(g,bronze,0,H*.39,.385,.034,H*.78,.05)
  for(let i=0;i<=8;i++){
   let a=pi*i/8;box(g,i===4?gold:i%2?ivory:snow,.568*cos(a),H-.5+.569*sin(a),.31,.154,i===4?.211:.146,.125).rotation.z=a-pi/2
  }
  for(let x of [-1,1]){box(g,ivory,.58*x,.5*(H-.5),.336,.14,H-.5,.10);box(g,wall,x*.59,.079,.343,.215,.16,.13)}
 }
 function lantern(p,x,y,z,s=1){
  let g=grp(p,x,y,z,0,s)
  for(let [h,r,col] of [[-.12,.105,bronze],[0,.09,lamp],[.12,.13,lead]])tube(g,col,0,h,0,r,h==0?.22:.083,h>0?.046:r,6)
  ball(g,light,0,.193,0,.034)
 }
 function trees(p,x,z,s=1){
  let g=grp(p,x,0,z,0,s)
  for(let j=0;j<3;j++){
   let a=j*2.35;ball(g,[0x37703b,0x69933a,0x94ad3d][j],.16*sin(a),.12,.14*cos(a),.244,.14+.115*rng(),.20,true)
  }
  for(let j=0;j<5;j++)ball(g,any([snow,0xff8829,light]),rng()*.52-.26,.21+rng()*.055,.08+rng()*.20,.042)
 }
 function castle(){
  let g=root,rich=n>=4
  // The gate is fixed on the centre line on all five levels.
  for(let side of [-1,1]){
   let a=grp(g,0,0,0);a.scale.x=side
   let wallWing=grp(a,1.71,0,.92,.35)
   box(wallWing,slate,0,.18,0,2.38,.36,.78)
   box(wallWing,wall,0,.635,0,2.25,.78,.62)
   box(wallWing,snow,0,1.026,0,2.43,.13,.79)
   for(let j=-3;j<=3;j++){
    box(wallWing,ivory,j*.34,1.20,0,.20,.27,.54)
    box(wallWing,n>=4?gold:snow,j*.34,1.345,0,.235,.066,.58)
    if(j%2===0){box(wallWing,mid,j*.34,.57,.34,.15,.83,.14);box(wallWing,ivory,j*.34,.97,.34,.22,.11,.18)}
   }
   for(let j=0;j<4;j++)box(wallWing,mid,(rng()-.5)*1.76,.36+j*.15,.317,.23,.09,.04)
   banner(wallWing,0,1.06,.43,.525,n===5?indigo:teal)
   box(a,wall,2.38,.65,-.42,.51,1.19,1.65)
   box(a,ivory,2.38,1.29,-.42,.62,.12,1.71)
   tower(a,2.69,.36,.482+n*.012,1.18+n*.141,(n>=4||side<0&&n>=2)?.57+.071*n:0,rich)
   if(n<4&&side==1)flag(a,2.69,1.62+n*.12,.36,.82)
   let high=side<0||n>=2
   tower(a,1.99,-1,.49,high?2.45+n*.155:1.55,high?.72+n*.078:0,n>=3)
   if(high)flag(a,1.99,3.825+n*.226,-1,.56,teal)
   if(n>=3) {
    let porch=grp(a,2.24,0,-.28,.27)
    for(let i=0;i<3;i++){let x=i*.28-.28;box(porch,ivory,x,1.68,.78,.073,.64,.097)}
    box(porch,mid,0,1.45,.78,.97,.09,.16)
    box(porch,rich?gold:bronze,0,1.93,.78,.99,.065,.16)
    if(rich)gable(porch,0,1.98,.49,.98,.90,.38,teal,gold,1)
   }
   let w=grp(a,1.37,n===1?-.3:0,-.32,.19)
   box(w,ivory,0,1,0,1.18,1.82,1.5)
   gable(w,0,1.91,0,1.37,1.7,.67,roof,rich?gold:bronze,rich)
   window(w,0,1.29,.74,.27,.51)
   for(let j=0;j<3;j++)trees(a,1.10+.59*j,1.67-.17*j,.63+.35*rng())
   for(let j=0;j<5;j++)ball(a,any([slate,mid,0x8e8990]),2.18+.23*j,.17,.87-j*.067,.29,.21+rng()*.18,.28)
   trees(a,2.96,.72,.72)
  }
  let hallY=2.35+n*.276
  box(g,ivory,0,(hallY+.2)/2,-.37,2.13,hallY-.2,1.74)
  for(let side of [-1,1]){box(g,snow,side*.96,hallY*.5,.53,.23,hallY,.20)
   if(n>=3)tower(g,side*1.08,-.06,.281,hallY-.27,.728+n*.073,rich)
  }
  for(let j=-1;j<=1;j++)window(g,j*.51,hallY-.78,.51,.29,.588)
  box(g,rich?gold:snow,0,hallY-.91,.58,2.28,.14,.24)
  gable(g,0,hallY,-.37,2.38,2.084,1.0,roof,rich?gold:bronze,rich)
  sun(g,0,hallY+.37,.66,.33)
  if(n>=4)for(let s of [-1,1]){
    let archway=grp(g,s*.65,0,.5)
    banner(archway,0,hallY-.83,.26,.43,n==5?indigo:teal)
    tower(g,1.56*s,-1.46,.325,hallY+.02,.88,n==5)
  }
  if(n==3){for(let s of [-1,1])banner(g,s*.68,hallY-.86,.72,.44)}
  if(n==5){
    for(let s of [-1,1]){tower(g,s*2.85,-.68,.288,2.33,.845,1)
    banner(g,2.68*s,1.56,.915,.36,indigo)}
  }
  if(n==2)flag(g,0,hallY+1.12,0,.68)
  if(n>=3){
   let h=hallY+.34+n*.059
   tube(g,ivory,0,h-.51,-.85,.739,1.02,.739,10)
   if(n<5)spire(g,0,h,-.85,n===4?.97:.66,n===4?1.54:1.04,n===4?aqua:roof,1,10)
   else{
    tube(g,gold,0,h,-.85,.72,.22,.77);ball(g,teal,0,h+.105,-.85,.75,.66,.75,true)
    for(let i=0;i<8;i++){let a=grp(g,0,h,-.85,pi*i/4);rod(a,gold,[0,.15,.74],[0,.72,.31],.058)}
    ring(g,gold,0,h+.94,-.85,.56,.052)
    ring(g,indigo,0,h+.94,-.85,.47,.036)
    solid(g,0x8055e9,new T.OctahedronGeometry(1),0,h+1.0,-.85,.235,.40,.22);solid(g,0xec99ff,new T.OctahedronGeometry(1),0,h+1.01,-.72,.125,.238,.14)
    for(let i=0;i<8;i++){let a=grp(g,0,h+.94,-.85);a.rotation.z=i*pi/4;ball(a,light,0,.585,0,.055,.126,.055)}
   }
  }
  let portal=grp(g,0,0,1.8);portal.scale.y=n==1?.824:n===2?.94:1;g=grp(portal,0,0,-1.8);
  box(g,ivory,0,.85,1.18,1.72,1.73,.84)
  for(let s of [-1,1]){
   box(g,wall,.85*s,.91,1.48,.24,1.82,.59);box(g,snow,s*.85,1.825,1.47,.31,.16,.67)
   box(g,slate,s*.85,.15,1.47,.38,.30,.71)
   lantern(g,s*.84,1.11,1.84,.92)
   if(n>=3)spire(g,s*.85,1.89,1.47,.248,.42,teal,1,4)
  }
  gate(g,.031,1.43,1.065,1.27)
  for(let j=0;j<3;j++)box(g,[slate,mid,snow][j],0,.019+j*.036,1.99-.08*j,1.52-.081*j,.061,.39-.06*j)
  if(n>1)gable(g,0,1.77,1.28,1.77,1.038,.534,rich?teal:roof,gold,1);else{box(g,wood,0,1.79,1.23,1.65,.21,.97);for(let j=-2;j<=2;j++)box(g,ivory,j*.304,1.99,1.3,.178,.225,.7)}
  disk(g,lead,0,1.84,1.855,.268,.127);ring(g,light,0,1.84,1.926,.254,.027);sun(g,0,1.84,1.948,.223,n===5?gem:gold)
 }
 function workshop(){
  const g=root,rich=n>=4,woodtone=n>2?ivory:0xe9a962
  function shed(x,z,w,d,h,a=0,paint=roof,door=true){
   let p=grp(g,x,0,z,a),f=d*.5
   box(p,slate,0,.15,0,w+.11,.29,d+.10)
   box(p,woodtone,0,h*.5+.11,0,w,h-.22,d)
   for(let b of [-1,1]){
    for(let s of [-1,1]){
     box(p,n>3?wall:wood,s*(w/2-.022),h*.5,b*(f-.02),.141,h,.145)
     box(p,snow,s*(w/2-.02),.229,b*(f-.02),.188,.24,.188)
    }
    for(let y of [.35,h-.06])box(p,oak,b*w*.5,y,0,.105,.115,d+.13)
    for(let j=0;j<3;j++){let l=grp(p,b*w*.5,0,(j-1)*d*.249,b*pi/2);window(l,0,h*.418,0,.20,h*.39,j==1?lamp:ink)}
   }
   for(let y of [.31,h-.07])box(p,wood,0,y,f,w+.15,.13,.143)
   if(door){
    let scale=Math.min(.83,h*.602,w*.506),s=grp(p,0,.012,f-.104,0,scale)
    gate(s,0,0,1.04,1.22)
    if(w>1.69)for(let b of [-1,1])lantern(p,b*w*.38,h*.62,f+.135,.98)
   }
   gable(p,0,h,0,w+.22,d+.33,w*.395,paint,rich?gold:cedar,rich)
   sun(p,0,h+w*.135,(d+.33)*.46+.039,w*.106)
   if(n>=3){
    box(p,slate,-w*.25,h+w*.21,-d*.25,.26,.88,.33)
    box(p,mid,-w*.25,h+w*.21+.4,-d*.25,.34,.15,.41)
    box(p,ink,-w*.25,h+w*.21+.49,-d*.25,.22,.032,.24)
   }
   if(n>=4)flag(p,0,h+w*.395+.13,d*.20,.65)
   return p
  }
  function barrel(x,z,s=1,y=.05){
   let p=grp(g,x,y,z,0,s)
   tube(p,oak,0,.145,0,.178,.29,.206,10);tube(p,cedar,0,.42,0,.206,.26,.178,10)
   for(let j of [.08,.295,.496])tube(p,lead,0,j,0,j==.295?.218:.202,.051,undefined,10)
   tube(p,bronze,0,.551,0,.156,.016)
  }
  function crate(x,z,s=1,y=.04){
   let p=grp(g,x,y,z,.073,s)
   box(p,oak,0,.26,0,.52,.52,.52)
   for(let a=0;a<4;a++){
    let f=grp(p,0,0,0,a*pi/2)
    for(let b of [-1,1]){box(f,cedar,b*.23,.26,.26,.047,.52,.058);box(f,cedar,0,.26+.22*b,.26,.50,.051,.056)}
    rod(f,0xeb9f58,[-.211,.045,.268],[.211,.46,.268],.059)
   }box(p,cedar,0,.53,0,.56,.05,.56)
  }
  function logs(x,z,len,count,angle){
   let p=grp(g,x,.08,z,angle)
   for(let j=0;j<count;j++)for(let i=0;i<count-j;i++){
    let u=(i-(count-1-j)*.5)*.251,h=.118+.209*j,t=rng()*.13
    disk(p,i%2?oak:wood,u,h,t,.126,len,10)
    disk(p,0xe99b47,u,h,t+len*.5,.099,.026,10)
    disk(p,0x964821,u,h,t+len*.5+.017,.059,.013,10)
    disk(p,light,u,h,t+len*.5+.029,.03,.01,8)
   }
  }
  function wheel(p,x,y,z,s){
   let v=grp(p,x,y,z,pi/2,s)
   for(let j=0;j<14;j++){
    let k=grp(v);k.rotation.z=2*pi*j/14
    box(k,cedar,0,.81,0,.225,.061,.502)
    for(let t of [-1,1]){
     if(j%2==0)box(k,oak,0,.43,t*.19,.074,.84,.081)
     box(k,wood,0,.746,t*.223,.376,.098,.084)
     ball(k,gold,0,.74,t*.28,.033)
    }
   }
   disk(v,slate,0,0,0,.256,.61);disk(v,bronze,0,0,.331,.174,.064);disk(v,gold,0,0,.37,.09,.04)
  }
  function silo(x,z,r,h){
   let p=grp(g,x,0,z)
   tube(p,slate,0,.13,0,r+.11,.26,r+.067)
   tube(p,cedar,0,h/2,0,r,h,r,16)
   for(let i=0;i<16;i++){
    let f=grp(p,0,0,0,i*pi/8)
    box(f,oak,0,h/2,r,.04,h,.045)
   }
   for(let b of [.18,.52,.9])tube(p,lead,0,b*h,0,r+.033,.088,r+.033,16)
   tube(p,gold,0,h-.065,0,r+.057,.136,r+.06,16)
   for(let j=0;j<5;j++){
    let R=r*1.25,dh=r*.207
    tube(p,[0xc87b24,0xe89426,0xf4af32,0xffcb4f,0xffdf74][j],0,h+j*dh,0,R*(1-j/5),dh+.01,R*(.755-j*.185),16)
   }
   ball(p,gold,0,h+r,.0,.08,.157,.08)
   for(let b of [-1,1])box(p,snow,b*.125,h*.48,r+.086,.042,h,.052)
   for(let k=0;k<h/.178;k++)box(p,oak,0,k*.178,r+.108,.29,.052,.044)
  }
  function crane(x,z,s){
   let p=grp(g,x,0,z,-.11,s)
   box(p,lead,0,.14,0,.57,.28,.66);box(p,wood,0,1,0,.181,2,.22)
   rod(p,cedar,[0,1.68,-.52],[0,2.38,1.84],.21)
   rod(p,oak,[0,.62,0],[0,2.17,1.24],.13)
   rod(p,wood,[0,1.91,-.41],[0,2.36,1.77],.057)
   for(let v of [.36,1.57,1.93])box(p,bronze,0,v,0,.24,.082,.26)
   let k=grp(p,0,2.34,1.67,pi/2);disk(k,slate,0,0,0,.171,.27);disk(k,gold,0,0,.144,.097,.04)
   for(let a of [-1,1])rod(p,wood,[a*.09,2.34,1.67],[a*.09,1.25,1.67],.023)
   box(p,iron,0,1.24,1.67,.34,.12,.17)
   for(let a of [-1,1])rod(p,wood,[0,1.29,1.67],[a*.32,.94,1.67],.036)
   box(p,0xacaab0,0,.779,1.67,.69,.38,.53)
   for(let a of [-1,1])box(p,lead,a*.24,.78,1.67,.053,.40,.56)
  }
  let iron=0x465269
  if(n===0){
   for(let x of [-1,1])for(let z of [-1,1]){
    box(g,wall,x,.124,z,.33,.23,.33);box(g,oak,x,1,z,.144,1.86,.144)
    rod(g,wood,[x,1.85,z],[0,2.55,z],.122)
   }
   for(let z of [-1,1])for(let j of [.48,1.64])box(g,cedar,0,j,z,2.28,.157,.135)
   for(let x of [-1,1])for(let j of [.48,1.64])box(g,cedar,x,j,0,.16,.154,2.36)
   rod(g,cedar,[0,2.55,-1],[0,2.55,1],.136)
   for(let j=0;j<6;j++)box(g,oak,-.97,.24+j*.208,0,.097,.187,1.92)
   rod(g,wood,[-1,.37,1],[1,1.63,1],.089)
   for(let j of [-.24,.24])rod(g,oak,[j,.12,1.9],[j,2.03,1],.071)
   for(let i=0;i<8;i++)box(g,ivory,0,.18+i*.24,1.89-i*.116,.53,.067,.067)
   logs(1.48,.15,2.21,3,.18);crate(-.78,1.39);return
  }
  if(key==='sawmill_i_hd'){
   const hall=shed(-.15,-.43,2+n*.083,1.66,1.21+n*.128)
   wheel(hall,1.31+n*.046,.867,.04,.90+n*.061)
   logs(.77,1.18,1.51,2+Math.floor(n/2),1.31)
   if(n>1){let g1=grp(g,-1.69,0,-.25)
    for(let a of [-1,1])for(let b of [-1,1])box(g1,oak,.49*a,.61,.754*b,.10,1.21,.12)
    gable(g1,0,1.18,0,1.32,1.73,.45,n>2?roof:oak,cedar)
    logs(-1.72,-.16,1.57,3,0)}
   if(n>=3)banner(hall,-.84,1.47,.945,.41);if(n>3){crate(-1.81,1.126);barrel(-1.25,1.40);banner(hall,.83,1.68,.945,.44)}
   if(n==5){tower(g,-1.44,-1.17,.423,2.22,.75,1);logs(-1.12,1.211,.96,2,.14)}
   barrel(-.84,.92);trees(g,1.97,-.9,.85)
  }else if(key==='barracks'){
   let hall=shed(.15,-.76,2.59,1.54,1.17+n*.109,0,n===1?oak:roof)
   for(let b of [-1,1])banner(hall,b*.902,1.27,.927,.53,n<3?ruby:teal)
   if(n>=2)tower(g,-1.34,-.67,.536,1.67+.12*n,n>=3?.78:0,rich)
   if(n>=4)tower(g,1.55,-.77,.467,1.913,.76,n===5)
   for(let i=0;i<Math.min(n+1,3);i++){
    let p=grp(g,-1.56+i*.69,0,.972+.137*i,-.192+i*.23)
    for(let b of [-1,1])rod(p,oak,[b*.273,0,0],[0,.91,0],.066)
    for(let j=0;j<5;j++)disk(p,[wood,snow,ruby,snow,ruby][j],0,.67,.031+j*.042,.316-j*.064,.069,20)
   }
   for(let a of [-1,1]){box(g,wood,1.67,.46,.841+a*.47,.11,.93,.12);ball(g,gold,1.67,.99,.84+a*.47,.076)}
   for(let h of [.31,.72])box(g,oak,1.69,h,.84,.11,.095,1.064)
   for(let j=0;j<n+1;j++){let z=.431+j*.152;rod(g,oak,[1.78,0,z],[1.656,1.361,z],.046);ball(g,0xbad1d7,1.647,1.36,z,.069,.186,.06)}
   if(n===5){flag(g,-1.34,3.664,-.67,.732);crate(1.15,.85);crate(.83,1.46,.86)}
   trees(g,-1.68,-.04,.986)
  }else if(key==='granary'){
   silo(n==1?-.115:-.65,-.48,.741,1.54+.172*n)
   if(n>=2)silo(.624,-.95,.591,1.62+n*.146)
   if(n>2)shed(.696,.354,1.44,1.284,1.40+n*.06,.162,n==3?oak:roof)
   if(n==5)silo(1.38,-.50,.439,1.589)
   for(let i=0;i<n+2;i++){
    let x=(n===1?-.45:-1.071)+.336*(i%4),z=.672+Math.floor(i/4)*.391
    ball(g,i%2?ivory:0xffce76,x,.293,z,.237,.316,.231,true);tube(g,oak,x,.535,z,.093,.083)
    tube(g,wall,x,.618,z,.068,.094,.133,8)
   }
   if(n>=4){crate(-1.07,1.54,.8);barrel(-.636,1.58,.9)}
   trees(g,n==1?-.85:-1.27,.175,.99);trees(g,n<3?.69:1.26,n<3?.26:1.11,.86);if(n<3){barrel(.39,.66,.82);trees(g,.67,-.55,.65)}
  }else{
   for(let k=0;k<4;k++)for(let j=0;j<5-k;j++){
    let x=-1.94+j*.505+.121*k,z=.91-k*.62,h=.42+.39*k+.075*rng()
    let p=grp(g,x,0,z,rng()*.18)
    box(p,any([0x96939b,0x777e8d,0xcac1ae,0x9ba7ae]),0,h*.5,0,.531,h,.72)
    box(p,0xdbd6c6,0,h-.027,0,.528,.068,.692)
    if(k>1)ball(g,any([0xa6a7af,0x838792,0xc2b59b]),x,h,z,.391,.32+rng()*.379,.415)
   }
   crane(-.28,-.48,.85+.089*n)
   if(n>=2)shed(1.15,-.605,1.47,1.12,1.025+n*.139,-.18,n>2?roof:oak)
   for(let j=0;j<n;j++){let x=1.644+.484*(j%2),y=.177+Math.floor(j/2)*.338;box(g,j%2?0xa9a6a4:0xd9cdb6,x,y,.482,.515,.328,.6)}
   if(n>=4)crate(-1.79,1.46,.675);if(n>=3)barrel(.709,.336,.86);if(n===5)tower(g,1.836,-1.041,.41,1.865,.68,1)
   if(n===5){barrel(1.96,-.53,1.09);crate(2.017,-1.172,.947);flag(g,-.384,2.348,-.53,.61)}
   trees(g,-2.14,.984)
  }
  if(key==="granary"&&n<=2)return;
  for(let i=0;i<6;i++)trees(g,-1.6+i*.63,-1.37-.148*rng(),.579+.519*rng())
  for(let s of [-1,1])trees(g,s*1.565,.992,.716)
 }
 if(key==='keep')castle()
 else workshop()
 return root
}
