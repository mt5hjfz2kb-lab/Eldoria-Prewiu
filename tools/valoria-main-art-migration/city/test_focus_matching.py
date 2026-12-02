import unittest
from compare_focus import equal,match_focus_points


def p(x,y=0,z=0):return dict(x=x,y=y,z=z)


class FocusMatching(unittest.TestCase):
    def test_float_sort_swap(self):
        a=[p(0,0),p(.000001,10)]
        b=[p(.000002,0),p(-.000001,10)]
        order=lambda x:(x['x'],x['y'],x['z'])
        with self.assertRaises(ValueError):equal(sorted(a,key=order),sorted(b,key=order),'old',1e-5)
        self.assertEqual(match_focus_points(a,b,'new'),[(0,0),(1,1)])

    def test_permutation(self):
        a=[p(1,2,3),p(4,5,6)]
        self.assertEqual(match_focus_points(a,a[::-1],'p'),[(0,1),(1,0)])

    def test_augmenting_path(self):
        a=[p(0),p(1.5e-5),p(3e-5)]
        b=[p(.75e-5),p(-.75e-5),p(2.25e-5)]
        self.assertEqual(len(match_focus_points(a,b,'p')),3)

    def test_no_reuse_of_duplicate(self):
        with self.assertRaises(ValueError):match_focus_points([p(0),p(0),p(1)],[p(0),p(1),p(1)],'p')

    def test_duplicate_multiset(self):
        self.assertEqual(len(match_focus_points([p(0),p(0)],[p(0),p(0)],'p')),2)

    def test_missing_point(self):
        with self.assertRaises(ValueError):match_focus_points([p(1)],[],'p')

    def test_same_per_axis_tolerance(self):
        self.assertEqual(match_focus_points([p(0)],[p(1e-5,1e-5,1e-5)],'p'),[(0,0)])
        for b in (p(1.01e-5),p(0,1.01e-5),p(0,0,-1.01e-5)):
            with self.assertRaises(ValueError):match_focus_points([p(0)],[b],'p')

    def test_invalid_point(self):
        for b in (p(float('nan')),p(float('inf')),p(True),{'x':0,'y':0},{'x':0,'y':0,'z':0,'w':0}):
            with self.assertRaises(ValueError):match_focus_points([p(0)],[b],'p')

    def test_empty(self):
        self.assertEqual(match_focus_points([],[],'p'),[])

if __name__=='__main__':unittest.main()
