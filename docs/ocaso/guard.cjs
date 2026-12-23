'use strict';

const fs = require('node:fs');
const {isDeepStrictEqual} = require('node:util');
const branch = 'experiment/eldoria-ocaso-20261216';
const id = 'valoria-main-art-substitution-20261128';
const owner = 'codex-eldoria-ocaso-20261224';
const revision = 61;
const resource = 'windows-runner-heavy';
const registryPath = 'pipeline/active-workstreams.json';

// Do not rely on a queued job or the branch snapshot to establish current ownership.
function validateRegistry(registry, runId) {
  const held = registry.active.filter(w => Array.isArray(w.resources) && w.resources.includes(resource));
  const claim = held[0];
  const rotation = registry.resource_rotation;
  if (held.length !== 1 || registry.active.filter(w => w.id === id).length !== 1 ||
      claim.id !== id || claim.owner !== owner || claim.status !== 'active' ||
      claim.ownership_revision !== revision || claim.branch !== branch ||
      claim.ownership_state !== 'claimed' || claim.write_scope_released !== false ||
      !Array.isArray(claim.scope) || !claim.scope.length ||
      rotation?.resource !== resource || rotation.current_workstream !== id ||
      (rotation.current_run_id !== null && String(rotation.current_run_id) !== String(runId))) {
    throw Error('Ocaso does not hold the current exclusive Windows reservation');
  }
  return claim.scope;
}

async function ensureQueue({github, context}) {
  const pending = new Map();
  for (const status of ['requested', 'pending', 'queued', 'waiting', 'in_progress']) {
    const runs = await github.paginate(github.rest.actions.listWorkflowRunsForRepo, {...context.repo, status, per_page: 100});
    for (const run of runs) if (String(run.id) !== String(context.runId)) pending.set(run.id, run);
  }
  for (const run of pending.values()) {
    const jobs = await github.paginate(github.rest.actions.listJobsForWorkflowRun, {...context.repo, run_id: run.id, per_page: 100});
    if (jobs.length && jobs.every(j => j.status === 'completed')) continue;
    // The two historical empty records are also handled by the integration inventory.
    if (!jobs.length && [37642384303, 37642364289].includes(run.id)) continue;
    const path = run.path;
    if (!/^[.]github\/workflows\/[\w.-]+[.]ya?ml$/.test(path)) throw Error('Unclassified active workflow ' + run.id);
    const res = await github.rest.repos.getContent({...context.repo, ref: run.head_sha, path});
    if (typeof res.data.content !== 'string' || res.data.encoding !== 'base64') throw Error('Cannot classify active workflow ' + run.id);
    const yaml = Buffer.from(res.data.content, 'base64').toString('utf8');
    const labels = Array.from(yaml.matchAll(/^\s*runs-on:\s*(.+?)\s*$/gm), m => m[1]);
    const reusable = /^\s*uses:\s*["']?(?:\.\/|[\w.-]+\/[\w.-]+\/)[.]github\/workflows\//m.test(yaml);
    if (!labels.length || reusable || !labels.every(v => /^ubuntu-(latest|2[02468]\.04)$/.test(v))) {
      throw Error('Concurrent native or unclassified workflow ' + run.id);
    }
  }
}

module.exports = async function verify({github, context, core}, requestPath) {
  const request = JSON.parse(fs.readFileSync(requestPath, 'utf8'));
  if (context.eventName !== 'push' || context.ref !== 'refs/heads/' + branch ||
      context.repo.owner + '/' + context.repo.repo !== 'mt5hjfz2kb-lab/Eldoria-Prewiu' ||
      !/^[a-f0-9]{40}$/.test(context.sha) ||
      Object.keys(request).sort().join() !== 'ownership_revision,request_id,suite,target' ||
      request.target !== 'integration' || request.ownership_revision !== revision ||
      !['viewport-player', 'city-contract'].includes(request.suite) ||
      typeof request.request_id !== 'string' || !/^ocaso-[a-z0-9-]{1,58}$/.test(request.request_id)) {
    throw Error('Malformed or inapplicable Ocaso request');
  }
  await ensureQueue({github,context});
  const tip = async name => (await github.rest.git.getRef({...context.repo, ref: 'heads/' + name})).data.object.sha;
  const read = async ref => {
    const {data: entry} = await github.rest.repos.getContent({...context.repo, ref, path: registryPath});
    const {data: blob} = await github.rest.git.getBlob({...context.repo, file_sha: entry.sha});
    if (!entry.sha || blob.sha !== entry.sha || blob.encoding !== 'base64') throw Error('Unverifiable registry');
    return validateRegistry(JSON.parse(Buffer.from(blob.content, 'base64').toString('utf8')),context.runId);
  };
  const main = await tip('main');
  const [snapshot, live] = await Promise.all([read(context.sha), read(main)]);
  if (!isDeepStrictEqual(snapshot, live)) throw Error('Ocaso scope changed after the request');
  if (await tip(branch) !== context.sha || await tip('main') !== main) throw Error('Updated branch or registry. Recheck before using Windows');
  core.setOutput('phases', JSON.stringify([request.suite === 'viewport-player' ? 'WebGL' : 'city-contract']));
  core.info('Verified Ocaso request ' + request.request_id + ' at ' + context.sha + ', reservation ' + revision + ' from ' + main);
};
