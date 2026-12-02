"""Artifact-backed tests; pass the exact rev55 reference ZIPs, not mock positives."""
import argparse
import copy
import json
from pathlib import Path
import tempfile
import zipfile
import audit_viewport_receipts as a


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--archive', type=Path, required=True)
    p.add_argument('--kit', type=Path, required=True)
    opts = p.parse_args()
    archive, kit = opts.archive, opts.kit
    sha = '9bca5137f1e601e66f1899dacf86741a3a4d79c988fe6993c2b543201761a4c7'
    ks = '875293bb8b699cfe11248582c2addbae36bcecf898868f407f6b74eb3d2af149'
    source = 'bc4c367300dfec18661887ece3fc5796dfe6b2af'
    request = '29b5ced64cd971ffc022b410c02cec71938b4655'
    baseline = a.audit(archive, sha, kit, ks, source, request, 'main')
    assert [len(baseline['engines'][e]['shots']) for e in ('chromium', 'webkit')] == [8, 11]
    assert not baseline['fullParityCertified']
    print('PASS authenticated positive reference (not a candidate)')

    def rejects(label, action, expected):
        try:
            action()
        except ValueError as ex:
            assert expected in str(ex), (label, str(ex))
            print('PASS reject', label)
        else:
            raise AssertionError(label)

    def tamper(label, member, transform, error):
        with tempfile.TemporaryDirectory() as d:
            target = Path(d) / 'tampered.zip'
            with zipfile.ZipFile(archive) as old, zipfile.ZipFile(target, 'w', compression=zipfile.ZIP_DEFLATED) as new:
                for name in old.namelist():
                    raw = old.read(name)
                    new.writestr(name, transform(raw) if name == member else raw)
            rejects(label, lambda: a.audit(target, a.sha(target.read_bytes()), kit, ks, source, request, 'main'), error)

    def alter(raw, change):
        obj = json.loads(raw)
        change(obj)
        return json.dumps(obj).encode()

    rejects('wrong archive digest', lambda: a.audit(archive, '0'*64, kit, ks, source, request, 'main'), 'ZIP SHA256 mismatch')
    rejects('wrong source', lambda: a.audit(archive, sha, kit, ks, '0'*40, request, 'main'), 'Wrong capture provenance')
    tamper('modified screenshot', 'browser/fresh-viewport-landscape.png', lambda raw: raw+b'x', 'Changed screenshot')
    tamper('synthetic viewport', 'browser/playtest.json', lambda raw: alter(raw, lambda o: o['sessions']['fresh']['selectedRotation']['frames'][1]['viewport'].update(canvasWidth=640)), 'Synthetic viewport')
    tamper('stale telemetry', 'browser/playtest.json', lambda raw: alter(raw, lambda o: o['sessions']['fresh']['selectedRotation']['frames'][1].update(serial=43)), 'Stale or unstable telemetry')
    tamper('lost context', 'browser/playtest.json', lambda raw: alter(raw, lambda o: o['sessions']['fresh'].update(contextEvents=[{'name': 'webglcontextlost'}])), 'Reload, page error or lost graphics context')
    rejects('same-source pairing', lambda: a.compare(baseline, baseline), 'Expected pinned Main')
    mock = copy.deepcopy(baseline)
    mock['source'] = '1'*40; mock['target'] = 'integration'
    mock['engines']['chromium']['browserSha256'] = '2'*64
    rejects('unmatched browser', lambda: a.compare(baseline, mock), 'Incomparable measurement input')
    mock = copy.deepcopy(baseline)
    mock['source'] = '1'*40; mock['target'] = 'integration'
    mock['engines']['chromium']['frames'][1]['camera']['x'] += 10
    r = a.compare(baseline, mock)
    assert r['engines']['chromium']['cameraDelta']['landscape']['x']['difference'] == 10 and not r['fullParityCertified']
    print('PASS preserve synthetic camera regression (not candidate evidence)')
    assert a.ulps(0., -0.) == 0 and a.ulps(-1., 1.) > 0
    print('PASS signed float32 ULP')
    print('11/11 checks passed')


if __name__ == '__main__': main()
