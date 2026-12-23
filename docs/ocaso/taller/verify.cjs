const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path')
const {execFileSync}=require('node:child_process')
process.chdir(path.join(__dirname,'../../..'))
const assets=require('./assets.json'),root='Unity/Assets/Eldoria/',integration=root+'ArtTests/ValoriaReferenceClean/Integration/'
const hud=root+'Resources/ValoriaModular25D/UI/CoronaBrecha/',world=root+'World4XCanon/'
const git=(...args)=>execFileSync('git',args,{maxBuffer:24e6})
const source='457d11c40451997967d4ded351819a875ce6d359'
const read=p=>fs.readFileSync(p,'utf8')
const library=read(world+'Resources/World4X/RegionOnePaintLibrary.asset')
const nodes=world+'RegionOneReferenceNodes.cs',diff=git('diff',source,'--',nodes).toString().split('\n').filter(l=>/^[+-][^+-]/.test(l))
assert.equal(diff.length,10)
assert.ok(diff.every(l=>/^[+-]   DialUV\(\s*\d+(,\s*\d+){4}\),?$/.test(l)))
const seen=new Set(),allowed=new Set([nodes,world+'Resources/World4X/Illustrated/RegionPaint.shader',integration+'ValoriaCityPaint.shader',integration+'Resources/ValoriaCityDistricts/DistrictGround.shader',root+'ArtTests/ValoriaReferenceClean/ValoriaRiver.shader'])
function check(file,w,h){
 const meta=read(file+'.meta'),id=meta.match(/^guid: (\w+)$/m)[1]
 assert.ok(!seen.has(id));seen.add(id)
 const buf=fs.readFileSync(file),old=git('show',source+':'+file)
 assert.ok(!old.equals(buf),file)
 assert.equal(buf.readUInt32BE(16),old.readUInt32BE(16));assert.equal(buf.readUInt32BE(20),old.readUInt32BE(20))
 if(w){assert.equal(buf.readUInt32BE(16),w);assert.equal(buf.readUInt32BE(20),h)}
 assert.equal(buf[25],6,file+' RGBA')
 assert.ok(meta.includes('alphaIsTransparency: 1'),file)
 allowed.add(file)
 return id
}
for(const [key,a] of Object.entries(assets)){
 const id=check(root+a.path,a.w,a.h)
 if(a.key==='keep'||['Timber','Quarry'].includes(key)){
  assert.equal(library.split('guid: '+id+',').length,3,key+' texture and sprite')
 }
 if(a.fn==='citadel'&&!key.startsWith('Guild-')){
  assert.ok(read(integration+'ValoriaCityPaint/'+key+'.mat').includes('guid: '+id+','),key)
 }
}
for(const key of ['sawmill_i_hd','barracks','granary','stoneworks']){
 for(let n=1;n<=5;n++)assert.equal(assets[n===3?key:'Guild-'+key+'-'+n].variant,n)
}
assert.equal(Object.values(assets).filter(a=>a.key==='keep').length,5)
for(const name of ['action_arcane','activity_panel_wide','world_rune','wallet_inset','top_velvet_ribbon','panel_obsidian','nav_medallion','portrait_ring'])check(hud+name+'.png')
allowed.add(hud+'patio_de_instruccion.jpg')
const delta=git('diff','--name-only',source,'--','Unity').toString().trim().split('\n')
assert.deepEqual(new Set(delta),allowed)
assert.ok(git('diff','--name-only',source,'--','Unity/Assets/Eldoria/Scripts','Unity/ProjectSettings','Unity/Packages','*.meta','*.unity','*.prefab').length===0)
console.log('Verified',seen.size,'PNG imports, 5 keep and 20 independent workshop bindings, city/world GUIDs, and an exact list of',allowed.size,'Unity changes vs Ocaso.')
