// Bind the owner's private review to the WebGL bytes that completed the journey.
const fs=require('node:fs'),path=require('node:path'),crypto=require('node:crypto');
const {seal}=require('./transfer.cjs');
const recipient=`-----BEGIN CERTIFICATE-----
MIIEHTCCAoWgAwIBAgIUNUb3GA6b8qyJPkqapq5mdPEPAM8wDQYJKoZIhvcNAQEL
BQAwHjEcMBoGA1UEAwwTUFIyMDEgZGlzcG9zYWJsZSBRQTAeFw0yNjEyMTUxOTA2
MTdaFw0yNjEyMTgxOTA2MTdaMB4xHDAaBgNVBAMME1BSMjAxIGRpc3Bvc2FibGUg
UUEwggGiMA0GCSqGSIb3DQEBAQUAA4IBjwAwggGKAoIBgQDJh0PnDT7a4072c2C/
anJhr/RTlIWWRoVYDCEv1lEuzO5LELwwIchhXYl5BNfABfROCNVTQlNbEGBNARiq
46LjASuuWCxmkAMm+HCWHHjn3z2AHpan4ZkYrWgIvl+dNEtzYHHeCWH4MOQEnvHV
s+gzwQknHuocSorNDMVmAe9jjXXe9EawdZfRrsuDJkJ9bfptcv8Fghim/q17kTFA
R3pUE3mblpb7DyVKGKydm2Vp45rY3WqGbYSI0Y/A68kmtG1V0IEVayqoK03RGl7g
/CsQq45a51HOFtwkxrBJe5II7OwJScFvxGCZDqDZQgPwP0ECNykgYPvw8r3QGrz8
6zL4qpBkQlaAlIlJEkzYiqKZBnLzptcZeCksHJv8O16SfKcKdDIzcSIhlu1tSN+D
1TAWB3PhcYNMvosbqBF+T6cR3jjxgIK5aYPVtwAhlONc9rQZ60NXU4FfuMw3lj40
Kajl6sHLqUiSSgkNiHhCIFFhrlu4Wzdl/+j6aArJ2udgm5MCAwEAAaNTMFEwHQYD
VR0OBBYEFCpKpoHuUZs419znRum4mdY1RqW6MB8GA1UdIwQYMBaAFCpKpoHuUZs4
19znRum4mdY1RqW6MA8GA1UdEwEB/wQFMAMBAf8wDQYJKoZIhvcNAQELBQADggGB
AMTVrnuEWCHVp35NhrN/1BEI/o2h/joejooAfg2ME0lIdceWQ0spQu4NGxO5pR24
Eq0Xz5Y3N1ygAb+jf8CBV8vh2NYdR0wkJHuniqbbxj+3hQlQiXkMZsBUdamgJN0u
9wBFcnOmOd7GdUsvYWOl8EfTzLSQUEP18jrEbbqq9maN3NwmN/FgtWKPTQ7PhTBn
WOSds+JQzZS6H1LqvCr4J/C5GGIrcJyI7Y1ptcf31Rt6bAKv188+XKYNd1gA3oZQ
NJj9e2ErD6/WTO6paPivsuDMgtfVRo0IpUAVnHrphgx4e/0SHuW454oMTgJgLIIf
OWdEP8Tlafyn+/JkDxg0rmyTX5e6BvnHapwxS0sdL0y+KZfspg7GMlbrei8TWFuq
qTjQERDL7byOcdV8TBs4rw/3bTpo019Tk17DJRtaTYvAUm2UfQ0Uf9sNMEN7X78w
lr9yrVJHfm+zuZa+s8h4clLLiBXerDTCu7qeiSsTifY3ZlJZ94oiCaADM/u0Ycqs
Pw==
-----END CERTIFICATE-----
`;
const sha=b=>crypto.createHash('sha256').update(b).digest('hex');
async function main(){
 const [root,evidence,dest]=process.argv.slice(2);
 const manifest=fs.readFileSync(path.join(root,'manifest.json'));
 const m=JSON.parse(manifest),verified=JSON.parse(fs.readFileSync(path.join(evidence,'ordinary-journey','receipt.json'),'utf8'));
 if(m.source!==process.env.GITHUB_SHA||verified.source!==m.source||verified.packageIdentity!==sha(manifest)||
   verified.status!=='CONTINUOUS_I_V_REOPENED'||m.target!=='WebGL'||m.packageStage!=='PRIVATE_EXACT_TEXTURE_DELIVERY'||
   m.status!=='PRIVATE_PACKAGE_VERIFIED')throw Error('Missing matching private journey');
 const player=fs.realpathSync(path.join(root,'player'));
 fs.mkdirSync(dest);
 for(const [i,file] of m.files.entries()){
   const input=fs.realpathSync(path.join(player,file.name));
   if(!input.startsWith(player+path.sep)||fs.statSync(input).size!==file.bytes||sha(fs.readFileSync(input))!==file.sha256)
      throw Error('Unexpected WebGL member');
   await seal(input,path.join(dest,String(i).padStart(3,'0')+'.enc'),recipient);
 }
 console.log('Verified and sealed',m.files.length,'private WebGL files');
}
main().catch(e=>{console.error(e.message);process.exitCode=1});
