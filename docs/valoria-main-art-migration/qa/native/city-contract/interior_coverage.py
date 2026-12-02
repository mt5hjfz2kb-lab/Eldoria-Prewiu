"""Fail closed when the standalone city probe omits an interior ray."""
import math

IDS = ('bastion', 'sawmill', 'barracks', 'granary', 'stoneworks')
GRID = {f'grid-{x}-{y}' for y in range(17) for x in range(13)}


def require_interior_coverage(focus, picks):
    """Use direct hotspot colliders, including disabled indices, as the oracle.

    This is a coverage gate, not a PhysX model or a replacement for parity.
    An exact hit disagreement (including one in an interior ray) remains red
    in the existing comparator. The old corner and grid rays are mandatory.
    """
    buildings = focus['buildings']
    if len(buildings) != len(IDS) or {b['id'] for b in buildings} != set(IDS):
        raise ValueError('Incomplete hotspot inventory')
    expected = set(GRID)
    interior_count = 0
    for b in buildings:
        name = b['id']
        target = b.get('target') or {}
        path = target.get('path')
        if not path:
            if b['focusSource'] != 'no target in scene':
                raise ValueError('Missing hotspot path: '+name)
            continue
        expected.add(name+'-pivot')
        direct = [c for c in b['colliders'] if c['pose']['path'] == path]
        for n, c in enumerate(direct):
            if type(c['enabled']) is not bool or type(c['pose']['active']) is not bool:
                raise ValueError('Invalid collider activity: '+name)
            if not (c['enabled'] and c['pose']['active']):
                continue
            prefix = f'{name}-collider-{n}-'
            expected.add(prefix+'center')
            expected.update(prefix+str(k) for k in range(8))
            expected.update(prefix+'inside-'+str(k) for k in range(8))
            interior_count += 8
    rays = picks['rays']
    names = [ray['source'] for ray in rays]
    if len(names) != len(set(names)) or set(names) != expected:
        raise ValueError('Wrong ray coverage; missing='+str(sorted(expected-set(names)))+
                         '; extra='+str(sorted(set(names)-expected)))
    for ray in rays:
        if type(ray['inside']) is not bool or not isinstance(ray['id'], str):
            raise ValueError('Malformed pick result: '+ray['source'])
        if not ray['inside'] and ray['id']:
            raise ValueError('Unexpected pick outside viewport: '+ray['source'])
        for field, axes in (('pixel','xy'), ('origin','xyz'), ('direction','xyz')):
            v = ray[field]
            if any(type(v[k]) not in (int,float) or not math.isfinite(v[k]) for k in axes):
                raise ValueError('Invalid ray '+field+': '+ray['source'])
        if not any(ray['direction'][k] for k in 'xyz'):
            raise ValueError('Degenerate pick ray: '+ray['source'])
    return {'rays': len(rays), 'interiorRays': interior_count,
            'interiorInsideViewport': sum(r['inside'] for r in rays if '-inside-' in r['source'])}


def verify_receipt(folder, frames, run):
    """Recompute the launcher receipt from authenticated raw pick members.

    Called by the paired comparator for each standalone source separately.
    Equality of two receipts alone cannot establish that either has coverage.
    """
    import hashlib
    import json
    from pathlib import Path
    expected = {f'real-unity-contract-{n}-{i}-{s}' for n in range(1, 6)
                for i in ('overview', *IDS) for s in ('390x844', '844x390')}
    if set(frames) != expected:
        raise ValueError('Incomplete standalone frame set for interior coverage')
    tool_hash = hashlib.sha256(Path(__file__).read_bytes()).hexdigest()
    if run['measurementInputs'].get('interiorCoverage') != tool_hash:
        raise ValueError('Interior coverage tool identity mismatch')
    actual = {}
    for state in sorted(expected):
        picks = json.loads((folder/(state+'.picks.json')).read_text(encoding='utf-8-sig'))
        frame = frames[state]
        if (picks['sourceCommit'], picks['frame'], picks['sample'], picks['width'], picks['height']) != (
                frame['sourceCommit'], frame['frame'], state, frame['targetWidth'], frame['targetHeight']):
            raise ValueError('Interior receipt has unmatched raw pick identity: '+state)
        actual[state] = require_interior_coverage(frame, picks)
        if actual[state]['interiorRays'] == 0:
            raise ValueError('No direct active collider interior rays: '+state)
    if json.dumps(actual, sort_keys=True) != json.dumps(run.get('interiorCoverage'), sort_keys=True):
        raise ValueError('Interior coverage receipt differs from raw evidence')
    return actual
