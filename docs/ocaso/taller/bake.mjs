import * as T from 'three'
import {readFileSync as read,existsSync,mkdirSync,writeFileSync} from 'node:fs'
import {execFileSync as run} from 'node:child_process'
import {resolve,dirname,basename} from 'node:path'
import {fileURLToPath} from 'node:url'
process.chdir(dirname(fileURLToPath(import.meta.url)))
const base=resolve(process.env.PROJECT||'../../..','Unity/Assets/Eldoria')
const integ='ArtTests/ValoriaReferenceClean/Integration/',city=integ+'ValoriaCityPaint/',district=integ+'Resources/ValoriaCityDistricts/',world='World4XCanon/Resources/World4X/Illustrated/',hud='Resources/ValoriaModular25D/UI/CoronaBrecha/'
const out=resolve(process.env.OUT||'./proofs');mkdirSync(out,{recursive:true})
const list={}
function queue(path,key,variant,fn,angle,pad,bottom,yaw=0,fit=0){
 const target=resolve(base,path+'.png'),b=read(target),w=b.readUInt32BE(16),h=b.readUInt32BE(20)
 list[basename(path)]={path:path+'.png',key,variant,fn,angle,pad,bottom,yaw,fit,w,h}
}
for(let n=1;n<=5;n++){
 queue(city+(n==1?'bastion_i_hd':'bastion_'+n),'keep',n,'citadel',24,.018,[0,.048,.06956,.06991,.07027,.06371][n]-.025,0,1)
 for(let [key,angle,yaw] of [['sawmill_i_hd',26,28],['barracks',25,-23],['granary',25,27],['stoneworks',24,-27]])queue(n==3?city+key:district+'Guild-'+key+'-'+n,key,n,'citadel',angle,.025,.033,yaw,.9)
}
queue(city+'sawmill_under_construction','sawmill_i_hd',0,'citadel',26,.03,.038,28,.8)
for(let key of ['Fir','Ridge','Crag','Camp','Ruin','Timber','Quarry','pine_0','pine_1','pine_2','bush_0','bush_1','bush_2'])
 queue((key.includes('_')?city:['Timber','Quarry'].includes(key)?'World4XCanon/NearResourcePaint/':world)+key,key,1,'valley',27,.023,.028,0,.85)
for(let icon of ['army','city','hammer','heroes','world','mail','resources','task'])queue(hud+'icon_'+icon,'icon_'+icon,1,'regalia',0,.055,-.055)
function stream(g){
 g.updateMatrixWorld(true)
 const chunks=[]
 g.traverse(o=>{
 if(!o.isMesh||!o.visible)return
 let geo=o.geometry,att=geo.attributes, M=o.matrixWorld, N=new T.Matrix3().getNormalMatrix(M), id=geo.index
 if(!att.normal)geo.computeVertexNormals()
 let vals=[],mat=o.material
 if(Array.isArray(mat))throw Error('multiple materials')
 const c=mat.color
 for(let i=0;i<att.position.count;i++){
 let v=new T.Vector3().fromBufferAttribute(att.position,i).applyMatrix4(M),n=new T.Vector3().fromBufferAttribute(att.normal,i).applyMatrix3(N).normalize()
 vals.push([v.x,v.y,v.z,n.x,n.y,n.z])
 }
 const count=id?id.count:att.position.count
 let arr=new Float32Array(count/3*22)
 for(let j=0;j<count;j+=3){
 let i=j/3*22
 for(let k=0;k<3;k++)arr.set(vals[id?id.array[j+k]:j+k],i+6*k)
 arr.set([c.r,c.g,c.b,mat.emissive?.getHex()?2:mat.metalness>.5?1:0],i+18)
 }
 if(!arr.every(Number.isFinite))throw Error('invalid mesh')
 chunks.push(Buffer.from(arr.buffer))
 })
 return Buffer.concat(chunks)
}
if(process.argv[2]=='list') {console.log(JSON.stringify(list,null,2));process.exit()}
const preview=Number(process.env.PROOF||0)
for (let [name,o] of Object.entries(list)){
 if(process.argv[2]&&!new RegExp(process.argv[2]).test(name))continue
 const model=(await import('./'+o.fn+'.mjs'))[o.fn](T,o.key,o.variant)
 const w=preview||o.w,h=preview?Math.round(o.h*preview/o.w):o.h
 const ss=preview?1.5:w>1100?1.45:w<320?3:2
 const W=Math.round(w*ss),H=Math.round(h*ss)
 const mesh=stream(model)
 const rgba=run('./forge',[W,H,preview?24:56,o.angle,o.pad,o.bottom,o.yaw,o.fit].map(String),{input:mesh,maxBuffer:64000000})
 if(rgba.length!==4*W*H)throw Error('format')
 const target=out+'/'+name+'.png'
 run('convert',['-size',W+'x'+H,'-depth','8','rgba:-','-filter','Lanczos','-resize',w+'x'+h+'!','-strip','-define','png:exclude-chunk=date,time','png32:'+target],{input:rgba})
 console.log(name,w,h,mesh.length/88)
}
