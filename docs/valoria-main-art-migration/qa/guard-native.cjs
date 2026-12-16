const fs = require('node:fs');

module.exports = async function verify({ github, context, core }, requestPath) {
  const id = 'valoria-main-art-substitution-20261128';
  const owner = 'codex-direccion-videojuegos-eldoria-20261207';
  const branch = 'integration/valoria-main-art-20261128';
  const resource = 'windows-runner-heavy';
  const source = {
    main: 'd74f1a29d5472e9037d8534142768d4c13667ddd',
    donor: '6057c2604de84ae27f47ede44eafa294c96bcd24',
    integration: context.sha
  };
  const councilBranch = 'fix/eldoria-bastion-iv-council-priority-20261129';
  const councilWorkstream = 'eldoria-bastion-iv-council-priority-20261129';
  const request = JSON.parse(fs.readFileSync(requestPath, 'utf8'));
  if (context.eventName !== 'push' || context.ref !== 'refs/heads/' + branch ||
      (!Object.hasOwn(source, request.target) && request.target !== 'council') ||
      !Number.isSafeInteger(request.ownership_revision) || request.ownership_revision < 1 ||
      typeof request.request_id !== 'string' || !/^[a-z0-9-]{1,64}$/.test(request.request_id)) {
    throw new Error('Malformed or inapplicable native capture request');
  }
  const [{ data: tip }, { data: latest }] = await Promise.all(
    [branch, 'main'].map(name => github.rest.git.getRef({ ...context.repo, ref: 'heads/' + name }))
  );
  if (tip.object.sha !== context.sha) throw new Error('Integration HEAD advanced; new request required');
  const { data: entry } = await github.rest.repos.getContent({
    ...context.repo, ref: latest.object.sha, path: 'pipeline/active-workstreams.json'
  });
  const { data: blob } = await github.rest.git.getBlob({ ...context.repo, file_sha: entry.sha });
  if (blob.sha !== entry.sha || blob.encoding !== 'base64') throw new Error('Unverifiable Main registry');
  const reg = JSON.parse(Buffer.from(blob.content, 'base64').toString('utf8'));
  const held = reg.active.filter(item => (item.resources || []).includes(resource));
  const claim = held[0];
  const rotation = reg.resource_rotation;
  if (held.length !== 1 || claim.id !== id || claim.owner !== owner ||
      claim.ownership_state !== 'claimed' || claim.branch !== branch ||
      claim.ownership_revision !== request.ownership_revision ||
      rotation?.resource !== resource || rotation.current_workstream !== id ||
      (rotation.current_run_id != null && String(rotation.current_run_id) !== String(context.runId))) {
    throw new Error('Windows lease, owner, revision or resource rotation no longer matches this run');
  }
  if (request.reuse !== undefined) {
    const reuse = request.reuse;
    if (request.suite !== 'council-player' || request.target !== 'council' || request.repair_pr !== 202 ||
        request.source_commit !== '0e648caac31f272e9b09b385839f847f3581a9ac' ||
        !reuse || Object.keys(reuse).sort().join(',') !== 'build_attempt,build_run_id,package_manifest_sha256' ||
        reuse.build_run_id !== 46251571201 || reuse.build_attempt !== 1 ||
        reuse.package_manifest_sha256 !== '28251bb3a96d52133b6c7534f768f0909045d549ac547c11731f2cfc1b0344f1') {
      throw new Error('Unrecognized private build identity');
    }
  }
  if (request.resume !== undefined && (![46259971429, 46273369162, 46284645647, 46290583737].includes(request.resume) || request.reuse === undefined)) {
    throw new Error('Unrecognized private checkpoint or missing raw build identity');
  }
  core.setOutput('resume', request.resume === undefined ? 'false' : 'true');
  core.setOutput('resume_run', String(request.resume || ''));
  core.setOutput('resume_artifact', request.resume === 46290583737 ? '15322346676' : request.resume === 46284645647 ? '15319304545' : request.resume === 46273369162 ? '15317023994' : '15310183432');
  core.setOutput('resume_kind', request.resume === 46290583737 ? 'council-final' : request.resume === 46284645647 ? 'council-v' : request.resume === 46273369162 ? 'council-iii' : 'council');
  const councilCandidate = request.target === 'council';
  const promotedMain = request.target === 'main' && request.repair_pr !== undefined;
  if (councilCandidate || promotedMain) {
    if (!Number.isSafeInteger(request.repair_pr) || request.repair_pr < 1 ||
        !/^[a-f0-9]{40}$/.test(request.source_commit || '')) {
      throw new Error('Council reference requires the explicit repair PR number and source SHA');
    }
    const {data: pr} = await github.rest.pulls.get({...context.repo, pull_number: request.repair_pr});
    const repo = context.repo.owner + '/' + context.repo.repo;
    if (pr.number !== request.repair_pr || pr.base.ref !== 'main' || pr.base.repo.full_name !== repo ||
        pr.head.repo?.full_name !== repo || pr.head.ref !== councilBranch) {
      throw new Error('Repair PR identity mismatch');
    }
    if (councilCandidate) {
      const {data: live} = await github.rest.git.getRef({...context.repo, ref: 'heads/' + councilBranch});
      const player = request.suite === 'council-player';
      if ((player && (request.repair_pr !== 202 || rotation.status !== 'pr201_council_player_only')) ||
          (!player && request.suite !== 'council-check') || pr.state !== 'open' || pr.merged ||
          pr.head.sha !== request.source_commit || live.object.sha !== request.source_commit ||
          !reg.active.some(w => w.id === councilWorkstream && w.branch === councilBranch &&
            w.status === 'active' && w.ownership_state === 'claimed' && w.owner && !w.write_scope_released)) {
        throw new Error('Council test source or active repair claim changed');
      }
    } else {
      if (!pr.merged || pr.state !== 'closed' || pr.merge_commit_sha !== request.source_commit) {
        throw new Error('Main reference is not the verified merge of the council repair');
      }
      const {data: relation} = await github.rest.repos.compareCommits({
        ...context.repo, base: request.source_commit, head: latest.object.sha
      });
      if (!['ahead', 'identical'].includes(relation.status) ||
          relation.merge_base_commit?.sha !== request.source_commit) {
        throw new Error('Council repair merge is not an ancestor of live Main');
      }
    }
    source[request.target] = request.source_commit;
  } else if (request.source_commit !== undefined || request.repair_pr !== undefined) {
    throw new Error('Source overrides are restricted to the verified council repair');
  }
  // Optional paired Main reference, using the exact independently merged
  // Council repair and only the advanced fixture within this same serial run.
  let referenceSource = '';
  if (request.reference_main !== undefined) {
    const reference = request.reference_main;
    if (request.target !== 'integration' || !['certify','repair-check','city-paired'].includes(request.suite) ||
        request.resume !== undefined || !reference ||
        Object.keys(reference).sort().join(',') !== 'repair_pr,source_commit' ||
        reference.repair_pr !== 202 || reference.source_commit !== 'bc4c367300dfec18661887ece3fc5796dfe6b2af') {
      throw new Error('Unexpected paired Main reference request');
    }
    const {data: repaired} = await github.rest.pulls.get({...context.repo, pull_number:202});
    const repo = context.repo.owner + '/' + context.repo.repo;
    if (!repaired.merged || repaired.state !== 'closed' ||
        repaired.base.repo.full_name !== repo || repaired.base.ref !== 'main' ||
        repaired.head.repo?.full_name !== repo || repaired.head.ref !== councilBranch ||
        repaired.merge_commit_sha !== reference.source_commit) {
      throw new Error('Reference is not the independently merged Council repair');
    }
    const {data: relation} = await github.rest.repos.compareCommits({
      ...context.repo, base:reference.source_commit, head:latest.object.sha
    });
    if (!['ahead','identical'].includes(relation.status) ||
        relation.merge_base_commit?.sha !== reference.source_commit) {
      throw new Error('Paired Main reference no longer ancestor of live Main');
    }
    const roots = await Promise.all([reference.source_commit,latest.object.sha].map(async sha => {
      const {data: commit} = await github.rest.git.getCommit({...context.repo,commit_sha:sha});
      const {data: tree} = await github.rest.git.getTree({...context.repo,tree_sha:commit.tree.sha});
      return tree.tree.find(x=>x.path==='Unity'&&x.type==='tree')?.sha;
    }));
    if (!roots[0] || roots[0] !== roots[1]) throw new Error('Live Main Unity tree diverges from paired reference');
    referenceSource=reference.source_commit;
  }
  core.setOutput('reference_source', referenceSource);
  core.setOutput('target', request.target);
  core.setOutput('source', source[request.target]);
  core.info('Native request ' + request.request_id + ', source ' + source[request.target] +
    ', registry commit ' + latest.object.sha + ', revision ' + request.ownership_revision);
};
