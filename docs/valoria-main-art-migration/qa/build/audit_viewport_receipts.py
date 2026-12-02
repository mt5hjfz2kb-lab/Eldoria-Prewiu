"""Independent read-only audit of PR201 real WebGL evidence; never a full parity gate."""
import argparse
import hashlib
import io
import json
import math
import re
import struct
import zipfile
from pathlib import Path
from PIL import Image, ImageCms, ImageStat

SIZES = ((390, 844), (844, 390), (390, 844))
LABELS = ('portrait-before', 'landscape', 'portrait-return')
CAMERA = ('x', 'y', 'z', 'zoom')
FOLDERS = {'browser': 'chromium', 'webkit': 'webkit'}


def need(ok, message):
    if not ok:
        raise ValueError(message)


def sha(data):
    return hashlib.sha256(data).hexdigest()


def authenticated(path, digest):
    need(sha(path.read_bytes()) == digest, 'ZIP SHA256 mismatch: ' + path.name)
    z = zipfile.ZipFile(path)
    try:
        need(len(z.namelist()) == len(set(z.namelist())), 'Duplicate ZIP members')
        need(z.testzip() is None, 'ZIP CRC mismatch')
        return z
    except Exception:
        z.close()
        raise


def read(z, name):
    return json.loads(z.read(name).decode('utf-8-sig'))


def pixels(raw, size):
    with Image.open(io.BytesIO(raw)) as im:
        need(im.format == 'PNG' and im.size == tuple(size), 'Invalid screenshot dimensions or format')
        im.verify()
    with Image.open(io.BytesIO(raw)) as im:
        rgb = im.convert('RGB')
        if im.info.get('icc_profile'):
            rgb = ImageCms.profileToProfile(rgb, ImageCms.ImageCmsProfile(io.BytesIO(im.info['icc_profile'])),
                                            ImageCms.createProfile('sRGB'), outputMode='RGB')
        return ImageStat.Stat(rgb).mean


def ulps(a, b):
    def order(v):
        n = struct.unpack('>I', struct.pack('>f', v))[0]
        return 0x80000000 - (n & 0x7fffffff) if n & 0x80000000 else 0x80000000 + n
    return abs(order(a) - order(b))


def delta(a, b):
    return {k: {'difference': b[k] - a[k], 'float32Ulps': ulps(a[k], b[k])} for k in CAMERA}


def audit(archive, archive_sha, kit, kit_sha, source, request_commit, target):
    need(all(re.fullmatch('[0-9a-f]{40}', value) for value in (source, request_commit)), 'Full source and request SHA required')
    with authenticated(archive, archive_sha) as z, authenticated(kit, kit_sha) as k:
        for line in k.read('kit.sha256').decode().splitlines():
            digest, name = line.split('  ', 1)
            need(sha(k.read(name)) == digest, 'Changed kit member: ' + name)
        origin = read(z, 'capture-source.json')
        need((origin['source'], origin['requestCommit'], origin['target']) == (source, request_commit, target), 'Wrong capture provenance')
        if target == 'main':
            need(origin.get('verifiedMainRepairPR') == 202, 'Main is not verified repair reference')
        m = read(z, 'manifest.json')
        need((m['source'], m['target'], m['status']) == (source, 'WebGL', 'PRIVATE_PACKAGE_VERIFIED'), 'Wrong package manifest')
        need(len({f['name'] for f in m['files']}) == len(m['files']) and sum(f['bytes'] for f in m['files']) == m['packageBytes'], 'Inconsistent package size or duplicate files')
        for name, field in [('raw-manifest.json', 'rawManifestSha256'), ('delivery-integrity.json', 'deliveryIntegritySha256'),
                            ('packed-assets.json', 'packedSha256'), ('web-build.json', 'receiptSha256')]:
            need(sha(z.read(name)) == m[field], 'Broken package receipt: ' + name)
        need(read(z, 'raw-manifest.json')['source'] == source and read(z, 'web-build.json')['source_sha'] == source, 'Wrong raw build identity')
        out = {'source': source, 'requestCommit': request_commit, 'archiveSha256': archive_sha, 'kitSha256': kit_sha,
               'target': target, 'run': origin['run'], 'attempt': origin['attempt'],
               'packageManifestSha256': sha(z.read('manifest.json')), 'packageBytes': m['packageBytes'], 'engines': {},
               'physicalDeviceTested': False, 'fullParityCertified': False}
        for folder, engine in FOLDERS.items():
            r = read(z, folder + '/playtest.json')
            need((r['source'], r['status'], r['engine'], r['packageManifestSha256'], r['packageBytes']) ==
                 (source, 'OBSERVED', engine, out['packageManifestSha256'], m['packageBytes']), 'Wrong player receipt')
            for field, name in [('driverSha256', 'webgl_player.py'), ('observerSha256', 'webgl-observer.js')]:
                need(r[field] == sha(k.read('build/' + name)), 'Player driver differs from kit')
            need(set(r['sessions']) == {'fresh', 'reopened'}, 'Incomplete browser sessions')
            shots = {}
            for phase, s in r['sessions'].items():
                need(s['mainDocumentNavigations'] == 1 and not s['pageErrors'] and s['contextEvents'] == [], 'Reload, page error or lost graphics context')
                for cp in s['checkpoints']:
                    name = phase + '-' + cp['label']
                    need(name not in shots, 'Duplicate checkpoint')
                    raw = z.read(folder + '/' + name + '.png')
                    need(sha(raw) == cp['screenshotSha256'], 'Changed screenshot: ' + name)
                    shots[name] = {'checkpoint': cp, 'meanSRGB': pixels(raw, cp['unityDimensions'])}
                for name, measure in s['measurements'].items():
                    if isinstance(measure, dict):
                        need(sha(z.read(folder + '/' + phase + '-' + name + '-draws.json')) == measure['rawSha256'], 'Changed draw telemetry')
            fresh = r['sessions']['fresh']; reopened = r['sessions']['reopened']
            rot = fresh['selectedRotation']
            need(rot['status'] == 'REAL_SELECTED_VIEWPORT_OBSERVED' and rot['samePlayerAndObjective'] and len(rot['frames']) == 3, 'Incomplete real rotation')
            last_serial = -1; identity = None
            for row, label, size in zip(rot['frames'], LABELS, SIZES):
                w, h = size; v = row['viewport']; cp = shots['fresh-viewport-' + label]['checkpoint']; state = cp['state']
                need(row['label'] == label and tuple(row['dimensions']) == size and tuple(cp['unityDimensions']) == size and
                     (v['innerWidth'], v['innerHeight'], v['canvasWidth'], v['canvasHeight'], v['dpr']) == (w, h, w, h, 1), 'Synthetic viewport or invalid sequence')
                need(row['settledFrames'] >= 3 and row['serial'] > last_serial, 'Stale or unstable telemetry')
                last_serial = row['serial']
                need((row['bastion'], row['sawmill'], row['selected'], state['inWorld'], state['narrative']) == (1, 0, 'sawmill', False, False), 'Wrong live selection')
                need(row['objective'] == state['objective'] and row['selected'] == state['selected'] and row['sawmill'] == state['sawmill'], 'Rotation disagrees with screenshot checkpoint')
                now = (cp['playerName'], state['objective'], state['revision'], state['wood'])
                if identity is None: identity = now
                need(now == identity and bool(now[0]), 'Player/progression changed during rotation')
                need(row['screenshotSha256'] == cp['screenshotSha256'], 'Rotation screenshot hash mismatch')
                need(all(math.isfinite(row['camera'][key]) for key in CAMERA) and row['camera']['zoom'] > 0, 'Invalid camera values')
            restore = shots['reopened-restored']['checkpoint']
            need(restore['playerName'] == identity[0] and all(restore['state'][key] == r['saved'][key] for key in ('sawmill', 'wood', 'revision')), 'Saved player state not restored')
            cycles = {phase: [t['world'] for t in s['stateTransitions']] for phase, s in r['sessions'].items()}
            need(cycles == ({'fresh': [False, True, False, True, False, True, False], 'reopened': [False]} if engine == 'chromium' else
                            {'fresh': [False], 'reopened': [False, True, False, True, False]}), 'World round trips differ from original smoke route')
            out['engines'][engine] = {'driverSha256': r['driverSha256'], 'observerSha256': r['observerSha256'],
                'viewportProbeSha256': sha(k.read('build/viewport_contract.py')), 'browserSha256': r['browserSha256'],
                'playwright': r['playwright'], 'softwareRequested': r['softwareRequested'], 'gpu': fresh['gpu'],
                'browserVersion': fresh['browserVersion'], 'shots': shots, 'frames': rot['frames'], 'cycles': cycles,
                'saved': r['saved'], 'consoleErrors': {phase: s['consoleErrors'] for phase, s in r['sessions'].items()},
                'portraitReturnDelta': delta(rot['frames'][0]['camera'], rot['frames'][2]['camera'])}
        a, b = (out['engines'][e] for e in ('chromium', 'webkit'))
        out['crossEngineCameraDelta'] = {label: delta(x['camera'], y['camera']) for label, x, y in zip(LABELS, a['frames'], b['frames'])}
        out['crossEngineMeanSRGBDelta'] = {label: [y-x for x,y in zip(a['shots']['fresh-viewport-'+label]['meanSRGB'], b['shots']['fresh-viewport-'+label]['meanSRGB'])] for label in LABELS}
        out['status'] = 'AUTHENTICATED_FOCAL_OBSERVATION_NOT_CERTIFICATION'
        return out


def compare(main, candidate):
    need(main['target'] == 'main' and candidate['target'] == 'integration' and main['source'] != candidate['source'], 'Expected pinned Main and distinct integration candidate')
    result = {}
    for engine in FOLDERS.values():
        a, b = (x['engines'][engine] for x in (main, candidate))
        for key in ('driverSha256', 'observerSha256', 'viewportProbeSha256', 'browserSha256', 'playwright', 'softwareRequested', 'gpu', 'browserVersion'):
            need(a[key] == b[key], 'Incomparable measurement input: ' + engine + '/' + key)
        need(a['shots'].keys() == b['shots'].keys(), 'Different checkpoint coverage')
        states = {name: {'main': v['checkpoint']['state'], 'candidate': b['shots'][name]['checkpoint']['state']}
                  for name, v in a['shots'].items() if v['checkpoint']['state'] != b['shots'][name]['checkpoint']['state']}
        result[engine] = {'checkpointStateDifferences': states, 'savedEqual': a['saved'] == b['saved'],
            'cameraDelta': {label: delta(x['camera'], y['camera']) for label, x, y in zip(LABELS, a['frames'], b['frames'])},
            'mainConsoleErrors': a['consoleErrors'], 'candidateConsoleErrors': b['consoleErrors']}
    return {'status': 'FOCAL_COMPARISON_REQUIRES_REVIEW', 'fullParityCertified': False, 'engines': result}


def main():
    p = argparse.ArgumentParser(description=__doc__)
    for name in ('archive', 'kit', 'output'): p.add_argument('--' + name, type=Path, required=True)
    for name in ('archive-sha', 'kit-sha', 'source', 'request-commit'): p.add_argument('--' + name, required=True)
    p.add_argument('--target', choices=('main', 'integration'), required=True)
    p.add_argument('--baseline', type=Path, help='Previously authenticated baseline audit JSON')
    p.add_argument('--baseline-sha', help='SHA256 of the baseline audit JSON')
    a = p.parse_args()
    need(bool(a.baseline) == bool(a.baseline_sha), 'Baseline report and its exact digest are required together')
    result = audit(a.archive, a.archive_sha, a.kit, a.kit_sha, a.source, a.request_commit, a.target)
    if a.baseline:
        raw = a.baseline.read_bytes()
        need(sha(raw) == a.baseline_sha, 'Baseline audit digest mismatch')
        result['paired'] = compare(json.loads(raw), result)
    with a.output.open('x', encoding='utf-8') as f: json.dump(result, f, indent=2, allow_nan=False)
    print(result['status'])


if __name__ == '__main__': main()
