// Run-local transfer. Keep the private key only on the receiving machine.
const fs=require("node:fs"), path=require("node:path"), crypto=require("node:crypto");
const {pipeline}=require("node:stream/promises");
const names=["player.apk","manifest.json","android-build.json"];
const opts=key=>({key,oaepHash:"sha256",padding:crypto.constants.RSA_PKCS1_OAEP_PADDING});
async function seal(input,output,cert){
  const key=crypto.randomBytes(32), iv=crypto.randomBytes(12);
  const wrapped=crypto.publicEncrypt(opts(cert),key);
  if(wrapped.length!==384)throw Error("Expected RSA 3072");
  const cipher=crypto.createCipheriv("aes-256-gcm",key,iv);
  fs.writeFileSync(output,Buffer.concat([wrapped,iv]),{flag:"wx"});
  await pipeline(fs.createReadStream(input),cipher,fs.createWriteStream(output,{flags:"a"}));
  fs.appendFileSync(output,cipher.getAuthTag());
}
async function open(input,output,pem){
  const length=fs.statSync(input).size;
  if(length<=412)throw Error("Bad envelope");
  const fd=fs.openSync(input,"r"), head=Buffer.alloc(396), tag=Buffer.alloc(16);
  try{fs.readSync(fd,head,0,396,0);fs.readSync(fd,tag,0,16,length-16)}finally{fs.closeSync(fd)}
  const key=crypto.privateDecrypt(opts(pem),head.subarray(0,384));
  const cipher=crypto.createDecipheriv("aes-256-gcm",key,head.subarray(384));
  cipher.setAuthTag(tag);
  await pipeline(fs.createReadStream(input,{start:396,end:length-17}),cipher,fs.createWriteStream(output+".part",{flags:"wx",mode:0o600}));
  fs.renameSync(output+".part",output);
}
async function main(){
  const [mode,src,dst,keyfile]=process.argv.slice(2);
  const pem=fs.readFileSync(keyfile);
  for(const name of names){
    if(mode==="seal")await seal(path.join(src,name),path.join(dst,name+".enc"),pem);
    else if(mode==="open")await open(path.join(src,name+".enc"),path.join(dst,name),pem);
    else throw Error("Unknown transfer mode");
  }
}
module.exports={open,seal};
if(require.main===module)main().catch(e=>{console.error(e.message);process.exitCode=1});
