'use strict';
// Transport identity is checked before, independently of, and after player QA.
const fs = require('node:fs');
const path = require('node:path');
const crypto = require('node:crypto');
const {seal} = require('./transfer.cjs');
const sha = bytes => crypto.createHash('sha256').update(bytes).digest('hex');
const read = file => fs.readFileSync(file);
const json = file => JSON.parse(read(file).toString('utf8').replace(/^\uFEFF/, ''));
const must = (ok,reason) => {if (!ok) throw Error(reason)};

function validate(root) {
  const file = name => path.join(root,name);
  const m = json(file('manifest.json'));
  const d = json(file('delivery-integrity.json'));
  const raw = json(file('raw-manifest.json'));
  const receipt = json(file('web-build.json'));
  const identity = sha(read(file('manifest.json')));
  const source = process.env.GITHUB_SHA;
  must(/^[0-9a-f]{40}$/.test(source) && source === process.env.SOURCE && m.source === source &&
    m.status === 'PRIVATE_PACKAGE_VERIFIED' && m.target === 'WebGL' &&
    m.unityExpected === '6000.3.23f1' && m.packageStage === 'PRIVATE_EXACT_TEXTURE_DELIVERY' &&
    m.scene === 'Assets/Eldoria/ArtTests/ValoriaReferenceClean/Integration/Valoria_City_World_UI.unity',
    'Unexpected source, build, scene or platform');
  must(d.source === source && raw.source === source && raw.scene === m.scene &&
    raw.status === m.status && raw.target === m.target && raw.unityExpected === m.unityExpected &&
    receipt.source_sha === source && receipt.scene === m.scene &&
    receipt.status === 'WEB_COMPILED_CURRENT_INTEGRATED_SCENE_NOT_PHYSICAL_IPHONE_TESTED' &&
    receipt.bytes === raw.packageBytes && m.rawPackageBytes === raw.packageBytes &&
    raw.receiptSha256 === m.receiptSha256 && raw.packedSha256 === m.packedSha256 &&
    m.receiptSha256 === d.rawBuildReceiptSha256 && m.packedSha256 === d.rawPackedReportSha256 &&
    m.rawManifestSha256 === m.rawPackageManifestSha256 && m.rawManifestSha256 === d.rawPackageManifestSha256,
    'Native receipt mismatch');
  for(const [name,hash] of Object.entries({
    'raw-manifest.json':m.rawManifestSha256, 'web-build.json':m.receiptSha256,
    'delivery-integrity.json':m.deliveryIntegritySha256, 'packed-assets.json':m.packedSha256,
    'exact-dedup-integrity.json':d.exactAliasEvidenceSha256, 'player/build-manifest.json':d.chunkManifestSha256,
    'player/index.html':d.deliveredIndexSha256, 'player/private-webgl-transport.js':d.transportSha256
  })) must(sha(read(file(name))) === hash, 'Mismatched '+name);
  const player = fs.realpathSync(file('player'));
  must(!fs.lstatSync(file('player')).isSymbolicLink(), 'Player must not be linked');
  const actual = new Set();
  function walk(dir) {
    for (const entry of fs.readdirSync(dir,{withFileTypes:true})) {
      const current = path.join(dir,entry.name);
      if (entry.isDirectory()) walk(current);
      else {
        must(entry.isFile(), 'Unexpected special member');
        actual.add(path.relative(player,current).split(path.sep).join('/'));
      }
    }
  }
  walk(player);
  let bytes = 0;
  const inputs = m.files.map(row => {
    must(actual.delete(row.name) && Number.isSafeInteger(row.bytes) && row.bytes > 0, 'Unknown or duplicate member');
    const input=fs.realpathSync(path.join(player,row.name));
    must(input.startsWith(player+path.sep) && fs.statSync(input).size === row.bytes &&
      sha(read(input)) === row.sha256, 'Unexpected private member '+row.name);
    bytes += row.bytes;
    return input;
  });
  must(!actual.size && bytes === m.packageBytes && bytes > 0, 'Delivery byte count mismatch');
  return {identity, source, m, inputs};
}

async function main() {
  const [mode, root, evidence, dest] = process.argv.slice(2);
  const {identity, source, m, inputs} = validate(root);
  const proof = path.join(evidence,'ocaso-delivery.json');
  if (mode === 'seal') {
    const recipient = read(path.join(__dirname,'recipient.crt'));
    const cert = new crypto.X509Certificate(recipient);
    must(cert.publicKey.asymmetricKeyDetails.modulusLength === 3072 &&
      Date.parse(cert.validTo) > Date.now(), 'Invalid or expired recipient');
    fs.mkdirSync(dest);
    const members=[path.join(root,'manifest.json'),...inputs];
    let section=0, size=0;
    for (const [i,input] of members.entries()) {
      const bytes=fs.statSync(input).size+412;
      must(bytes <= 84000000,'Oversized member');
      if(!section || size+bytes>84000000) { size=0; section++; }
      const dir=path.join(dest,String(section).padStart(2,'0'));
      if (!size) fs.mkdirSync(dir);
      await seal(input,path.join(dir,String(i).padStart(4,'0')+'.enc'),recipient);
      size+=bytes;
    }
    must(section<=20,'Transfer exceeds configured upload slots');
    const data={source,packageIdentity:identity,bytes:m.packageBytes,parts:section,files:m.files.length,
      run:process.env.GITHUB_RUN_ID,attempt:process.env.GITHUB_RUN_ATTEMPT,recipient:cert.fingerprint256,
      status:'INTEGRITY_VERIFIED_QA_PENDING'};
    fs.writeFileSync(proof,JSON.stringify(data,null,2),{flag:'wx'});
    fs.appendFileSync(process.env.GITHUB_OUTPUT,'parts='+section+'\n');
    console.log('OCASO_DELIVERY '+JSON.stringify(data));
    return;
  }
  const transfer=json(proof);
  must(transfer.source === source && transfer.packageIdentity === identity &&
    transfer.run === process.env.GITHUB_RUN_ID && transfer.attempt === process.env.GITHUB_RUN_ATTEMPT,
    'Private output changed since transfer');
  if (mode === 'verify') return;
  must(mode === 'journey','Unsupported operation');
  const journey=json(path.join(evidence,'ordinary-journey','receipt.json'));
  must(journey.source === source && journey.packageIdentity === identity &&
    journey.status === 'CONTINUOUS_I_V_REOPENED' && journey.continuousJourneyVerified === true,
    'No matching I-V journey');
  for (const [file,engine] of [['browser','chromium'],['webkit','webkit']]) {
    const result=json(path.join(evidence,file,'playtest.json'));
    must(result.source===source && result.engine===engine && result.packageBytes===m.packageBytes &&
      result.status==='OBSERVED', 'Missing '+engine+' QA');
  }
  const save=json(path.join(evidence,'existing-save-upgrade.json'));
  must(save.status==='EXISTING_SAVE_UPGRADE_PASSED' && save.targetSource === source, 'Missing save test');
  fs.writeFileSync(path.join(evidence,'ocaso-journey.json'),JSON.stringify({
    ...transfer,status:'CONTINUOUS_I_V_REOPENED',physicalDevicesTested:false
  },null,2),{flag:'wx'});
}
if(require.main===module) main().catch(e=>{console.error(e.message);process.exitCode=1});
