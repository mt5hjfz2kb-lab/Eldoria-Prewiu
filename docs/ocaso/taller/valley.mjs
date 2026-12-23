// Ocaso • miniatures for the illustrated realm, the two resource sites and the city garden.
// Local coordinates: the camera looks down from +Z. One independent, seeded model per call.
export function valley(T,key){
  const root=new T.Group(), M=new Map(), G=new Map()
  root.name=key
  const {sin,cos,PI}=Math, tau=2*PI,V=T.Vector3
  let state=[...key].reduce((a,c)=>Math.imul(33,a)+c.charCodeAt(0)|0,545)
  const rand=()=>((state=Math.imul(state,1664525)+1013904223>>>0)/4294967296)
  const rng=(a,b)=>a+(b-a)*rand(),pick=a=>a[Math.floor(rand()*a.length)]
  const stone=['958572','af9677','806d60','cead85','927b64','b99d80']
  const wood=['8e4924','9d522c','b56a32','b6733c','914822'], iron='443236',gold='e8a139'
  function group(p,x=0,y=0,z=0,a=0,s=1){
    const g=new T.Group();g.position.set(x,y,z);g.rotation.y=a;g.scale.setScalar(s);p.add(g);return g
  }
  function put(p,geo,c,x=0,y=0,z=0,k=0){
    const id=c+'-'+k
    if(!M.has(id))M.set(id,new T.MeshStandardMaterial({color:'#'+c,roughness:k===1?.4:.9,metalness:k===1?.74:0,emissive:k===2?'#'+c:0}))
    const ob=new T.Mesh(geo,M.get(id));ob.position.set(x,y,z);p.add(ob);return ob
  }
  function geometry(id,fn){if(!G.has(id))G.set(id,fn());return G.get(id)}
  function raw(arr){
    const g=new T.BufferGeometry()
    g.setAttribute('position',new T.Float32BufferAttribute(arr,3));g.computeVertexNormals();return g
  }
  function poly(p,c,v,k=0){
    const arr=[]
    for(let i=1;i<v.length-1;i++)arr.push(...v[0],...v[i],...v[i+1])
    return put(p,raw(arr),c,0,0,0,k)
  }
  // Loft irregular rings, with flat bevels that catch light even at tile scale.
  function loft(rows,cap=true){
    const out=[],n=rows[0].length
    for(let j=1;j<rows.length;j++){
      const lo=rows[j-1],hi=rows[j]
      for(let i=0;i<n;i++){
        const next=(i+1)%n
        out.push(...lo[i],...hi[i],...lo[next],...lo[next],...hi[i],...hi[next])
      }
    }
    if(cap)for(let i=1;i<n-1;i++){
      const lo=rows[0],hi=rows[rows.length-1]
      out.push(...lo[0],...lo[i],...lo[i+1],...hi[0],...hi[i+1],...hi[i])
    }
    return raw(out)
  }
  function box(p,c,x,y,z,w,h,d,b=.0,a=0,k=0){
    b=Math.min(b,w*.42,h*.42,d*.42)
    const geo=b?geometry([w,h,d,b].join(':'),()=>{
      const u=w/2,v=d/2,t=h/2
      return loft([[-t,b],[-t+b,0],[t-b,0],[t,b]].map(([Y,q])=>{
        const i=u-q,j=v-q,f=b-.68*q
        return [[i,j-f],[i-f,j],[-i+f,j],[-i,j-f],[-i,-j+f],[-i+f,-j],[i-f,-j],[i,-j+f]].map(([X,Z])=>[X,Y,Z])
      }))
    }):geometry('box',()=>new T.BoxGeometry())
    const m=put(p,geo,c,x,y,z,k)
    if(!b)m.scale.set(w,h,d)
    m.rotation.y=a;return m
  }
  function oval(p,c,x,y,z,w,h=w,d=w,l=0,k=0){
    const m=put(p,geometry('o'+l,()=>new T.IcosahedronGeometry(1,l)),c,x,y,z,k)
    m.scale.set(w,h,d);return m
  }
  function cyl(p,c,x,y,z,r,h,t=r,n=10,k=0){
    const m=put(p,geometry('cy'+n+':'+t/r,()=>new T.CylinderGeometry(t/r,1,1,n)),c,x,y,z,k)
    m.scale.set(r,h,r);return m
  }
  function pole(p,c,a,b,r,t=r,n=7,k=0){
    const v=new V(...b).sub(new V(...a)),l=v.length()
    const mid=v.clone().multiplyScalar(.5).add(new V(...a))
    const m=cyl(p,c,mid.x,mid.y,mid.z,r,l,t,n,k)
    m.quaternion.setFromUnitVectors(new V(0,1,0),v.normalize())
    return m
  }
  function beam(p,c,a,b,w,d=w,bev=0){
    const v=new V(...b).sub(new V(...a)),l=v.length()
    const mid=v.clone().multiplyScalar(.5).add(new V(...a))
    const m=box(p,c,mid.x,mid.y,mid.z,w,l,d,bev)
    m.quaternion.setFromUnitVectors(new V(0,1,0),v.normalize());return m
  }
  function ring(p,c,x,y,z,r,th,n=18,k=0){
    return put(p,geometry('tor'+r+':'+th+':'+n,()=>new T.TorusGeometry(r,th,5,n)),c,x,y,z,k)
  }
  function rock(p,c,x,y,z,w,h,d,a=0){
    const f=rng(.63,.9),n=7,skew=rng(-.23,.23)
    const angles=Array.from({length:n},(_,i)=>[i*tau/n+rng(-.17,.17),rng(.85,1.15)])
    const rows=[[-.12,.84],[.46,1],[.93,f],[1,f*.75]].map(([H,S])=>angles.map(([A,R])=>[
      (cos(A)*S*R+H*skew)*w*.5,h*(H+cos(A)*H*.11+rng(-.045,.045)),sin(A)*S*R*d*.5]))
    const m=put(p,loft(rows),c,x,y,z);m.rotation.y=a;return m
  }
  function tuft(p,x,y,z,h,colors,flowers=false){
    const a=rand()*tau
    for(let i=0;i<6;i++){
      const u=a+i*2.4,w=h*rng(.075,.16),v=h*rng(.48,1.12)
      const dx=cos(u),dz=sin(u),l=h*rng(.38,.93),tip=[x+l*dx,y+v,z+l*dz]
      const b=[x-w*dz,y,z+w*dx],m=[x+l*dx*.36,y+v*.74,z+l*dz*.36],e=[x+w*dz,y,z-w*dx]
      const c=pick(colors)
      put(p,raw([...b,...m,...tip,...e,...tip,...m,...b,...e,...m]),c)
      if(flowers&&i%2===0)oval(p,pick(['ffe7a4','ffd355','fff4d1']),...tip,h*.14,h*.11,h*.14)
    }
  }
  const moss=['797126','828232','a0a044','c0a542','5a622e'],straw=['c18032','b4924c','d7ad5a','edc26b']
  // Break the edge into turf shelves, scree and sparse wildflowers.
  function ground(p,w,d,kind='grass'){
    const camp=kind==='camp',sand=kind==='sand',ash=camp?['675065','423543','584655','554153']:stone
    const base=camp?'46303f':sand?'ae8055':'72612f'
    const edge=Array.from({length:44},(_,i)=>[i*tau/44,rng(.91,1.04)])
    const rows=[[-.13,.91],[-.07,1],[0,.97],[.022,.79]].map(([h,s])=>edge.map(([a,r])=>[cos(a)*r*w*s,h+rng(-.013,.013),sin(a)*r*d*s]))
    put(p,loft(rows),base)
    for(let i=0;i<90;i++){
      const a=i*2.4,r=i<44?rng(.88,.965):rng(.15,.94),x=w*r*cos(a),z=d*r*sin(a),s=rng(.06,.17)
      if(camp||sand||i%4===0){
        rock(p,pick(ash),x,-.039,z,s*1.9,i<44?s*.82:.052,s*1.55,rand()*3)
      }else{
        oval(p,pick(moss),x,-.027,z,s*1.6,s*.57,s*1.3).rotation.y=rand()*PI
      }
      if(!camp&&i%2===0&&r>.56)tuft(p,x,.006,z,rng(.065,.17),sand?straw:moss,i%6===0)
    }
  }
  // A branch is a folded fan with a central spine and two independently curved vanes.
  function fir(p,x,z,h,w,a=0,city=false){
    const g=group(p,x,0,z,a),bark=['5f3920','71432b','8e572a']
    const palette=city?['254639','2f5945','3a664a','51744f','608157','7e945a','9cab67']:
      ['193b30','25432b','394f2e','4c662d','637c2f','839635','aca844']
    const r=h*.042
    cyl(g,bark[1],0,h*.445,0,r,h*.89,.009,9)
    for(let j=0;j<7;j++){
      const q=tau*j/7
      pole(g,pick(bark),[r*3.1*cos(q),.025,r*3.1*sin(q)],[r*.45*cos(q),h*.2,r*.45*sin(q)],r*.55,r*.33,5)
    }
    const tiers=city?5:7
    for(let j=0;j<tiers;j++){
      const f=j/tiers,y=h*((city?.23:.33)+(city?.68:.578)*f)
      const radius=w*(1-.79*f)
      const count=city?10:12, phase=.46*j+rng(-.12,.12)
      const tint=Math.round(4*f)
      const ringpts=Array.from({length:count*2},(_,i)=>{
        const u=tau*i/(2*count)+phase
        return [cos(u),sin(u),i%2?.69:rng(.89,1.06),i%2?.024:rng(-.04,.018)]
      })
      const rows=[[1,-.005],[.66,.064],[.26,.131],[.03,city?.21:.172]].map(([s,v])=>ringpts.map(([xx,zz,k,q])=>[
        xx*radius*k*s,y+h*(v+q*s),zz*radius*k*s]))
      put(g,loft(rows),palette[tint+1])
      for(let i=0;i<count;i++){
        const [dx,dz,size,drop]=ringpts[i*2], len=radius*size
        const baseY=y+h*drop,span=radius*.29
        const b=group(g,0,baseY,0,Math.atan2(dx,dz))

        const col=palette[Math.min(6,tint+(dx<-.18?2:1)+(rand()>.72?1:0))]
        if(j<2)pole(b,'73462b',[0,h*.105,0],[0,-.013,len*.96],r*.33,.006,5)
        if(city){
          const m=oval(b,col,0,.052*h,len*.7,span*1.2,h*.134,len*.43,1)
          m.rotation.x=-.58
          oval(b,palette[tint+1],span*.27,.012*h,len*.86,span*.7,h*.084,len*.24).rotation.x=-.64
        }else{
          const spine=[[0,h*.165-drop*h*.6,len*.16],[0,h*.073,len*.68],[0,-h*.017,len*1.12]]
          for(const s of [-1,1]){
            const a=[span*s,h*.073,len*.5],e=[span*.79*s,h*.008,len*.88],p1=[span*.5*s,-h*.031,len*1.02]
            put(b,raw([...spine[0],...a,...spine[1],...a,...e,...spine[1],...spine[1],...e,...spine[2],...e,...p1,...spine[2]]),col)
            if(dz>-.5&&j<5)for(let t=0;t<3;t++){
              const D=span*(1-t*.23)*s,U=len*(.52+.16*t),H=h*(.084-.031*t)
              const tip=[D*1.34,H-h*.088,U+len*.185]
              put(b,raw([0,H,U,D,H-h*.035,U+.08*len,...tip,D,H-h*.035,U+.08*len,0,H-h*.053,U+.118*len,...tip]),pick([palette[tint+1],col]))
            }
          }
        }
      }
    }
    if(city)oval(g,palette[5],0,h*.925,0,w*.166,h*.092,w*.15,1).rotation.z=-.12
    if(!city)cyl(g,palette[6],.015,h*.964,0,w*.115,h*.122,0,7)
  }
  function grove(){
    ground(root,1.58,.81)
    fir(root,-1.03,-.12,2.38,.84,.42)
    fir(root,1.09,-.22,2.09,.77,-.21)
    fir(root,-.055,.16,3.54,1.19,.25)
    for(const [x,z,r] of [[-.99,.42,.27],[.67,.43,.38],[.1,.71,.29],[-.52,.68,.16]]){
      rock(root,pick(stone),x,.012,z,r,r*.44,r*.73,.25)
    }
    for(let i=0;i<8;i++)tuft(root,rng(-1.32,1.32),.036,rng(.32,.68),rng(.2,.34),moss,i%4===2)
  }
  function garden(i){
    const colors=['254731','315536','43663a','567a42','729142','8fa750','adbd63']
    for(let j=0;j<10;j++){
      const u=(j+i*.49)*2.4,f=j<7?1:.42
      const x=cos(u)*.72*f,z=sin(u)*.52*f
      const y=j<7?rng(.23,.36):rng(.45,.62)
      const r=rng(.39,.54)
      oval(root,colors[j<7?2:3],x,y,z,r,r*.88,r*.93,1).rotation.y=u
      for(let k=0;k<11;k++){
        const v=2.4*k,up=rng(.07,1),rad=Math.sqrt(1-up**2),dx=rad*cos(v),dz=rad*sin(v)
        const c=colors[Math.min(6,Math.round((j<7?1.6:2.6)+up*2-dx*.88+rand()))]
        const m=oval(root,c,x+r*dx*.85,y+r*up*.81,z+r*dz*.83,r*.39,r*.27,r*.31)
        m.rotation.set(-dz*.5,v,dx*.5)
        if(k%3===0){
          const sprig=group(root,x+r*dx*1.04,y+r*up*1.04,z+r*dz*1.01,v)
          for(const sign of [-1,1]){
            oval(sprig,pick(colors.slice(4)),.052*sign,.025,0,.11,.029,.053).rotation.z=sign*.51
          }
        }
      }
      if(j<7)tuft(root,x*1.25,.04,z*1.19,.29,colors.slice(2,5))
    }
  }
  function outcrop(high){
    const p=root
    ground(p,high?1.99:2.26,high?1.48:1.55,high?'sand':'grass')
    const grey=high?['747277','827c79','958d85','a1968f','aa9f90','c1ae95']:['8c7762','9b866f','ae9679','bba588','c2a885','cab698']
    // Slabs are quarried from one tilted stratum, then fractured into unequal ledges.
    const slabs=high?[
      [.12,-.57,1.51,2.52,1.08,-.24,.42],[.67,-.41,.84,2.21,.88,-.2,.39],[1.16,-.05,1.27,1.24,1.14,-.38,.29],
      [-1.12,-.24,.68,1.45,.84,-.35,.61],[-.91,.12,.43,1.29,.91,-.44,.55],[-1.42,.28,.58,.61,.8,-.4,.51],
      [-.17,.54,1.97,.98,.89,-.28,.5],[.74,.5,.56,.81,.97,-.37,.52],[1.35,.59,.65,.49,.5,-.35,.38],
      [-.78,1.03,1.08,.44,.77,-.31,.37],[.02,1.14,.91,.39,.78,-.31,.37]
    ]:[
      [.21,-.78,2.53,1.88,1.02,.27,-.55],[.52,-.96,2.12,1.72,1.16,.33,-.57],
      [.49,-.31,2.21,1.44,.92,.35,-.53],[-.98,-.31,1.09,1.42,.92,.16,-.28],
      [-.34,.04,1.05,1.22,.96,.20,-.26],[-1.52,.38,1.05,.73,.92,.33,-.3],
      [-1.2,.84,.69,.36,.91,.27,-.24],[-.92,.98,.98,.53,.77,.21,-.22],
      [.27,.86,1.44,.64,.78,-.28,.19],[.04,1.39,.94,.33,.51,-.39,.13],[1.73,.27,.68,.38,.54,.32,-.37]
    ]
    for(const [x,z,w,h,d,a,slope] of slabs){
      const g=group(p,x,0,z,a),u=w/2,v=d/2
      const footprint=[[u*.88,-v],[u,-v*.39],[u,v*.64],[u*.64,v],[-u*.65,v],[-u,v*.71],[-u,-v*.57],[-u*.79,-v]]
      const rings=[[.84,-.09],[1,.39],[.94,.91],[.78,1]].map(([f,vv])=>footprint.map(([X,Z])=>{
        const X1=X*f+vv*(high?.098:-.06)+rng(-.04,.04)
        return [X1,(h+X1*slope-Z*.165+rng(-.06,.06))*vv,Z*f+rng(-.035,.035)]
      }))
      put(g,loft(rings),pick(grey.slice(0,4)))

      for(let j=0;j<8;j++){
        const v1=rings[3][j],v2=rings[3][(j+1)%8]
        poly(g,pick(grey.slice(3)),[[high?.098:-.06,h+.052,0],v2,v1])
        if(j>1&&j<5){
          const q=rings[2][j],b=rings[1][j]
          const pt=(t,s)=>q.map((v,i)=>v*(1-t-s)+t*b[i]+s*rings[2][j+1][i]+(i===2?.013:0))
          poly(g,pick(grey),[pt(0,.01),pt(1,0),pt(.22,.15)])
        }
      }
      for(let j=0;j<7;j++){
        const xx=rng(-.24,.43)*u,zz=rng(-.61,.086)*v,yy=h+xx*slope-zz*.165+.036
        if(!high||j<3)oval(g,pick(moss),xx,yy,zz,rng(.087,.211),.047,.098).rotation.z=Math.atan(slope)
      }
    }
    for(let i=0;i<34;i++){
      const a=i*2.4,r=rng(.75,1),x=cos(a)*r*(high?1.84:2.19),z=sin(a)*r*1.41,d=rng(.095,.38)
      if(i%3===0)rock(p,pick(grey),x,.006,z,d,d*.57,d*.83,a)
      else tuft(p,x,.021,z,rng(.085,.24),high?straw:moss,!high&&i%2===0)
    }
  }
  function sun(p,x,y,z,r){
    const g=group(p,x,y,z)
    pole(g,'ffd06a',[0,0,0],[0,0,.011],r*.47,r*.47,16,1)
    ring(g,'ffcd55',0,0,.013,r*.56,r*.036,16,1)
    for(let i=0;i<12;i++){
      const a=i*tau/12,h=r*(i%2?.83:1.12)
      poly(g,'ffc340',[[r*.61*cos(a-.18),r*.61*sin(a-.18),.014],[h*cos(a),h*sin(a),.018],[r*.61*cos(a+.18),r*.61*sin(a+.18),.014]],1)
    }
  }
  function banner(p,x,y,z,w,h,red){
    const g=group(p,x,y,z),c=red?['7c1d17','9a271a','bc391a','d5451b']:['bb3911','e04b0b','f4750b','f86b0e']
    pole(g,'663417',[-w*.67,0,0],[w*.67,0,0],.035,.029)
    for(const s of [-1,1])oval(g,gold,w*.69*s,.0,0,.052,.052,.052,0,1)
    const v=(i,j)=>[(i/8-.5)*w-(red?.17:0)*j*j,-h*j,.025*sin(i*1.4)+.04*j]
    for(let i=0;i<8;i++){
      const a=v(i,.71),b=v(i+1,.71),l=v(i,0),r=v(i+1,0)
      poly(g,c[[1,2,1,2,3,2,1,2][i]],[l,a,b,r])
      poly(g,c[i%3],[a,v(i+.38,(red?[.97,.84,.89,.76,.83,.88,.92,.81]:[.86,.8,.82,1,1,.82,.8,.86])[i]),b])
      if(i%3===0)ring(g,gold,l[0],0,0,.043,.009,9,1).rotation.y=PI/2
    }
    sun(g,red?-.025:0,-h*.35,.044,w*.305)
  }
  function ruin(){
    const p=root,cream=['c4ac87','c2a585','d7b889','b5906e','c8ac89','ad8766','95785f']
    ground(p,1.82,1.438)
    function brick(p,x,y,z,w,h,d,a=0,color=pick(cream)){
      box(p,color,x,y,z,w,h,d,.024,a)
    }
    function arch(p,x,y,z,r,h,d,t,dark){
      const g=group(p,x,y,z)
      const n=Math.max(2,Math.round(h/.15))
      for(let j=0;j<n;j++)for(const s of [-1,1])brick(g,s*(r+t*.5),h*(j+.5)/n,0,t,h/n+.007,d)
      const steps=9
      for(let i=0;i<steps;i++){
        const tip=i===4,th=tip?t*1.28:t,dep=d/2+(tip?.032:0)
        const v=(m,k,a)=>[cos(m)*k,h+sin(m)*k*1.28,a]
        const a=i*PI/steps+.006,b=(i+1)*PI/steps-.006
        const rows=[-dep,dep-.021,dep].map((z,j)=>{
          const u=j===2?.012:0
          return [v(a+u,r+u,z),v(b-u,r+u,z),v(b-u,r+th-u,z),v(a+u,r+th-u,z)]
        })
        put(g,loft(rows),tip?'e8c898':pick(cream.slice(0,4)))
      }
      for(const s of [-1,1])brick(g,s*(r+t*.5),h-.022,0,t*1.22,.093,d+.05)
      if(dark){
        const back=-d*.43
        box(g,'382022',0,h*.5,back,r*2,h,.036)
        const arc=Array.from({length:13},(_,j)=>[cos(j*PI/12)*r,h+sin(j*PI/12)*r*1.28,back])
        poly(g,'382022',arc)
      }
    }
    const tower=group(p,-.64,0,-.17)
    cyl(tower,'765945',0,1.28,0,.57,2.56,.52,16)
    for(let j=0;j<19;j++){
      const n=14,r=j===17?.614:j===16?.578:j<2?.59:.532
      for(let i=0;i<n;i++){
        const a=(i+(j%2)*.5)*tau/n
        if(j===18&&i%2===0)continue
        brick(tower,r*sin(a),j*.146+.073,r*cos(a),2.02*r*Math.tan(PI/n),.147,.156,a)
      }
    }
    arch(tower,-.044,1.69,.583,.074,.39,.136,.075,true)
    // Shattered upper wall with open clerestory and ivy.
    const wall=group(p,.29,0,-.68,.18)
    for(let j=0;j<20;j++){
      for(let i=0;i<7;i++){
        const x=(i-3+(j%2)*.5)*.303
        if(j>[19,19,17,14,13,18,16][i])continue
        if(j>=9&&j<15&&Math.abs(x-.54)<.293)continue
        brick(wall,x,.079+j*.158,0,.309,.159,.35)
      }
    }
    arch(wall,.54,1.38,.14,.193,.69,.35,.105,false)
    const door=group(p,.22,0,.44,.08)
    for(const s of [-1,1])for(let j=0;j<10;j++){
      if(j===9&&s===1)continue
      brick(door,s*.59,j*.154+.077,0,.31,.155,.67)
    }
    for(let j=0;j<3;j++)for(let i=0;i<4-j;i++)brick(door,(i-(3-j)*.5)*.285,1.43+j*.151,0,.29,.153,.6)
    arch(door,0,.315,.29,.326,.56,.35,.142,true)
    for(let j=0;j<5;j++)brick(door,.072*j,.213-j*.043,.56+.173*j,.91+j*.081,.272-j*.044,.252,-.04)
    // A little locked coffer seen through the portal.
    box(door,'7b351c',0,.482,.255,.39,.21,.203,.016)
    pole(door,'8e471c',[-.191,.581,.255],[.191,.581,.255],.108,.108,10)
    for(const s of [-1,1]){
      box(door,gold,s*.132,.493,.364,.038,.223,.026,.004,0,1)
      ring(door,gold,s*.132,.578,.255,.105,.018,12,1).rotation.y=PI*.5
    }
    box(door,'efaa32',0,.544,.384,.075,.09,.028,.004,0,2)
    for(let j=0;j<6;j++)rock(p,pick(cream),1.094+.057*j,.012,1.106-.117*j,.387,.219+.022*j,.382,.317)
    const wing=group(p,1.095,0,-.057,-.51)
    arch(wing,.0,0,.038,.227,.865,.32,.151,false)
    for(let j=0;j<2;j++)brick(wing,.1*j,1.407+j*.153,0,.59-.27*j,.16,.29)
    banner(tower,-.716,2.405,.376,.49,1.56,true)
    for(const [x,z,n] of [[-1.11,.42,3],[-.81,.95,2],[1.22,.55,2],[-1.38,.05,2],[1.48,-.12,3]]){
      for(let j=0;j<n;j++)rock(p,pick(cream),x+j*.125,j*.147,z-j*.054,.49-.027*j,.31,.39,rng(-.4,.4))
    }
    for(let i=0;i<7;i++)cyl(p,pick(cream),-.94+i*.011,.05+i*.054,.94,.138,.064,.136,9)
    for(const [x,y,z,dx,dy,n] of [[-.17,1.83,.819,-.012,-.072,21],[-.17,1.74,.811,.065,-.028,14],[.759,1.48,.812,.009,-.071,13],[.937,2.735,-.282,-.023,-.067,11],[-1.044,1.036,.351,-.025,-.054,14]]){
      for(let i=0;i<n;i++){
        const xx=x+dx*i+sin(i)*.047,yy=y+i*dy
        for(const s of [-1,1])oval(p,pick(moss),xx+.046*s,yy,z+rng(0,.05),.079,.054,.041).rotation.z=s*.64
      }
    }
    for(let i=0;i<15;i++){
      const x=rng(-1.63,-.225),z=rng(.44,.9)
      tuft(p,x,.055,z,rng(.14,.28),moss,i%4===0)
    }
  }
  function camp(){
    const p=root
    ground(p,2.24,1.58,'camp')
    // A fractured plate of volcanic stone scored with purple light.
    for(let i=0;i<8;i++){
      let a=tau*i/8,z=.67,x=-.16
      const n=i<5?5:7
      for(let j=0;j<n;j++){
        const X=x+cos(a+rng(-.45,.45))*.252,Z=z+sin(a+rng(-.48,.48))*.25
        if(Math.hypot(X/2.09,Z/1.49)>1)break
        pole(p,'7421bd',[x,.033,z],[X,.034,Z],.034-j*.004,.032-j*.004,5,2)
        pole(p,'f17bff',[x,.057-j*.003,z],[X,.059-j*.003,Z],.014-j*.001,.011-j*.001,5,2)
        x=X;z=Z
      }
    }
    const stake=['563233','71403a','6c433d','673435','4d2a27']
    for(let j=0;j<21;j++){
      const a=PI*(j+1)/22,x=1.94*cos(a),z=-1.24*sin(a),h=rng(.5,.76)+(j%4===0?.34:0)
      const w=j%4===0?.106:.093
      pole(p,pick(stake),[x,0,z],[x,h,z],w,w*.87)
      cyl(p,'bd8451',x,h+.07,z,w*.88,.16,0,6)
      if(j%4===0)cyl(p,iron,x,h-.1,z,w*1.04,.08,w*1.04,8,1)
      if(j>0)pole(p,'42272a',[1.94*cos(a-PI/22),.364,-1.24*sin(a-PI/22)],[x,.356,z],.05)
    }
    // Six radial seams, a concave roof, double-pitched torn valance and tied-back doorway.
    function tent(x,z,s,a,main){
      const g=group(p,x,0,z,a,s)
      const cloth=main?['8f1732','bb2039','a51839','670d23','90102e','b93443']:['8c3634','a9473c','853033','591b20','7a2225','903c39']
      const N=6,n=N*4,theta=i=>tau*i/n+PI/2-PI/N
      const r=i=>i%4===0?1:.884+.024*cos(i*PI*.5)
      const v=(i,s,y)=>[cos(theta(i))*s*r(i),y,sin(theta(i))*s*r(i)]
      for(let i=0;i<n;i++){
        const c=cloth[i%cloth.length],t=i+1
        const rows=[[1.03,1.065],[.61,1.244],[.273,1.51],[.043,1.819]]
        for(let j=1;j<rows.length;j++){
          const [u,h]=rows[j-1],[u1,h1]=rows[j]
          poly(g,c,[v(i,u,h),v(i,u1,h1),v(t,u1,h1),v(t,u,h)])
        }
        const low=rng(.812,.976)
        poly(g,cloth[(i+2)%6],[v(i,1.03,1.065),v(t,1.03,1.065),v(i+.48,1.016,low)])
        if(i>=4){
          poly(g,cloth[(i+1)%6],[v(i,1.086,.0),v(i,.971,1.043),v(t,.971,1.043),v(t,1.086,.0)])
        }
        if(i%4===0){
          pole(g,'9d5a39',v(i,1.0,0),v(i,1.0,1.178),.057,.05)
          cyl(g,'c38740',...v(i,1,1.194),.056,.139,0,6,1)
          pole(g,'603427',v(i,1,1.01),v(i+4,1,1.01),.05)
          for(const [h,u] of [[.125,.064],[.697,.057],[1.016,.057]])cyl(g,iron,...v(i,1,h),u,.081,u,8,1)
          let prev=v(i,1.04,1.08)
          for(const [u,h] of rows.slice(1)){
            const end=v(i,u*1.016,h+.011)
            pole(g,main?'e88d46':'c58058',prev,end,.011,.011,4);prev=end
          }
          if(i!==0&&i!==4)pole(g,'996244',v(i,1,1.08),v(i,1.33,.03),.013)
        }
      }
      for(const sign of [-1,1]){
        for(let i=0;i<3;i++){
          const x1=sign*(i*.168),x2=sign*((i+1)*.168)
          const b=[sign*(.39+i*.06),i===2?.068:.37-.047*i,.856+i*.02]
          poly(g,cloth[i],[[x1,1.04,.802],b,[x2,1.04,.804]])
          poly(g,cloth[i+3],[b,[sign*(.54+i*.045),.024,.974],[x2,1.04,.804]])
        }
        oval(g,'d29a55',sign*.475,.342,.895,.071,.061,.05,0,1)
      }
      poly(g,'280f20',[[-.52,0,.51],[.52,0,.51],[.52,.98,.51],[-.52,.98,.51]])
      for(const [r,h] of [[.22,1.603],[.149,1.699],[.095,1.751]])cyl(g,'b16a3b',0,h,0,r,.067,r*.71,12,1)
      cyl(g,iron,0,1.923,0,.071,.312,0,7,1)
    }
    tent(-.758,-.254,.96,-.201,true)
    tent(1.09,-.236,.599,.255,false)
    const flag=group(p,.066,0,-1.007,-.08)
    cyl(flag,'6a3826',0,1.038,0,.083,2.08,.063,8)
    cyl(flag,iron,0,2.15,0,.114,.21,0,6,1)
    for(const y of [1.01,1.802,1.987])cyl(flag,'b56a3e',0,y,0,.091,.073,.091,10)
    const hem=[[.047,2.01,.04],[.52,1.93,.085],[1.205,1.84,.01],[.92,1.768,.02],[1.06,1.65,.03],[.643,1.639,.1],[1.236,1.389,.03],[.416,1.444,.095],[.182,1.113,.036],[.061,1.452,.059]]
    for(let i=0;i<hem.length;i++)poly(flag,pick(['79122c','660c27','710f25']),[hem[i],hem[(i+1)%hem.length],[.348,1.735,.129]])
    const diamond=[[.376,1.881,.151],[.492,1.703,.142],[.376,1.526,.15],[.256,1.705,.145]]
    for(let i=0;i<4;i++)pole(flag,'ffe3be',diamond[i],diamond[(i+1)%4],.014)
    pole(flag,'ffe3be',[.376,1.523,.15],[.376,1.382,.15],.012)
    for(const [x,y,z] of [[.26,.19,-.497],[.49,.18,-.34],[.32,.529,-.435]]){
      box(p,'774135',x,y,z,.323,.334,.36,.017)
      for(const s of [-1,1])box(p,'a16047',x+.134*s,y,z+.181,.032,.333,.032)
      beam(p,'ab6246',[x-.126,y-.138,z+.192],[x+.126,y+.138,z+.192],.041)
    }
    // A cast-iron brazier with raised horns around the rift.
    const fire=group(p,-.164,.036,.69)
    for(let i=0;i<7;i++){
      const g=group(fire,0,0,0,i*tau/7)
      pole(g,'382635',[0,.012,.287],[0,.378,.181],.034,.024)
      pole(g,'78424b',[0,.271,.225],[0,.456,.308],.042,0)
    }
    cyl(fire,'442333',0,.227,0,.162,.209,.267,14,1)
    for(const [y,r] of [[.192,.21],[.314,.265]])ring(fire,'aa664a',0,y,0,r,.022,16,1).rotation.x=PI*.5
    cyl(fire,'f663ff',0,.337,0,.238,.017,.24,16,2)
    for(let j=0;j<11;j++){
      const u=j*2.4,r=j===0?0:rng(.05,.178),h=j===0?.547:rng(.121,.406)
      const x=r*cos(u),z=r*sin(u)
      const rings=[[0,1,0],[.32,.81,-.055],[.72,.437,.046],[1,.013,.03]].map(([f,w,q])=>Array.from({length:6},(_,i)=>[x+.081*w*cos(i*PI/3)+q,.319+h*f,z+.078*w*sin(i*PI/3)]))
      put(fire,loft(rings),j%3===0?'ffd2ff':pick(['fc83ff','b013fd','e236fe','f7beff','f242ff']),0,0,0,2)
      if(j%2===0)oval(fire,'e27bff',x,.413+h,z,.012,.027,.014,0,2)
    }
    for(const x of [-1.25,1.137]){
      const g=group(p,x,.05,.804,x<0?.3:-.39,.94)
      for(const s of [-1,1])pole(g,iron,[s*.064,0,0],[s*.038,.255,0],.044,.052)
      cyl(g,'491527',0,.307,0,.177,.303,.108,8)
      oval(g,'642337',0,.532,0,.121,.155,.138,1)
      oval(g,'231426',0,.505,.071,.077,.102,.099)
      for(const s of [-1,1])oval(g,'dc7758',s*.024,.52,.159,.01,.009,.017,0,2)
      pole(g,'6c4031',[.152,0,.044],[.197,.648,.035],.015)
      pole(g,'b68870',[.197,.648,.035],[.201,.765,.035],.03,0,5,1)
    }
  }
  // Mortised spokes, bronze tyres and a through axle. Also used for the quarry's winch.
  function wheel(p,x,y,z,r,depth,kind,a=0){
    const g=group(p,x,y,z,a),water=kind==='water',cart=kind==='cart'
    const n=cart?8:10, seg=cart?16:22,th=r*.072
    const light=water?'ce782c':'a36839',dark=water?'854325':'66391f'
    const axle=depth*.5
    pole(g,dark,[0,0,-axle-.05],[0,0,axle+.062],r*.236,r*.236,12)
    for(const s of [-1,1]){
      const zz=s*axle
      ring(g,water?'d58b39':dark,0,0,zz,r*.891,r*.104,seg)
      ring(g,water?'f2a94e':'c48c4e',0,0,zz+s*th,r*.93,r*.029,seg,1)
      for(let j=0;j<n;j++){
        const u=(j+.26)*tau/n,c=cos(u),d=sin(u)
        beam(g,light,[0,0,zz],[c*r*.88,d*r*.88,zz],r*.101,r*.12,r*.012)
        if(s===1)oval(g,iron,c*r*.88,d*r*.88,zz+r*.1,r*.029,r*.029,r*.024,0,1)
      }
    }
    for(let i=0;i<seg;i++){
      const u=i*tau/seg
      const m=box(g,cart?iron:pick(wood),cos(u)*r*.975,sin(u)*r*.975,0,
        r*(water?.22:.104),tau*r/seg*(cart?1:.72),depth*(cart?1.66:1.04),r*.015)
      m.rotation.z=u
    }
    pole(g,'b87736',[0,0,axle+.021],[0,0,axle+r*.18],r*.251,r*.228,12)
    pole(g,iron,[0,0,axle+r*.18],[0,0,axle+r*.269],r*.126,r*.124,8,1)
    oval(g,'e19d47',0,0,axle+r*.281,r*.072,r*.074,r*.046,0,1)
  }
  function barrel(p,x,z,s){
    const g=group(p,x,0,z,0,s)
    cyl(g,'955125',0,.12,0,.141,.24,.17,12)
    cyl(g,'a06539',0,.342,0,.17,.205,.135,12)
    for(const y of [.054,.205,.39])cyl(g,'56433d',0,y,0,y===.205?.171:.152,.035,y===.205?.173:.15,12,1)
    cyl(g,'69381d',0,.444,0,.129,.012,.129,12)
    ring(g,'cb8142',0,.455,0,.135,.015,12).rotation.x=PI*.5
  }
  function mill(){
    ground(root,2.025,1.52)
    fir(root,-1.34,-.635,2.51,.576,.11)
    fir(root,-.854,-.939,3.06,.552,-.462)
    const p=group(root,.014,.025,-.183,-.52)
    const slate=['394765','354056','3e5069','4b5a72','4a5876','516780']
    function shingle(x,y,z,run,rise,depth,side,rows,n){
      const theta=-side*Math.atan2(rise,run),l=Math.hypot(run,rise),cell=depth/n
      const slope=group(p,x,y,z);slope.rotation.z=theta
      box(slope,'232d46',side*l/2,0,0,l,.08,depth+.045,.014)
      for(let i=0;i<rows;i++){
        const dx=(i+.52)*l/rows
        for(let j=0;j<n;j++){
          const tile=box(slope,pick(slate),side*dx,.065,cell*(j+.5-n*.5),l/rows*1.082,.071,cell*.995,.012)
          tile.rotation.z=.143*side
        }
      }
      for(const s of [-1,1])box(slope,'bb7036',side*l/2,.006,s*(depth*.5+.036),l+.068,.105,.087,.013)
      box(slope,'733a21',side*l,-.021,0,.086,.093,depth+.07,.014)
    }
    function window(g,x,y,z,s){
      const h=group(g,x,y,z,0,s)
      box(h,'422018',0,0,0,.355,.532,.078,.028)
      for(const a of [-1,1])for(let i=0;i<3;i++){
        const Y=.148*(i-1)
        box(h,i===0?'ff7012':'ffae25',a*.073,Y,.043,.121,.121,.039,.009,0,2)
      }
      box(h,'c2793a',0,-.268,.065,.431,.073,.139,.009)
      for(const a of [-1,1])beam(h,'8d421e',[a*.228,.214,.027],[0,.417,.027],.062,.085,.011)
    }
    box(p,'774627',0,.755,0,1.572,1.396,1.445,.029)
    for(let j=0;j<10;j++){
      box(p,pick(wood),0,.193+j*.132,.74,1.557,.129,.052,.009)
      box(p,pick(wood),.786,.193+j*.132,0,.045,.128,1.445,.006)
    }
    for(let j=0;j<7;j++)box(p,pick(wood),0,1.47+j*.123,0,1.533-j*.21,.122,1.47,.007)
    for(let j=0;j<2;j++)for(let i=0;i<6;i++)box(p,pick(stone),(i-2.5)*.274,.077+j*.151,.773,.278,.154,.184,.023)
    for(const a of [-1,1]){
      for(const z of [-.73,.784])box(p,'9c572c',a*.76,.855,z,.121,1.433,.118,.016)
      beam(p,'ce833d',[a*.743,1.06,.825],[a*.356,1.461,.825],.097,.087,.01)
      beam(p,'71371f',[a*.734,1.445,.793],[0,2.226,.793],.086,.096,.008)
    }
    box(p,'a4632b',0,1.432,.812,1.89,.124,.147,.018)
    box(p,'683620',0,1.349,.811,.114,1.823,.112,.014)
    for(const x of [-.414,.387])window(p,x,.913,.81,.907)
    const side=group(p,.83,0,0,PI/2)
    for(const x of [-.335,.345])window(side,x,.951,0,.849)
    for(const sign of [-1,1])shingle(0,2.339,0,.996,.966,1.926,sign,9,10)
    for(let j=0;j<10;j++)pole(p,j%2?'ab6938':'c28143',[0,2.415,-1+j*.2],[0,2.415,-.802+j*.2],.095,.114,8)
    banner(p,0,2.109,1.061,.446,.797,false)
    shingle(.82,1.486,.01,.637,.447,1.812,1,5,10)
    for(const z of [-.749,.737]){
      box(p,'b66a36',1.341,.534,z,.093,1.068,.115,.012)
      beam(p,'ae622b',[1.356,.68,z],[.899,1.21,z],.086,.087,.012)
    }
    for(let j=0;j<7;j++){
      const w=j===6?.351:.269
      box(p,pick(stone),.328,2.088+j*.1,-.402,w,.105,w,.016)
    }
    box(p,'372b2c',.328,2.143+.601,-.402,.214,.026,.214,.008)
    for(let j=0;j<8;j++){
      const r=.072+.031*sin(j*2.7)+.008*(j%3)
      oval(p,pick(['d6c6ad','e9d8bd','f2e7ca']),.318+.051*j,2.807+.053*j,-.396+.012*sin(j),r*1.16,r,r,1)
    }
    barrel(p,1.491,-.564,.965)
    // Mill flume and wheel. Narrow broken strips of water reveal the buckets beneath.
    const water=group(root,-1.066,.028,.475,-.312)
    wheel(water,0,.745,0,.638,.473,'water')
    for(let j=0;j<5;j++)box(water,pick(stone),0,.082+j*.147,.44,.495-j*.054,.155,.352-j*.024,.022)
    box(water,'8f5228',-.37,1.49,-.13,.887,.088,.518,.017)
    for(const a of [-1,1])box(water,'b96d2b',-.37,1.531,-.116+a*.26,.925,.125,.061,.012)
    for(let i=0;i<9;i++){
      const z=-.353+i*.051,w=.046
      const c=pick(['467796','679eb8','7bc2d3','96d8de','d1edf1'])
      let a=[-.75,1.565,z]
      const path=[[.041,1.563],[.344,1.469],[.574,1.207],[.685,.834],[.653,.504],[.562,.117]]
      for(let j=0;j<path.length;j++){
        const [x,y]=path[j],b=[x+rng(-.014,.016),y,z]
        if(i%3!==0||j===0||j===1)beam(water,rand()<.22?'d6eef2':c,a,b,w*.64,w)
        a=b
      }
    }
    for(let i=0;i<39;i++){
      const u=i/38,x=-.936+.616*u,z=.21+u*1.202
      oval(root,pick(['34709a','326086','73b1c2','88c5d8']),x,.055,z,.284-u*.176,.03,.134)
      oval(root,'d6f1ee',x+rng(-.17,.169),rng(.067,.098),z,.051,.035,.048)
    }
    const deck=group(root,.407,.082,.979,-.274,.83)
    for(let i=0;i<5;i++)box(deck,pick(wood),0,.622,i*.12-.261,1.336,.079,.121,.01)
    for(const x of [-.527,.527])for(const z of [-.195,.191])box(deck,'a75a28',x,.336,z,.08,.622,.079,.009)
    pole(deck,'8c918f',[0,.629,.086],[0,.629,.129],.255,.256,22,1)
    for(let i=0;i<12;i++){
      const a=i*PI/12,q=a+.216
      poly(deck,'d8d2bb',[[cos(a)*.251,.629+sin(a)*.251,.128],[cos(q)*.293,.629+sin(q)*.293,.128],[cos(q)*.245,.629+sin(q)*.245,.128]],1)
    }
    pole(deck,'ad5c25',[-.562,.705,.186],[.471,.705,.186],.068,.069,8)
    const logs=group(root,1.175,.057,1.022,-.398)
    for(let i=0;i<3;i++)for(let j=0;j<4-i;j++){
      const x=(j+i*.5-1.5)*.218,y=.112+i*.192,z=rng(.314,.387)
      pole(logs,pick(wood),[x,y,-.492],[x,y,z],.106,.108,10)
      pole(logs,'e9a648',[x,y,z],[x,y,z+.016],.092,.091,10)
      ring(logs,'b67330',x,y,z+.015,.053,.006,10)
      oval(logs,'ad5d27',x+.014,y-.009,z+.02,.011)
    }
    const stump=group(root,-.047,.048,1.168)
    cyl(stump,'8b4e23',0,.131,0,.19,.261,.151,9)
    cyl(stump,'edaf55',0,.272,0,.146,.019,.138,9)
    ring(stump,'b4713e',0,.284,0,.09,.009,10).rotation.x=PI*.5
    pole(stump,'64361d',[0,.341,0],[.294,.631,-.076],.027,.023,7)
    box(stump,'9d9a95',-.004,.343,0,.151,.117,.081,.013,0,1).rotation.z=.564
  }
  function quarry(){
    ground(root,2.067,1.58,'sand')
    const sand=['be915f','dfb681','e5bf8b','c99c71','cea477','cfb490']
    function block(g,x,y,z,w,h,d,c=pick(sand),a=0){
      box(g,c,x,y,z,w,h,d,.024,a)
    }
    for(let j=0;j<4;j++)for(let i=0;i<4-j;i++){
      const x=-1.321+i*.49+j*.025,z=-.829+j*.465
      block(root,x,.222*(4-j),z,.523,.462*(4-j),.51,pick(sand),.125)
    }
    for(let i=0;i<16;i++){
      const u=i/16,x=-1.66+.275*u,z=.815-1.458*u,h=.386+1.364*u
      rock(root,pick(sand),x+rng(-.088,.084),0,z,.49,h,.53,rng(-.2,.22))
      if(i%2===0)tuft(root,x-.088,h,z,.136,moss)
    }
    for(let i=0;i<15;i++){
      const x=rng(-1.51,-.777),z=rng(-1.083,-.943)
      rock(root,pick(stone),x,1.786,z,rng(.152,.414),rng(.136,.308),.329,.091)
    }
    for(let j=0;j<11;j++){
      const u=j/11
      rock(root,pick(sand),1.732-.374*u,0,.378-1.236*u,.55,.321+u*.851,.502,-.2)
    }
    // Braced hoist with a double reeve and a suspended limestone block.
    const crane=group(root,1.039,.053,-.177,.136)
    for(const s of [-1,1]){
      const z=s*.383
      for(const x of [-.483,.48]){
        box(crane,'8a4621',x,.715,z,.151,1.451,.153,.017)
        beam(crane,'a95b21',[x,.616,z+.047*s],[0,1.218,z+.047*s],.108,.104,.01)
        box(crane,'c07839',x,1.379,z,.263,.236,.214,.016)
        oval(crane,iron,x,1.37,z+.119*s,.038,.038,.022,0,1)
      }
      beam(crane,'ab662c',[-.536,.151,z],[.547,1.21,z],.081,.095,.006)
      box(crane,'84451e',0,.161,z,1.128,.128,.116,.017)
      box(crane,'af6225',0,1.361,z,1.328,.141,.161,.014)
      for(const x of [-.394,.389])beam(crane,'a7642d',[x,1.391,z],[0,1.947,z],.131,.128,.013)
    }
    for(let i=0;i<7;i++)box(crane,pick(wood),(i-3)*.178,1.479,0,.181,.078,.983,.009)
    wheel(crane,0,1.934,0,.485,.503,'winch')
    beam(crane,'945023',[-.524,1.39,0],[-1.445,2.472,0],.156,.156,.016)
    beam(crane,'ab652f',[.075,2.117,0],[-1.596,2.502,0],.169,.144,.012)
    const end=[-1.582,2.536,0]
    pole(crane,'71351e',[0,2.438,.021],end,.017)
    pole(crane,'71351e',[0,2.392,-.035],[-1.582,2.521,-.035],.018)
    pole(crane,'905125',[-1.582,2.492,-.172],[-1.582,2.492,.176],.089,.091,10)
    for(const s of [-1,1]){
      ring(crane,'c88944',-1.582,2.492,s*.134,.093,.028,10,1)
      pole(crane,'513224',[-1.582,2.51,s*.081],[-1.582,1.918,0],.022,.023)
    }
    ring(crane,iron,-1.582,1.896,0,.074,.024,12,1)
    pole(crane,iron,[-1.592,1.85,0],[-1.592,1.759,0],.027)
    ring(crane,iron,-1.591,1.697,0,.065,.022,12,1)
    const payload=group(crane,-1.588,1.175,0,-.478)
    block(payload,0,0,0,.631,.381,.489,'f2cfa0')
    for(const a of [-1,1])for(const b of [-1,1]){
      pole(payload,'563723',[.196*a,.195,.246*b],[0,.538,0],.017)
      pole(payload,'563723',[.196*a,-.183,.246*b],[.196*a,.195,.246*b],.017)
    }
    for(const a of [-1,1])box(payload,'563723',a*.196,-.184,0,.034,.039,.496)
    // Weathered orange streamer.
    pole(crane,'67351c',[-1.114,2.37,0],[-1.114,2.943,0],.023)
    oval(crane,'eea543',-1.114,2.943,0,.039,.052,.041,0,1)
    const flag=(i,h)=>[-1.114-i*.148,2.904-i*.017+.051*sin(i*1.35)-h*.165*(1-.067*i),.086*sin(i*.913)]
    for(let i=0;i<8;i++)poly(crane,['d86511','df6d0f','ee8018','d86511'][i%4],[flag(i,0),flag(i+1,0),flag(i+1,1),flag(i,1)])
    const planks=group(root,-.449,.04,.528,.217)
    for(let j=0;j<2;j++)for(let i=0;i<3;i++)block(planks,(i-1)*.379,.145+j*.273*(i===0?0:1),j===0?.12:-.14,.383,.292,.316)
    const cart=group(root,.605,.057,.997,.419)
    box(cart,'693719',0,.318,0,1.13,.098,.479,.015)
    for(const s of [-1,1]){
      for(let j=0;j<2;j++){
        box(cart,pick(wood),0,.402+j*.098,s*.241,1.143,.096,.061,.008)
        box(cart,pick(wood),s*.529,.402+j*.098,0,.047,.097,.424,.009)
      }
      for(const a of [-1,1]){
        wheel(cart,a*.356,.219,s*.304,.218,.071,'cart',s===1?0:PI)
        box(cart,iron,a*.472,.431,s*.279,.046,.273,.023,.004,0,1)
      }
      beam(cart,'884621',[-.519,.281,s*.184],[-.899,.197,s*.184],.053)
    }
    for(let i=0;i<17;i++)rock(cart,pick(sand),rng(-.429,.416),.418,rng(-.152,.152),rng(.152,.233),rng(.121,.258),.185,rand()*3)
    barrel(root,1.533,.41,.894)
    for(let i=0;i<3;i++){
      const a=i*tau/3
      pole(root,'814220',[-1.437+.19*cos(a),.383,.641+.173*sin(a)],[-1.437,.804,.641],.033)
    }
    oval(root,iron,-1.437,.817,.641,.045)
  }
  if(key==='Fir')grove()
  else if(key==='Crag'||key==='Ridge')outcrop(key==='Crag')
  else if(key==='Ruin')ruin()
  else if(key==='Timber')mill()
  else if(key==='Quarry')quarry()
  else if(key==='Camp')camp()
  else if(/^pine_[012]$/.test(key))fir(root,0,0,2.61,1.05,Number(key.slice(-1))*.87,false)
  else if(/^bush_[012]$/.test(key))garden(Number(key.slice(-1)))
  else throw new RangeError('Unknown Ocaso miniature '+key)
  return root
}
