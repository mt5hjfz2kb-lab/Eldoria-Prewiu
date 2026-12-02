import copy
import unittest
from narrative_quiet import narrative_quiet_trace, compare_narrative


def fixture():
    rows, samples = [], {}
    frame = 10
    for width in (390, 844):
        height = 844 if width == 390 else 390
        for level in range(1, 6):
            for state in ("reload", "overview", "bastion", "sawmill", "barracks", "granary", "stoneworks"):
                key = f"width={width} level={level} state={state}"
                selected = "" if state in ("reload", "overview") else state
                actions = int(level == 4 and state == "barracks")
                if actions:
                    rows.append(f"VALORIA_CITY_NARRATIVE_ACTION {key} frame={frame} action=1 speaker64=QWxkcmlj")
                    frame += 1
                rows.append(f"VALORIA_CITY_QUIET {key} frame={frame} selected={selected} actions={actions} quietFrames=3 seen=start,secured")
                if state != "reload":
                    samples[f"real-unity-contract-{level}-{state}-{width}x{height}"] = {"frame": frame+1,"selected": selected}
                frame += 3
    return "\n".join(rows), samples


class QuietTest(unittest.TestCase):
    def setUp(self):
        self.log, self.samples = fixture()

    def test_complete(self):
        result = narrative_quiet_trace(self.log,self.samples)
        self.assertEqual(len(result),70)
        self.assertEqual(result['390/4/barracks']['actions'][0]['speaker'], 'Aldric')
        self.assertEqual(compare_narrative(result,result)['observations'],70)

    def test_missing(self):
        with self.assertRaises(ValueError): narrative_quiet_trace('\n'.join(self.log.splitlines()[1:]),self.samples)

    def test_duplicate(self):
        with self.assertRaises(ValueError): narrative_quiet_trace(self.log+'\n'+self.log.splitlines()[-1],self.samples)

    def test_lost_selection(self):
        self.samples['real-unity-contract-4-barracks-390x844']['selected']=''
        with self.assertRaises(ValueError): narrative_quiet_trace(self.log,self.samples)

    def test_old_screenshot(self):
        self.samples['real-unity-contract-4-barracks-390x844']['frame']=1
        with self.assertRaises(ValueError): narrative_quiet_trace(self.log,self.samples)

    def test_click_evidence(self):
        with self.assertRaises(ValueError): narrative_quiet_trace(self.log.replace('action=1 speaker64=', 'action=2 speaker64=',1),self.samples)
        with self.assertRaises(ValueError): narrative_quiet_trace(self.log.replace('speaker64=QWxkcmlj','speaker64=!',1),self.samples)

    def test_quiet(self):
        with self.assertRaises(ValueError): narrative_quiet_trace(self.log.replace('quietFrames=3','quietFrames=2',1),self.samples)

    def test_story_regression(self):
        result=narrative_quiet_trace(self.log,self.samples)
        changed=copy.deepcopy(result)
        changed['390/4/barracks']['seen'].append('new-story')
        with self.assertRaises(ValueError): compare_narrative(result,changed)


if __name__ == '__main__': unittest.main()
