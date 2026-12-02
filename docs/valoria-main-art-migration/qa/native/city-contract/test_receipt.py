import copy
import hashlib
import json
from pathlib import Path
import tempfile
import unittest
import interior_coverage as c


class TestReceipt(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.folder = Path(self.tmp.name)
        self.frames = {}
        self.run = {'measurementInputs': {'interiorCoverage': hashlib.sha256(Path(c.__file__).read_bytes()).hexdigest()}, 'interiorCoverage': {}}
        for n in range(1, 6):
            for i in ('overview', *c.IDS):
                for s in ('390x844', '844x390'):
                    state = f'real-unity-contract-{n}-{i}-{s}'
                    w, h = map(int, s.split('x'))
                    frame = dict(sourceCommit='a'*40, frame=n, targetWidth=w, targetHeight=h,
                        buildings=[dict(id=k, target={}, colliders=[], focusSource='no target in scene') for k in c.IDS])
                    frame['buildings'][0].update(target={'path':'hotspot'},focusSource='verified box collider',colliders=[{'pose':{'path':'hotspot','active':True},'enabled':True}])
                    names = c.GRID | {'bastion-pivot','bastion-collider-0-center'} | {f'bastion-collider-0-{k}' for k in range(8)} | {f'bastion-collider-0-inside-{k}' for k in range(8)}
                    picks = dict(sourceCommit='a'*40, frame=n, sample=state, width=w, height=h,
                        rays=[dict(source=name,id='bastion',inside=True,pixel={'x':1,'y':2},origin={'x':0,'y':0,'z':0},direction={'x':0,'y':0,'z':1}) for name in sorted(names)])
                    self.frames[state] = frame
                    self.run['interiorCoverage'][state] = c.require_interior_coverage(frame,picks)
                    (self.folder/(state+'.picks.json')).write_text(json.dumps(picks))
        self.state = next(iter(self.frames))
        self.raw = self.folder/(self.state+'.picks.json')

    def check(self):
        return c.verify_receipt(self.folder,self.frames,self.run)

    def test_complete(self):
        self.assertEqual(len(self.check()),60)

    def test_tool_hash(self):
        self.run['measurementInputs']['interiorCoverage']='0'*64
        with self.assertRaises(ValueError): self.check()

    def test_missing_frame(self):
        del self.frames[self.state]
        with self.assertRaises(ValueError): self.check()

    def test_missing_receipt(self):
        del self.run['interiorCoverage']
        with self.assertRaises(ValueError): self.check()

    def test_forged_equal_receipts(self):
        self.run['interiorCoverage'][self.state]['rays']-=1
        with self.assertRaises(ValueError): self.check()

    def test_missing_ray(self):
        picks=json.loads(self.raw.read_text())
        picks['rays']=[r for r in picks['rays'] if not r['source'].endswith('inside-7')]
        self.raw.write_text(json.dumps(picks))
        self.run['interiorCoverage'][self.state]['interiorRays']-=1
        with self.assertRaises(ValueError): self.check()

    def test_identity(self):
        picks=json.loads(self.raw.read_text());picks['frame']+=1
        self.raw.write_text(json.dumps(picks))
        with self.assertRaises(ValueError): self.check()

    def test_zero_interiors(self):
        self.frames[self.state]['buildings'][0]['colliders'][0]['enabled']=False
        picks=json.loads(self.raw.read_text())
        picks['rays']=[r for r in picks['rays'] if '-collider-' not in r['source']]
        self.raw.write_text(json.dumps(picks))
        self.run['interiorCoverage'][self.state]=c.require_interior_coverage(self.frames[self.state],picks)
        with self.assertRaises(ValueError): self.check()


if __name__=='__main__': unittest.main()
