// Bake fluted blue enamel and faceted brass hardware directly at import size.
// SVG coordinates are in pixels of the existing nine-slice sprites, never in the display layout.
const path=require('node:path'),fs=require('node:fs'),sharp=require('sharp')
const target=path.resolve(__dirname,process.env.PROJECT||'../../..','Unity/Assets/Eldoria/Resources/ValoriaModular25D/UI/CoronaBrecha')
const hues={
 action_arcane:['#47c3b2','#097c75','#055455','#003d49'],
 world_rune:['#456282','#223e59','#182942','#102237'],
 wallet_inset:['#071322','#0f2436','#14324a','#20425c'],
 top_velvet_ribbon:['#26475b','#182c40','#102237','#0a1e35'],
 activity_panel_wide:['#29485e','#192e43','#14253a','#0d192e'],
 panel_obsidian:['#264156','#1c3243','#182839','#101d31'],
 portrait_ring:['#345a70','#1d3c54','#17334a','#08172a'],
 nav_medallion:['#315668','#184454','#113043','#081728']
}
function enamel(name,w,h) {
 const active=name==='action_arcane',round=w===h,plate=h>300,header=name==='top_velvet_ribbon',chip=name==='wallet_inset'
 let stops=colors=>colors.map((c,i)=>'<stop offset="'+(i/(colors.length-1))+'" stop-color="'+c+'"/>').join('')
 let gradient=(id,colors,slant=0)=>'<linearGradient id="'+id+'" x1="0" x2="'+slant+'" y1="0" y2="1">'+stops(colors)+'</linearGradient>'
 let body='<svg xmlns="http://www.w3.org/2000/svg" width="'+w+'" height="'+h+'" viewBox="0 0 '+w+' '+h+'"><defs>'+
 gradient('face',hues[name])+gradient('metal',['#fff5b7','#f2bf6e','#ab6133','#ffd189','#9a522a','#583620','#e6a650'],.23)+
 gradient('edge',['#fff6b8','#d08a42','#a35e32','#ffdc7f'],.8)+gradient('jade',['#c6fbfe','#47c6be','#0d767d','#064056'])+
 '<radialGradient id="glow" cx=".35" cy="0" r=".91"><stop stop-color="#98f6eb" stop-opacity=".085"/><stop offset="1" stop-color="#8ecdd6" stop-opacity="0"/></radialGradient>'+
 '<pattern id="grain" width="32" height="32" patternUnits="userSpaceOnUse"><path d="M0 16L16 0 32 16 16 32Z" fill="none" stroke="#90dede" stroke-opacity=".04"/><path d="M0 0L32 32 M0 32L32 0" fill="none" stroke="#000815" stroke-opacity=".09"/></pattern></defs>'
 function base(d,col){
 let x=w-d,y=h-d,r=plate?21:header?15:chip?9:13
 let form=round?'<circle cx="96" cy="96" r="'+(96-d)+'"':'<path d="M'+(d+r)+' '+d+'H'+(x-r)+'L'+x+' '+(d+r)+'V'+(y-r)+'L'+(x-r)+' '+y+'H'+(d+r)+'L'+d+' '+(y-r)+'V'+(d+r)+'Z"'
 body+=form+' fill="'+(col[0]==='#'?col:'url(#'+col+')')+'"/>'
 }
 let depth=chip?4:round?12:active?9:plate?7:5
 base(1,'#061523');base(2,chip?'#406077':'metal');base(depth-1,'#4c2b21');base(depth,'#061726')
 base(depth+1.6,'face');base(depth+1.6,'grain');base(depth+1.6,'glow')
 if(plate||header||active){
 for(let sx of [1,-1])for(let sy of [1,-1]){
 let scale=plate?1:header?.55:.49
 body+='<g transform="translate('+(sx==1?0:w)+' '+(sy==1?0:h)+') scale('+sx*scale+' '+sy*scale+')">'
 if(plate)body+='<path d="M9 96V27L27 9H96L56 15 34 19 19 34 15 56Z" fill="#326b73"/><path d="M11 92L13 33 33 13 92 11 57 16 36 17 17 36 16 57Z" fill="url(#edge)"/>'
 body+='<path d="M17 86L20 49Q21 39 38 32Q53 19 80 19L50 25 41 35 26 45Z" fill="url(#metal)"/><path d="M23 23L46 24 48 36 37 48 24 46Z" fill="url(#edge)"/><path d="M26 26L43 28 44 36 35 44 28 43Z" fill="#063545"/><path d="M29 29L42 34 35 42Z" fill="url(#jade)"/><path d="M36 50L50 36 49 45Z" fill="#dcac65"/></g>'
 }}
 if(round){
 for(let i=0;i<8;i++){
 body+='<g transform="rotate('+(i*45)+' 96 96)"><path d="M85 7L96 0 107 7 96 16Z" fill="url(#edge)"/><path d="M90 7L96 3 102 7 96 12Z" fill="url(#jade)"/></g>'
 }
 body+='<circle cx="96" cy="96" r="80" fill="none" stroke="#7abbbc" stroke-opacity=".4" stroke-width="1.75"/>'
 }
 return Buffer.from(body+'</svg>')
}
;(async()=>{
 for(const key of Object.keys(hues)){
 let p=path.join(target,key+'.png'),b=fs.readFileSync(p),w=b.readUInt32BE(16),h=b.readUInt32BE(20)
 await sharp(enamel(key,w,h),{density:288}).resize(w,h).png({compressionLevel:9}).toFile(p)
 }
})().catch(err=>{console.error(err);process.exitCode=1})
