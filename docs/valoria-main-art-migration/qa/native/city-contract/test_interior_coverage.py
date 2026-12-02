import copy
import unittest
from interior_coverage import GRID, IDS, require_interior_coverage


def fixture():
    f={'buildings':[dict(id=k, target={}, colliders=[], focusSource='no target in scene') for k in IDS]}
    target=f['buildings'][0]
    target.update(target={'path':'hotspot'},focusSource='verified box collider',colliders=[
        {'pose':{'path':'other','active':True},'enabled':True},
        {'pose':{'path':'hotspot','active':True},'enabled':False},
        {'pose':{'path':'hotspot','active':True},'enabled':True}])
    names=GRID|{'bastion-pivot','bastion-collider-1-center'}|{f'bastion-collider-1-{k}' for k in range(8)}|{f'bastion-collider-1-inside-{k}' for k in range(8)}
    picks={'rays':[dict(source=n, id='bastion', inside=True,pixel={'x':1,'y':2},origin={'x':0,'y':0,'z':0},direction={'x':0,'y':0,'z':1}) for n in sorted(names)]}
    return f,picks


class TestCoverage(unittest.TestCase):
    def setUp(self): self.f,self.p=fixture()
    def check(self): return require_interior_coverage(self.f,self.p)
    def test_complete(self): self.assertEqual(self.check(),{'rays':239,'interiorRays':8,'interiorInsideViewport':8})
    def test_missing_inside(self):
        self.p['rays']=[r for r in self.p['rays'] if not r['source'].endswith('inside-7')]
        with self.assertRaises(ValueError): self.check()
    def test_legacy_corner_only(self):
        self.p['rays']=[r for r in self.p['rays'] if '-inside-' not in r['source']]
        with self.assertRaises(ValueError): self.check()
    def test_duplicate(self):
        self.p['rays'].append(copy.deepcopy(self.p['rays'][0]))
        with self.assertRaises(ValueError): self.check()
    def test_index_not_compacted(self):
        for r in self.p['rays']:r['source']=r['source'].replace('collider-1-','collider-0-')
        with self.assertRaises(ValueError): self.check()
    def test_missing_old_corner(self):
        self.p['rays']=[r for r in self.p['rays'] if r['source']!='bastion-collider-1-7']
        with self.assertRaises(ValueError): self.check()
    def test_missing_grid(self):
        self.p['rays']=[r for r in self.p['rays'] if r['source']!='grid-12-16']
        with self.assertRaises(ValueError): self.check()
    def test_invalid_ray(self):
        self.p['rays'][0]['origin']['x']=float('nan')
        with self.assertRaises(ValueError): self.check()
    def test_outside_hit(self):
        self.p['rays'][0]['inside']=False
        with self.assertRaises(ValueError): self.check()
    def test_outside_no_hit_allowed(self):
        r=next(r for r in self.p['rays'] if '-inside-' in r['source']);r.update(inside=False,id='')
        self.assertEqual(self.check()['interiorInsideViewport'],7)
    def test_missing_target(self):
        self.f['buildings'][0]['target']={}
        with self.assertRaises(ValueError): self.check()

if __name__=='__main__': unittest.main()
