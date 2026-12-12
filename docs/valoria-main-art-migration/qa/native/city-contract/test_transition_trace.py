"""Trace parser tests; no Unity or external service required."""
import unittest
from run import native_viewports, transition_trace, entry_proofs


def fixture():
    rows=[]
    for w,h in [(390,844),(844,390)]:
        phases=[(0,('before-resize','resize-observed','rotation-settled'))]
        phases += [(n,('before-close','closed-before-reload','after-reload','reload-settled')) for n in range(1,6)]
        for level,steps in phases:
            for phase in steps:
                sw,sh=((640,480) if w==390 else (390,844)) if phase=='before-resize' else (w,h)
                rows.append(dict(phase=phase,width=w,level=level,frame=len(rows)+1,
                    selected='stoneworks' if w==844 and level==0 else '',
                    version=1,enqueued=1,completed=1,x=43,y=77,z=-97,zoom=32,
                    aspect=sw/sh,screenWidth=sw,screenHeight=sh))
    return rows


def raw(rows):
    return '\n'.join('VALORIA_CITY_TRANSITION '+' '.join(f'{k}={v}' for k,v in x.items()) for x in rows).encode()


class TraceTests(unittest.TestCase):
    def test_actual_backbuffer(self):
        rows = [f"VALORIA_CITY_NATIVE_VIEW requested={size} selected={size} screen={size} display={size} camera={size} stable=3 attempts=4"
                for size in ("390x844", "844x390") * 3]
        raw = "\n".join(rows).encode()
        self.assertEqual(len(native_viewports(raw)), 6)
        for key in ("selected", "screen", "display", "camera"):
            with self.subTest(key=key), self.assertRaises(ValueError):
                native_viewports(raw.replace((key + "=390x844").encode(), (key + "=640x480").encode(), 1))
        for bad in (b"stable=1", b"stable=5"):
            with self.subTest(bad=bad), self.assertRaises(ValueError):
                native_viewports(raw.replace(b"stable=3", bad, 1))
        with self.assertRaises(ValueError):
            native_viewports("\n".join(rows[:5]).encode())
    def test_direct_entry_sequence(self):
        def raw_log(events):return bytes([10]).join(e.encode() for e in events)
        a,b=["VALORIA_CITY_ENTRY_OK viewport="+size for size in ("390x844","844x390")]
        c,d=[row.replace("CITY_ENTRY","BARRACKS_DIRECT_TOUCH")+" frame=99" for row in (a,b)]
        events=[a,b,a,c,b,d]
        self.assertEqual(entry_proofs(raw_log(events)),["390x844","844x390"]*2)
        for bad in (events[:2],events[:-1],events+[d],[a,b,a,b,c,d],[a,b,a,d,b,c]):
            with self.assertRaises(ValueError):
                entry_proofs(raw_log(bad))
    def test_valid(self):
        self.assertEqual(len(transition_trace(raw(fixture()))),46)
    def test_fake(self):
        r=fixture();r[2].update(screenWidth=640,screenHeight=480)
        with self.assertRaisesRegex(ValueError,'Synthetic'):transition_trace(raw(r))
    def test_wrong_start(self):
        r=fixture();r[23].update(screenWidth=640,screenHeight=480)
        with self.assertRaisesRegex(ValueError,'Landscape rotation'):transition_trace(raw(r))
    def test_pending(self):
        r=fixture();r[2]['completed']=0
        with self.assertRaisesRegex(ValueError,'Pending focus'):transition_trace(raw(r))
    def test_missing(self):
        with self.assertRaisesRegex(ValueError,'Missing'):transition_trace(raw(fixture()[:-1]))
    def test_selected(self):
        r=fixture();r[23]['selected']=''
        with self.assertRaisesRegex(ValueError,'Selected Bastion'):transition_trace(raw(r))
    def test_duplicate(self):
        r=fixture();r.append(r[0].copy())
        with self.assertRaisesRegex(ValueError,'Duplicate'):transition_trace(raw(r))
    def test_old_selection(self):
        r=fixture();r[4]['selected']='bastion'
        with self.assertRaisesRegex(ValueError,'Old selection'):transition_trace(raw(r))
    def test_nonfinite(self):
        r=fixture();r[2]['zoom']='nan'
        with self.assertRaisesRegex(ValueError,'Nonfinite'):transition_trace(raw(r))


if __name__=='__main__':unittest.main(verbosity=2)
