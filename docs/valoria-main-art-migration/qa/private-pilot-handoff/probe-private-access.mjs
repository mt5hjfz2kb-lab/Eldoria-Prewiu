#!/usr/bin/env node
// Run only on an already-authorized QA-only private deployment, not a public
// Pages URL or real tester link. No upload, invitations, storage changes or writes.
// Provide the exact release and SHA from the reviewed private manifest.
import {createHash} from 'node:crypto';
import {readFile} from 'node:fs/promises';
const env=process.env;
const origin=env.ELDORIA_QA_ORIGIN;
const release=env.ELDORIA_QA_RELEASE;
const source=env.ELDORIA_QA_SOURCE_SHA;
const expectedManifest=env.ELDORIA_QA_WEB_MANIFEST_SHA256;
const approved=env.ELDORIA_QA_VALID_TOKEN;
const expired=env.ELDORIA_QA_EXPIRED_TOKEN;
const revoked=env.ELDORIA_QA_REVOKED_TOKEN;
const cookieName='__Host-eldoria_beta';
const tokenShape=/^[A-Za-z0-9_-]{20,170}\.[A-Za-z0-9_-]{43}$/;
const checks=[];
function requireCondition(condition,label){if(!condition)throw Error(label);checks.push(label);}
function need(condition,label){if(!condition)throw Error(label);}
async function get(path,cookie=null,method='GET'){
 return fetch(origin+path,{method,redirect:'manual',cache:'no-store',
  headers:cookie?{Cookie:cookie}:{}});
}
function cookie(token){return cookieName+'='+token;}
async function expect(path,status,label,c=null,method='GET'){
 const r=await get(path,c,method);
 requireCondition(r.status===status,label);
 return r;
}
async function run(){
 const u=new URL(origin);
 need(env.ELDORIA_QA_ONLY_AUTHORIZED==='yes'&&u.protocol==='https:'&&u.origin===origin&&
   !u.hostname.endsWith('.github.io')&&!u.hostname.endsWith('.pages.dev')&&
   !u.hostname.endsWith('.chatgpt.site'),'QA_PRIVATE_ORIGIN_REQUIRED');
 need(/^[A-Za-z0-9_-]+$/.test(release)&&/^[a-f0-9]{40}$/.test(source)&&
   /^[a-f0-9]{64}$/.test(expectedManifest),'EXACT_IDENTITY_REQUIRED');
 need([approved,expired,revoked].every(x=>tokenShape.test(x||''))&&
   new Set([approved,expired,revoked]).size===3,'THREE_AUTHORIZED_QA_FIXTURES_REQUIRED');
 const manifestPath='/build-manifest.json';
 const assetPath=env.ELDORIA_QA_PROTECTED_ASSET;
 need(/^\/Build\/[A-Za-z0-9_.-]+$/.test(assetPath||''),'EXACT_PROTECTED_ASSET_REQUIRED');
 await expect('/',403,'anonymous_index_403');
 await expect(assetPath,403,'anonymous_asset_403',null,'HEAD');
 const dot=approved.indexOf('.');
 const pos=dot+1;const forged=approved.slice(0,pos)+(approved[pos]==='A'?'B':'A')+approved.slice(pos+1);
 await expect('/entrar/'+forged,403,'forged_403');
 await expect('/entrar/'+expired,403,'expired_link_403');
 await expect('/entrar/'+revoked,403,'revoked_link_403');
 await expect(assetPath,403,'expired_cookie_403',cookie(expired),'HEAD');
 await expect(assetPath,403,'revoked_cookie_403',cookie(revoked),'HEAD');
 const entry=await expect('/entrar/'+approved,302,'approved_302');
 const set=entry.headers.get('Set-Cookie')||'';
 requireCondition(set.startsWith(cookieName+'=')&&/;\s*HttpOnly/i.test(set)&&
  /;\s*Secure/i.test(set)&&/;\s*SameSite=Lax/i.test(set)&&/;\s*Path=\//i.test(set),
  'secure_cookie');
 const next=new URL(entry.headers.get('Location'),origin);
 requireCondition(next.origin===origin&&!next.pathname.includes('/entrar/')&&
   !next.href.includes(approved),'clean_redirect');
 const c=set.split(';')[0];
 const session=await expect('/beta/session',200,'approved_session_200',c);
 const data=await session.json();
 requireCondition(data.release===release&&data.source_sha===source&&data.consent===true,
   'exact_session');
 const root=await expect('/',200,'approved_index_200',c);
 requireCondition(/no-store/i.test(root.headers.get('Cache-Control')||''),'index_no_store');
 const asset=await expect(assetPath,200,'approved_asset_200',c,'HEAD');
 requireCondition(/no-store/i.test(asset.headers.get('Cache-Control')||''),'protected_asset_no_store');
 const manifest=await expect(manifestPath,200,'approved_manifest_200',c);
 const digest=createHash('sha256').update(Buffer.from(await manifest.arrayBuffer())).digest('hex');
 requireCondition(digest===expectedManifest,'manifest_bytes_exact');
 console.log(JSON.stringify({status:'PRIVATE_ACCESS_QA_PASS',release,source_sha:source,
   web_manifest_sha256:digest,checks,gameplay_verified:false,physical_device_verified:false,
   telemetry_verified:false,invite_allowed:false}));
}
run().catch(e=>{ // Do not leak signed URLs, cookie values, or exceptions containing them.
 console.error(JSON.stringify({status:'PRIVATE_ACCESS_QA_BLOCKED',checks,
   failure:/^[A-Za-z0-9_]{1,100}$/.test(e?.message||'')?e.message:'transport_or_response_error',
   invite_allowed:false}));process.exitCode=1;
});
