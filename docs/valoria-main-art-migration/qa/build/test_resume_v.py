"""Offline checks for collider projection and V evidence continuity, never gameplay PASS."""
from unittest import TestCase, main
from journey_route import project_stoneworks, project, Route
from resume_v import verify_archive, RUN_V, check_closed_v
from resume_receipts import authenticated_archive
from pathlib import Path
import os

class Selection(TestCase):
    def frame(self):
        return dict(inWorld=False,bastion=5,width=390,height=844,hotspots=[],
            camera=dict(x=8,y=17,z=-19,zoom=24),selected='',narrative=False,revision=1)
    def test_center_above_ground(self):
        f=self.frame();x,y=project(f,'stoneworks');cx,cy=project_stoneworks(f)
        self.assertAlmostEqual(cx,x,places=5);self.assertAlmostEqual(y-cy,3*.8439598679542542*844/48)
    def test_distinct_points_and_tier_guard(self):
        f=self.frame();self.assertEqual(len(set(project_stoneworks(f,i) for i in range(5))),5)
        f['bastion']=4
        with self.assertRaises(ValueError):project_stoneworks(f)
    def test_archive_if_supplied(self):
        archive=os.environ.get('VALORIA_V_TEST_ARCHIVE')
        if not archive:self.skipTest('Exact external archive not supplied')
        with authenticated_archive(Path(archive),RUN_V) as z:
            last, rows, files=verify_archive(z)
            self.assertEqual((last['bastion'],last['revision'],len(rows),len(files)),(5,2392,25,48))

if __name__=='__main__':main()
