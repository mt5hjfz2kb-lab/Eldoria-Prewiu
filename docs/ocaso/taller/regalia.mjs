// Orthographic bas-reliefs for the eight existing CoronaBrecha glyphs.
// +Z is the front, +Y the top. No canvas, camera, textures or runtime services.
export function regalia(T, key) {
  const keys=['city','army','resources','heroes','world','task','mail','hammer'];
  if (!keys.some(n=>'icon_'+n===key)) throw new RangeError('Unknown Eldoria icon '+key);
  const root=new T.Group();
  root.name=key;
  const pi=Math.PI, sin=Math.sin, cos=Math.cos;
  const V=T.Vector3, up=new V(0,1,0);
  const gold=0xefad40, light=0xffdb7a, glint=0xffefb5, bronze=0x9a5322, umber=0x5c3122;
  const blue=0x194572, navy=0x102845, azure=0x237799, teal=0x1abaad, mint=0x88fae1;
  const iron=0x54637b,steel=0x91acc3,silver=0xd4e1e9,night=0x101525;
  const wine=0x70182e, lacquer=0xb6223b, red=0xe53a38, pink=0xfe7860;
  const parchment=0xffdfa1, vellum=0xffedc4, edge=0xd08c48;
  const mats=new Map(), units=new Map();
  function mesh(p,geo,color,x=0,y=0,z=0,w=1,h=1,d=1){
    if(!mats.has(color)){
      const metal=[gold,light,glint,bronze,steel,silver,iron].includes(color);
      mats.set(color,new T.MeshStandardMaterial({color,roughness:metal ? .34 : .69,metalness:metal ? .63 : .03}));
    }
    const o=new T.Mesh(geo,mats.get(color));
    o.position.set(x,y,z);o.scale.set(w,h,d);p.add(o);return o;
  }
  function group(p,x=0,y=0,z=0,a=0){
    const o=new T.Group();o.position.set(x,y,z);o.rotation.z=a;p.add(o);return o;
  }
  function unit(id,build){
    if(!units.has(id))units.set(id,build());return units.get(id);
  }
  const ell=(p,c,x,y,z,w,h=w,d=w)=>mesh(p,unit('orb',()=>new T.SphereGeometry(1,14,9)),c,x,y,z,w,h,d);
  const box=(p,c,x,y,z,w,h,d)=>mesh(p,unit('box',()=>new T.BoxGeometry()),c,x,y,z,w,h,d);
  function cyl(p,c,x,y,z,r,h,rt=r,n=24){
    const geo=unit([n,rt/r].join(':'),()=>new T.CylinderGeometry(rt/r,1,1,n));
    return mesh(p,geo,c,x,y,z,r,h,r);
  }
  function link(p,c,a,b,r,t=r,n=10){
    const v=new V(...b).sub(new V(...a));
    const o=cyl(p,c,...a.map((f,i)=>(f+b[i])/2),r,v.length(),t,n);
    o.quaternion.setFromUnitVectors(up,v.normalize());return o;
  }
  function curve(p,c,points,r,n=16,sides=7){
    const path=new T.CatmullRomCurve3(points.map(v=>new V(...v)));
    return mesh(p,new T.TubeGeometry(path,n,r,sides,false),c);
  }
  function disk(p,c,x,y,z,r,d=.04,n=36){
    const o=cyl(p,c,x,y,z,r,d,r,n);o.rotation.x=pi/2;return o;
  }
  function rim(p,c,x,y,z,r,w,n=36){
    return mesh(p,new T.TorusGeometry(r,w,8,n),c,x,y,z);
  }
  function relief(p,c,pts,z,d=.055,b=.012){
    const shape=new T.Shape(pts.map(v=>new T.Vector2(...v)));
    shape.closePath();
    const geo=new T.ExtrudeGeometry(shape,{steps:1,depth:d,bevelEnabled:b>0,bevelThickness:b,bevelSize:b,bevelSegments:2});
    return mesh(p,geo,c,0,0,z-d);
  }
  function facet(p,c,A,B,C){
    const geo=new T.BufferGeometry();
    const verts=[...A,...B,...C];
    const facing=(B[0]-A[0])*(C[1]-A[1])-(C[0]-A[0])*(B[1]-A[1]);
    geo.setAttribute('position',new T.Float32BufferAttribute(verts,3));
    geo.setIndex(facing<0?[0,2,1]:[0,1,2]);geo.computeVertexNormals();
    return mesh(p,geo,c);
  }
  function star(p,x,y,z,r,stretch=1,face=light,shade=gold){
    const o=group(p,x,y,z);o.scale.y=stretch;
    for(let i=0;i<4;i++){
      const g=group(o,0,0,0,pi*i/2);
      const apex=[0,r,0],center=[0,0,r*.32],a=r*.235;
      facet(g,face,[-a,a,0],apex,center);
      facet(g,shade,[a,a,0],apex,center);
    }
    return o;
  }
  function stone(p,x,y,z,r){
    disk(p,bronze,x,y,z,r*1.12,r*.37,12);
    rim(p,light,x,y,z+r*.16,r,.13*r,12);
    const o=group(p,x,y,z+r*.23);
    for(let i=0;i<8;i++){
      const A=pi*i/4,B=A+pi/4;
      facet(o,[teal,mint,teal,azure,blue,azure,blue,azure][i],
        [0,0,.53*r],[r*cos(A),r*sin(A),0],[r*cos(B),r*sin(B),0]);
    }
    return o;
  }
  function wax(p,x,y,z,r){
    const o=group(p,x,y,z);o.scale.setScalar(r);
    disk(o,wine,0,0,0,1,.26);
    for(let i=0;i<10;i++){
      const a=i*pi/5;ell(o,i<5?red:lacquer,.85*cos(a),.85*sin(a),.05,.28+.06*sin(i*2),.26+.056*cos(i*2),.18);
    }
    disk(o,lacquer,0,0,.15,.86,.24);
    rim(o,red,0,0,.26,.82,.085);
    rim(o,wine,0,0,.27,.68,.054);
    star(o,0,0,.30,.48,1.21,glint,gold);
    return o;
  }
  function scroll(p,x,y,z,w,r,c=parchment){
    const o=group(p,x,y,z);o.rotation.y=-.26;o.rotation.z=pi/2;
    cyl(o,c,0,0,0,r,w);
    for(const s of [-1,1]) {
      cyl(o,edge,0,s*(w/2-.022),0,r+.003,.038);
      cyl(o,c,0,s*w/2,0,r*.94,.023);
      cyl(o,umber,0,s*(w/2+.011),0,r*.74,.012);
      cyl(o,edge,0,s*(w/2+.018),0,r*.55,.014);
      cyl(o,umber,0,s*(w/2+.026),0,r*.34,.01);
    }
    return o;
  }
  if(key==='icon_hammer'){
    const o=group(root,0,0,0,-.655);
    cyl(o,umber,0,-.23,0,.121,1.49,.145);
    cyl(o,0x96432c,0,-.36,0,.153,1.08,.14);
    for(let i=0;i<7;i++){
      const y=-.86+i*.154;
      cyl(o,0x592838,0,y,0,.158,.036,.158).rotation.z=.34;
      cyl(o,0xcf7042,0,y+.024,0,.155,.018).rotation.z=.34;
    }
    for(const y of [-.946,.22]){
      cyl(o,bronze,0,y,0,.187,.17,.185);
      cyl(o,gold,0,y,0,.201,.11,.20);
      for(const s of [-1,1])cyl(o,light,0,y+.061*s,0,.208,.032);
    }
    ell(o,bronze,0,-1.02,0,.181,.116,.18);
    ell(o,light,0,-1.05,0,.148,.066,.148);
    cyl(o,iron,0,.37,0,.166,.22,.21);
    const h=group(o,0,.675,0);
    h.rotation.x=.24;h.rotation.y=-.32;
    relief(h,bronze,[[-.74,-.265],[-.42,-.22],[.42,-.22],[.74,-.265],[.74,.265],[.34,.235],[-.34,.235],[-.74,.265]],.181,.402,.045);
    relief(h,gold,[[-.59,-.193],[.59,-.193],[.59,.188],[-.59,.188]],.206,.444,.034);
    relief(h,navy,[[-.52,-.121],[.52,-.121],[.52,.118],[-.52,.118]],.25,.04,.011);
    for(const s of [-1,1]){
      const cheek=group(h,0,0,0);cheek.scale.x=s;
      relief(cheek,light,[[.542,-.265],[.682,-.31],[.682,.31],[.542,.265]],.26,.53,.022);
      relief(cheek,steel,[[.705,-.284],[.85,-.28],[.85,.28],[.705,.284]],.244,.5,.019);
      box(cheek,silver,.84,0,0,.059,.537,.47);
      box(cheek,iron,.752,0,.265,.022,.544,.015);
      for (const j of [-1,0,1]) ell(cheek,gold,.619,.18*j,.281,.027);
      for(let i=0;i<2;i++)relief(cheek,gold,[[.24+i*.12,.09],[.32+i*.12,0],[.24+i*.12,-.09],[.285+i*.12,-.09],[.37+i*.12,0],[.285+i*.12,.09]],.267,.018,.005);
    }
    relief(h,bronze,[[-.295,0],[0,.304],[.295,0],[0,-.304]],.29,.087,.019);
    relief(h,light,[[-.255,0],[0,.256],[.255,0],[0,-.256]],.326,.024,.012);
    stone(h,0,0,.36,.15);
  }
  if(key==='icon_mail'){
    const o=group(root,0,0,0,.192);
    relief(o,edge,[[-1,-.60],[-1,.6],[1,.6],[1,-.60]],0,.095,.044);
    relief(o,parchment,[[-.99,-.59],[-.99,.59],[.99,.59],[.99,-.59]],.042,.046,.026);
    for(const s of [-1,1]){
      link(o,bronze,[s*.985,-.585,.076],[0,.12,.076],.014);
      link(o,light,[s*.94,-.59,.074],[0,.07,.074],.012);
    }
    relief(o,vellum,[[-.968,-.579],[0,.06],[.968,-.579]],.088,.032,.011);
    relief(o,bronze,[[-.992,.584],[0,-.241],[.992,.584]],.115,.037,.023);
    relief(o,vellum,[[-.992,.598],[0,-.175],[.992,.598]],.142,.044,.024);
    for(const s of [-1,1]){
      link(o,gold,[s*.821,.56,.165],[s*.158,.042,.165],.012);
      star(o,s*.795,.417,.17,.062,.76);
    }
    wax(o,0,-.106,.215,.269);
  }
  if(key==='icon_task'){
    const o=group(root,0,0,0,.14);
    relief(o,edge,[[-.65,-.784],[-.58,-.32],[-.603,.29],[-.62,.76],[.62,.76],[.58,.27],[.58,-.33],[.64,-.784]],0,.058,.022);
    relief(o,parchment,[[-.612,-.754],[-.555,-.279],[-.588,.695],[.581,.695],[.539,-.283],[.604,-.754]],.042,.041,.016);
    for(const s of [-1,1]){
      link(o,edge,[s*.49,-.59,.069],[s*.505,.612,.069],.013);
      link(o,gold,[s*.454,-.58,.068],[s*.469,.614,.068],.007);
    }
    scroll(o,0,.708,.128,1.454,.194,vellum);
    scroll(o,0,-.69,.105,1.466,.191);
    for(const i of [0,1,2,3]){
      const w=[.311,.36,.252,.323][i];
      link(o,0xbf824a,[-w,.365-.106*i,.064],[w,.365-.106*i,.064],i===0?.025:.014);
    }
    for(const s of [-1,1]){
      const g=group(o);g.scale.x=s;
      relief(g,wine,[[0,-.26],[.188,-.255],[.45,-1.063],[.269,-.983],[.179,-1.12]],.364,.05,.009);
      relief(g,lacquer,[[.032,-.26],[.159,-.251],[.409,-1.013],[.255,-.938],[.185,-1.066]],.39,.025,.008);
      link(g,gold,[.119,-.37,.406],[.283,-.927,.406],.011);
    }
    link(o,bronze,[-.594,-.255,.093],[.594,-.255,.093],.036);
    link(o,light,[-.593,-.244,.115],[.595,-.244,.115],.017);
    wax(o,0,-.268,.461,.31);
  }
  if(key==='icon_world'){
    const o=group(root,0,0,0,.255);
    relief(o,edge,[[-.91,-.678],[-.907,.689],[.88,.689],[.90,-.678]],-.065,.065,.016);
    relief(o,parchment,[[-.889,-.648],[-.884,.665],[.864,.665],[.876,-.648]],-.026,.056,.014);
    scroll(o,0,.702,.042,1.868,.096);
    scroll(o,0,-.693,.033,1.873,.106);
    for(const s of [-1,1]){
      const land=group(o);land.scale.x=s;
      relief(land,0x5fa398,[[.844,.264],[.814,.412],[.707,.461],[.614,.572],[.469,.548],[.491,.406],[.714,.318],[.724,.194]],-.001,.015,.006);
      relief(land,0x76b8a2,[[.84,-.51],[.792,-.302],[.64,-.269],[.611,-.36],[.471,-.397],[.388,-.585],[.631,-.493]],-.001,.018,.009);
      link(land,bronze,[.845,-.604,.006],[.843,.612,.006],.011);
      for(let i=0;i<3;i++)ell(land,umber,.647+i*.066,-.166+i*.057,.007,.017);
    }
    const face=group(o,0,0,.11,-.397);
    disk(face,bronze,0,0,0,.788,.14,56);
    disk(face,blue,0,0,.074,.714,.07,56);
    rim(face,light,0,0,.09,.729,.054,56);
    rim(face,gold,0,0,.113,.573,.018,56);
    for(let i=0;i<32;i++){
      const p=group(face,0,0,.115,i*pi/16);
      box(p,i%4?gold:light,0,.642,0,i%4?.018:.048,i%4?.071:.117,.034);
    }
    for(let i=0;i<8;i++){
      const p=group(face,0,0,.166,i*pi/4);
      const diagonal=i%2, r=diagonal?.691:i%4?.914:1.04;
      const center=[0,0,.142], peak=[0,r,.028],a=diagonal?.098:.153;
      facet(p,diagonal?mint:glint,[-a,.218,0],peak,center);
      facet(p,diagonal?teal:gold,[a,.218,0],peak,center);
      link(p,diagonal?azure:bronze,[-a,.218,0],peak,.011,.003);
      link(p,diagonal?azure:bronze,[a,.218,0],peak,.011,.003);
    }
    stone(face,0,0,.329,.135);
  }
  if(key==='icon_resources'){
    const oak=group(root,-.243,-.107,-.09,.206);
    oak.rotation.y=.70;
    for(const [x,y,z] of [[-.21,-.218,-.223],[-.21,-.218,.227],[-.21,.166,.003]]){
      const o=group(oak,x,y,z,-pi/2);
      cyl(o,0x844124,0,0,0,.224,1.296,.217,14);
      for(let j=0;j<12;j++){
        const a=j*pi/6;
        curve(o,[0x68351f,0xa85429,0xbc672e,0x68351f][j%4],
          [[.219*sin(a),-.642,.219*cos(a)],[.219*sin(a+.085),.02,.216*cos(a+.085)],[.212*sin(a),.637,.212*cos(a)]],j%3?.014:.023,6,6);
      }
      cyl(o,0xe09249,0,-.655,0,.192,.032,.196,14);
      for(let i=0;i<4;i++)cyl(o,[0xb36934,0xf5bd6d,0xc57836,0xed9e4d][i],0,-.673-i*.006,0,.149-i*.034,.012,.159-i*.034,19);
      link(o,umber,[.028,-.697,.036],[.129,-.689,.147],.009,.003);
    }
    for(const x of [-.47,.226]){
      const o=group(oak,x,-.085,0);o.rotation.y=pi/2;
      for(let i=-1;i<=1;i++)rim(o,i===0?glint:gold,0,0,i*.049,.447,.037,28);
    }
    function wheat(x,y,a,s){
      const stem=group(root,x,y,-.235,a);
      stem.scale.setScalar(s);
      curve(stem,gold,[[0,0,0],[.045,.58,0],[-.023,1.12,0],[-.076,1.463,0]],.026);
      for(let j=0;j<5;j++){
      const y=.704+j*.143, x=.039-.019*j, size=1-j*.071;
        for(const side of [-1,1]){
          const g=group(stem,x,y,.018+j*.006,-side*.635);
          const kernel=ell(g,side<0?light:gold,0,.116*size,0,.068*size,.149*size,.069*size);
          kernel.rotation.z=side*.09;
          link(g,light,[0,.169*size,0],[side*.025,.336*size,0],.017*size,.003);
          link(g,glint,[-.024,.107*size,.061*size],[-.023,.196*size,.048*size],.012,.003);
        }
      }
      ell(stem,light,-.06,1.435,.032,.058,.151,.066).rotation.z=.085;
    }
    wheat(.69,-.38,1.15,1.12);
    wheat(.627,-.383,.654,1.055);
    wheat(.572,-.38,.197,.942);
    wheat(.533,-.421,-.32,.805);
    const quarry=group(root,.491,-.468,.576,-.093);
    quarry.rotation.x=.286;quarry.rotation.y=-.478;
    relief(quarry,iron,[[-.459,-.234],[-.474,.167],[-.343,.297],[.277,.305],[.459,.195],[.459,-.186],[.314,-.297],[-.296,-.303]],.232,.52,.056);
    relief(quarry,steel,[[-.442,-.164],[-.422,.144],[-.322,.247],[.284,.259],[.414,.192],[.41,-.162],[.273,-.266],[-.281,-.248]],.277,.49,.038);
    facet(quarry,silver,[-.424,.153,.319],[-.32,.234,.319],[.206,.251,.319]);
    facet(quarry,0xadbfcc,[-.424,.153,.319],[-.094,.177,.319],[-.309,.045,.331]);
    facet(quarry,0x829cae,[-.419,.148,.319],[-.31,.044,.331],[-.425,-.15,.319]);
    facet(quarry,0x7488a8,[.198,.25,.319],[.351,.211,.319],[.27,.14,.319]);
    facet(quarry,0xc0ccd0,[.359,.206,.318],[.395,.031,.326],[.265,.142,.318]);
    for(let i=0;i<5;i++){
      const x=-.261+.081*i,y=-.16+.1*sin(i*5);
      facet(quarry,i%2?0xa4b9ce:0x8498ac,[x,y,.318],[x+.046,y+.037,.321],[x+.032,y-.019,.318]);
    }
    facet(quarry,0x617891,[.411,-.135,.319],[.23,-.243,.319],[.152,-.057,.325]);
    facet(quarry,0x75889e,[.125,-.252,.319],[-.256,-.244,.319],[.154,-.118,.325]);
    const chip=mesh(root,new T.IcosahedronGeometry(1,0),0xb9cbd2,.763,-.793,.948,.199,.135,.117);
    chip.rotation.z=.38;
  }
  if(key==='icon_city'){
    const o=group(root,0,-.015,0);
    const shell=0xffdb94,shade=0xd59853;
    function arch(p,x,y,z,r,h,c){
      const pts=[[-r,0],[-r,h],[-.76*r,h+r*.59],[0,h+r*1.17],[.76*r,h+r*.59],[r,h],[r,0]];
      const g=group(p,x,y,z);relief(g,c,pts,.035,.086,.011);
    }
    function keep(x,y,z,r,height,roof,flag){
      const p=group(o,x,y,z);
      cyl(p,shade,0,-height*.5,0,r*1.015,height,r*.918,12);
      cyl(p,shell,0,-height*.52,0,r,.76*height,r*.922,12);
      cyl(p,gold,0,-.131,0,r*.98,.077,r*1.143,12);
      cyl(p,parchment,0,-.067,0,r*1.14,.093,r*1.138,12);
      cyl(p,bronze,0,-.011,0,r*1.177,.036,r*1.185,12);
      for(let i=0;i<3;i++){
        const p2=group(p);p2.rotation.y=(i-1)*.92;
        arch(p2,0,-.184-r*.702,r*.881,r*.135,r*.413,navy);
        box(p2,light,0,-.177-r*.719,r*.977,r*.415,.022,.042);
        box(p2,gold,0,-.176-r*.563,r*.982,r*.076,r*.275,.012);
      }
      for(let i=0;i<3;i++){
        const lo=i/3, hi=(i+1)/3;
        cyl(p,[blue,azure,0x168d98][i],0,(lo+hi)*roof*.5+.016,0,r*(1-lo)*1.31,roof/3+.017,r*(1-hi)*1.18,12);
        cyl(p,i===0?light:teal,0,lo*roof+.028,0,r*(1-lo)*1.30,.022,r*(1-lo)*1.30,12);
        for(const j of [-1,0,1]){
          const a=j*pi/3, a1=r*(1-lo)*1.316,a2=r*(1-hi)*1.194;
          link(p,i<2?azure:teal,[sin(a)*a1,lo*roof+.028,cos(a)*a1],[sin(a)*a2,hi*roof+.017,cos(a)*a2],r*.026,r*.016,6);
        }
      }
      ell(p,light,0,roof+.017,0,.034);
      link(p,gold,[0,roof,0],[0,roof+(flag?.298:.138),0],.018,.006);
      if(flag){
        relief(p,lacquer,[[0,roof+.094],[.19,roof+.041],[.368,roof+.078],[.259,roof+.159],[.357,roof+.222],[.192,roof+.198],[0,roof+.254]],.023,.026,.008);
        ell(p,light,0,roof+.29,0,.03);
      }
    }
    keep(0,.334,-.233,.326,1.152,.506,true);
    for(const s of [-1,1]){
      keep(s*.494,.113,-.124,.225,1.021,.39,false);
      keep(s*.8,-.275,.13,.175,.651,.318,false);
    }
    relief(o,shade,[[-.823,-.956],[-.813,-.389],[.813,-.389],[.823,-.956]],.116,.271,.018);
    box(o,shell,0,-.654,.146,1.593,.456,.144);
    box(o,light,0,-.445,.222,1.524,.044,.067);
    for(const s of [-1,1]){
      for(let i=0;i<3;i++)box(o,parchment,s*(.337+i*.132),-.357,.154,.082,.141,.15);
      keep(s*.385,-.217,.313,.163,.691,.257,false);
    }
    relief(o,shell,[[-.322,-.939],[-.306,-.162],[.306,-.162],[.322,-.939]],.352,.252,.024);
    box(o,gold,0,-.153,.372,.651,.109,.109);
    for(let i=-2;i<=2;i++)box(o,parchment,i*.14,-.059,.341,.096,.156,.135);
    arch(o,0,-.946,.362,.246,.31,bronze);
    arch(o,0,-.946,.416,.19,.276,navy);
    arch(o,0,-.943,.462,.132,.229,night);
    for(let i=-1;i<=1;i++)link(o,bronze,[i*.069,-.601,.523],[i*.069,-.759,.523],.009,.006,6);
    box(o,bronze,0,-.675,.533,.235,.013,.019);
    for(let s of [-1,1]){
      box(o,bronze,s*.266,-.626,.401,.048,.119,.052);
      ell(o,glint,s*.266,-.612,.431,.027,.049,.023);
    }
    relief(o,bronze,[[-.212,-.109],[.212,-.109],[.19,-.346],[0,-.503],[-.19,-.346]],.55,.064,.013);
    relief(o,lacquer,[[-.186,-.117],[.186,-.117],[.157,-.33],[0,-.461],[-.157,-.33]],.574,.035,.013);
    star(o,0,-.262,.595,.141,1.11,glint,light);
    box(o,bronze,0,-.927,.027,1.94,.092,.404);
    for(let i=0;i<3;i++)box(o,[gold,shade,parchment][i],0,-1.017+i*.049,.569,.734-i*.128,.041,.306-i*.063);
  }
  if(key==='icon_army'){
    const o=group(root,-.138,-.018,0,-.045);
    // A fan of distinct sweeping vanes behind the metal cap.
    for(let i=0;i<6;i++){
      const offset=i*.081;
      const path=[[.011,.646,-.046],[.271,.94-offset*.32,-.078],[.674,1.005-offset,-.105],
        [1.05-offset*.6,.61-offset*.41,-.135],[.936-offset*.63,.148-offset*.222,-.16],
        [1.065-offset*.67,-.089-offset*.551,-.175],[1.194-offset*.58,.039-offset*.616,-.176]];
      curve(o,[wine,lacquer,red,0xf95843,lacquer,wine][i],path,.108-i*.006,28,9);
      curve(o,i===2?pink:red,path.slice(0,6).map(([x,y,z])=>[x-.01,y+.012,z+.085]),.017,23,6);
      link(o,lacquer,path[5],path[6],.067,.006);
      if(i<4) {
        const x=.497-i*.026,y=1.006-i*.064;
        curve(o,i===1?red:lacquer,[[.114,.832,-.03],[x,y,-.021],[x+.39,y-.138,-.036],[x+.516,y-.257,-.062]],.022,16,6);
      }
    }
    const collar=group(o,0,-.635,-.024);
    collar.rotation.x=.187;
    cyl(collar,navy,.06,-.113,0,.796,.335,.483,24).scale.z=.81;
    cyl(collar,bronze,.06,-.284,0,.812,.082,.771,24).scale.z=.81;
    cyl(collar,light,.06,-.304,0,.811,.037,.805,24).scale.z=.81;
    cyl(collar,azure,.06,-.089,0,.676,.074,.596,24).scale.z=.81;
    relief(o,gold,[[-.546,-.69],[.068,-.474],[.525,-.668],[.054,-.946]],.55,.064,.023);
    relief(o,blue,[[-.454,-.704],[.045,-.514],[.459,-.673],[.051,-.898]],.602,.082,.011);
    star(o,.029,-.718,.625,.135,1.027,glint,gold);
    ell(o,iron,0,.026,0,.688,.793,.518);
    ell(o,steel,0,.122,.096,.666,.688,.44);
    cyl(o,bronze,0,.787,.011,.147,.152,.113);
    cyl(o,light,0,.852,.011,.13,.048,.126);
    curve(o,navy,[[-.281,.801,.076],[-.387,.627,.331],[-.487,.406,.405],[-.546,.159,.383]],.074);
    curve(o,light,[[-.282,.793,.125],[-.397,.608,.373],[-.493,.402,.446],[-.537,.193,.461]],.039);
    curve(o,bronze,[[-.601,.391,.282],[-.277,.511,.465],[.191,.481,.471],[.535,.294,.31],[.67,.022,.163]],.045);
    curve(o,gold,[[-.588,.414,.287],[-.267,.531,.476],[.181,.503,.479],[.53,.322,.316],[.679,.045,.166]],.027);
    for(const [x,y,z] of [[-.286,.544,.502],[-.066,.558,.541],[.178,.516,.524],[.394,.434,.456],[.545,.31,.351]])
      ell(o,light,x,y,z,.031);
    // Keep an unbroken dark eye opening, so the helmet reads at HUD scale.
    relief(o,night,[[-.835,.117],[-.586,.24],[.085,.185],[.478,.073],[.31,-.224],[-.687,-.279]],.587,.229,.038);
    relief(o,iron,[[-.878,.161],[-.624,.353],[-.293,.369],[.323,.243],[.491,.117],[.13,.124],[-.538,.203]],.616,.183,.022);
    relief(o,silver,[[-.878,.161],[-.56,.312],[-.287,.336],[.327,.216],[.454,.144],[.05,.184],[-.524,.219]],.644,.068,.015);
    curve(o,gold,[[-.858,.153,.656],[-.493,.204,.663],[-.03,.168,.66],[.409,.119,.639]],.032);
    relief(o,iron,[[-.836,-.03],[-.496,.011],[.118,-.008],[.454,.134],[.386,-.363],[-.049,-.558],[-.454,-.731],[-.714,-.43]],.612,.201,.023);
    relief(o,steel,[[-.509,.002],[.066,-.018],[.386,.088],[.317,-.31],[-.012,-.501],[-.438,-.677]],.65,.115,.011);
    relief(o,silver,[[-.811,-.021],[-.522,.009],[-.455,-.664],[-.681,-.414]],.661,.131,.013);
    curve(o,gold,[[-.816,-.019,.686],[-.52,.009,.683],[.084,-.014,.683],[.419,.121,.682]],.036);
    curve(o,light,[[-.514,.007,.688],[-.5,-.233,.701],[-.44,-.667,.679]],.024);
    curve(o,gold,[[-.702,-.443,.649],[-.437,-.694,.68],[-.002,-.559,.671],[.35,-.352,.644]],.033);
    for(let i=0;i<3;i++)for(let j=0;j<4-i;j++){
      const x=-.349+j*.168+i*.019, y=-.125-i*.153;
      disk(o,silver,x,y-.009,.668,.05,.014,14);
      disk(o,navy,x,y,.681,.042,.016,14);
    }
    for(let i=0;i<3;i++)ell(o,iron,-.684+i*.023,-.113-.119*i,.678,.034,.045,.009);
    disk(o,bronze,.404,.102,.674,.184,.073,20);
    disk(o,gold,.404,.102,.724,.139,.036,20);
    stone(o,.404,.102,.743,.093);
  }
  if(key==='icon_heroes'){
    // A struck profile of the silver-haired guardian with his blue mantle.
    const o=group(root,0,.033,0,.047);
    const skin=0xeaa56c, peach=0xffcc88, shadow=0xb6623a, brow=0x663826;
    relief(o,shadow,[[-.398,-.38],[-.267,.27],[.22,.05],[.282,-.302],[.624,-.542],[-.431,-.632]],-.028,.185,.022);
    relief(o,skin,[[-.337,-.31],[-.128,.104],[.205,.039],[.21,-.217],[.435,-.442],[.006,-.507]],.009,.12,.02);
    ell(o,iron,-.043,.472,-.111,.604,.537,.332);
    relief(o,skin,[[-.47,.592],[-.124,.861],[.488,.769],[.578,.561],[.557,.473],[.708,.314],[.594,.275],[.603,.202],[.59,.135],[.593,.008],[.481,-.077],[.149,-.048],[-.129,.149],[-.326,.188]],.167,.279,.032);
    relief(o,peach,[[.339,.749],[.483,.735],[.551,.58],[.389,.566],[.262,.543]],.204,.037,.02);
    facet(o,0xf8b979,[.16,.361,.241],[.515,.373,.24],[.343,.273,.241]);
    facet(o,0xe29d6b,[.16,.361,.241],[.343,.273,.241],[.235,.189,.241]);
    facet(o,shadow,[.493,.488,.241],[.677,.311,.248],[.51,.313,.248]);
    relief(o,peach,[[.539,.49],[.703,.321],[.645,.311]],.253,.037,.01);
    relief(o,brow,[[.314,.458],[.524,.49],[.491,.402],[.428,.395]],.24,.051,.009);
    relief(o,vellum,[[.364,.452],[.501,.468],[.46,.425],[.421,.419]],.259,.024,.004);
    ell(o,navy,.465,.454,.266,.027,.027,.012);
    relief(o,umber,[[.217,.481],[.334,.555],[.556,.535],[.542,.488],[.341,.502]],.289,.064,.009);
    relief(o,iron,[[-.158,.469],[-.019,.434],[.015,.204],[.303,.139],[.493,.203],[.595,.178],[.604,.026],[.55,-.086],[.377,-.141],[.047,-.082],[-.157,.101]],.234,.169,.029);
    relief(o,steel,[[-.132,.347],[-.043,.319],[.012,.145],[.315,.096],[.568,.146],[.579,.015],[.521,-.057],[.345,-.099],[.019,-.034],[-.096,.105]],.269,.052,.022);
    for(let j=0;j<4;j++)link(o,silver,[.069+j*.119,.106,.302],[.131+j*.124,-.031,.289],.033,.007);
    relief(o,umber,[[.348,.163],[.621,.173],[.583,.133],[.432,.123]],.309,.047,.005);
    relief(o,silver,[[.286,.104],[.444,.244],[.552,.266],[.632,.196],[.457,.197]],.331,.066,.013);
    ell(o,shadow,-.237,.343,.263,.102,.147,.083).rotation.z=.34;
    curve(o,peach,[[-.17,.381,.349],[-.249,.457,.328],[-.311,.41,.327],[-.229,.234,.311]],.041);
    for(let i=0;i<5;i++){
      const a=i*.102;
      curve(o,[iron,steel,0x8498ae,steel,silver][i],[[.396,.832,.197],[.153,1.006-a*.565,.219],[-.279,.953-a*.783,.209],[-.529,.699-a*.96,.165],[-.536,.392-a*.64,.128]],.104-i*.006,18,8);
    }
    curve(o,silver,[[.513,.748,.159],[.387,.978,.165],[.071,1.049,.14],[-.264,.981,.157],[-.456,.818,.194]],.082);
    curve(o,steel,[[.511,.744,.216],[.371,.865,.287],[.018,.837,.286],[-.157,.655,.256],[-.146,.391,.222]],.079);
    curve(o,silver,[[.458,.78,.264],[.301,.893,.341],[.011,.848,.348],[-.161,.698,.312]],.034);
    // Folded cloak and three overlapping plates of the pauldron.
    relief(o,navy,[[-.903,-.735],[-.677,-.184],[-.483,-.083],[.213,-.258],[.761,-.405],[.943,-.819],[.609,-1.025],[-.464,-1.021]],.097,.293,.051);
    relief(o,blue,[[-.588,-.263],[-.492,-.093],[.219,-.303],[.771,-.466],[.94,-.805],[.608,-.994],[.024,-.969]],.211,.181,.019);
    curve(o,azure,[[-.491,-.138,.283],[-.232,-.237,.333],[.364,-.389,.309],[.731,-.512,.282]],.099);
    curve(o,navy,[[-.436,-.134,.383],[-.084,-.318,.442],[.504,-.507,.359],[.832,-.709,.231]],.065);
    curve(o,light,[[-.506,-.182,.435],[-.057,-.411,.474],[.57,-.576,.393],[.873,-.833,.289]],.03);
    curve(o,azure,[[.332,-.618,.326],[.446,-.773,.336],[.716,-.956,.273]],.046);
    for(let i=0;i<3;i++){
      const p=group(o,-.425,-.795+i*.141,.266+i*.081,.07);
      p.scale.x=1-i*.061;
      relief(p,bronze,[[-.525,-.102],[-.408,.172],[-.104,.272],[.19,.204],[.401,-.143],[.083,-.221],[-.298,-.163]],.055,.126,.026);
      relief(p,i===2?gold:iron,[[-.493,-.067],[-.379,.123],[-.101,.238],[.167,.167],[.363,-.109],[.093,-.159],[-.281,-.111]],.11,.124,.023);
      curve(p,light,[[-.49,-.103,.122],[-.157,-.146,.138],[.104,-.185,.132],[.361,-.137,.116]],.027);
    }
    star(o,-.49,-.465,.597,.152,.96,glint,bronze);
    for(let j=0;j<4;j++)ell(o,light,-.758+j*.167,-.548-j*.015,.584,.022,.023,.02);
    stone(o,.224,-.554,.523,.187);
  }
  root.updateMatrixWorld(true);
  return root;
}
