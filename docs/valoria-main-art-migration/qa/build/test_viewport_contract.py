import struct
import unittest
from viewport_contract import Settlement, identity, pose, check_viewport


def frame():
    return dict(ready=True, inWorld=False, narrative=False, bastion=1, sawmill=0, selected="sawmill",
                clock="SystemClock", timeScale=1, objective="b1.build", width=390, height=844,
                camera=dict(x=1.0, y=2.0, z=3.0, zoom=20.0))


class Contract(unittest.TestCase):
    def setUp(self):
        self.f = frame()
        self.s = dict(PlayerId="qa-id", PlayerName="Valoria QA")
        self.a = Settlement(identity(self.f, self.s), (390, 844), 0)

    def test_requires_fresh_frames(self):
        self.assertFalse(self.a.observe(self.f, self.s, 1))
        self.assertFalse(self.a.observe(self.f, self.s, 1))
        self.assertFalse(self.a.observe(self.f, self.s, 2))
        self.assertTrue(self.a.observe(self.f, self.s, 3))
        self.assertTrue(self.a.observe(self.f, self.s, 3))

    def test_resize_not_yet_applied(self):
        self.f['width'] = 640
        for i in range(1, 5): self.assertFalse(self.a.observe(self.f, self.s, i))
        self.f['width'] = 390
        for i in (5, 6): self.assertFalse(self.a.observe(self.f, self.s, i))
        self.assertTrue(self.a.observe(self.f, self.s, 7))

    def test_motion_resets_stability(self):
        self.assertFalse(self.a.observe(self.f, self.s, 1))
        self.f['camera']['x'] += 10
        for i in (2, 3): self.assertFalse(self.a.observe(self.f, self.s, i))
        self.assertTrue(self.a.observe(self.f, self.s, 4))

    def test_lost_selection_fails(self):
        self.f['selected'] = ''
        with self.assertRaises(ValueError): self.a.observe(self.f, self.s, 1)

    def test_changed_player_fails(self):
        self.s['PlayerId'] = 'another'
        with self.assertRaises(ValueError): self.a.observe(self.f, self.s, 1)

    def test_nonfinite_camera_fails(self):
        self.f['camera']['x'] = float('nan')
        with self.assertRaises(ValueError): pose(self.f)

    def test_real_viewport_and_png_header(self):
        o = dict(innerWidth=390,innerHeight=844,canvasWidth=390,canvasHeight=844,dpr=1)
        png = b'\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR'+struct.pack('>II',390,844)+b'\0'*9
        check_viewport(o, (390,844), png)
        with self.assertRaises(ValueError): check_viewport(o, (390,844), png[:16]+struct.pack('>II',640,480)+png[24:])
        o['canvasWidth']=640
        with self.assertRaises(ValueError): check_viewport(o, (390,844), png)

if __name__ == '__main__': unittest.main()
