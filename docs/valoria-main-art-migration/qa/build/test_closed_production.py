"""No-input accounting on two authenticated endpoints; fixtures never access the Unity player."""
from base64 import b64encode
from copy import deepcopy
from pathlib import Path
from tempfile import TemporaryDirectory
from unittest import TestCase, main
from unittest.mock import patch
import json
from read_closed_save import BASE, PREF, fingerprint, record, replay_interval, verify_elapsed

TICKS = 10_000_000
START = 638800000000000000


def state():
    chapter = dict(EconomyVersion=2, EconomyUtcTicks=START, GranaryLevel=3, StoneworksLevel=0,
                   WoodProductionMicro=0, StoneProductionMicro=0, FoodProductionMicro=0,
                   InvestigationEndsUtcTicks=0, LyraRecruited=True, MeatRespawnUtcTicks=0,
                   BoarRespawnUtcTicks=0, WolfRespawnUtcTicks=0, AshStalkerRespawnUtcTicks=0)
    return dict(SchemaVersion=1, Revision=1398, SawmillLevel=3, Resources=dict(Wood=1242, Stone=1332, Food=100),
                ChapterThree=chapter, March={"Phase":"idle"}, BuildingCompletesUtcTicks=0,
                BastionUpgradeCompletesUtcTicks=0, RecruitmentCompletesUtcTicks=0, CompletedCommandIds=["prior"])


def settled(prev, steps, seconds):
    result = deepcopy(prev)
    result["Revision"] += steps
    result["ChapterThree"]["EconomyUtcTicks"] += seconds*TICKS
    for key,rate in (("Wood",360000),("Food",310000)):
        field = key+"ProductionMicro"
        amount, fraction = divmod(prev["ChapterThree"][field]+min(seconds,48*3600)*rate,1_000_000)
        result["ChapterThree"][field] = fraction
        result["Resources"][key] += amount
    return result


class Feed:
    def __init__(self, rows, clicks):
        self.capture=dict(samples=rows,inputs=dict(game=clicks, launcher=0),errors=[])
    def evaluate(self, script):
        return self.capture
    def wait_for_timeout(self, millis):
        pass


class Production(TestCase):
    def test_coalescence(self):
        first = state()
        last = settled(first,2,1662)
        receipt = replay_interval(first,last)
        self.assertTrue(receipt["coalesced"])
        self.assertEqual((receipt["revision"],receipt["resources"]), (1400, {"Wood":1840,"Stone":1332,"Food":615}))
        self.assertEqual(last["ChapterThree"]["WoodProductionMicro"],320000)

    def test_reject_differences(self):
        for field in ("new-command","rock","wood-fraction","revision","time","unlock","timer"):
            with self.subTest(field=field):
                first=state()
                last=settled(first,2,4)
                if field=="new-command":last["CompletedCommandIds"].append("forbidden")
                if field=="rock":last["Resources"]["Stone"]+=1
                if field=="wood-fraction":last["ChapterThree"]["WoodProductionMicro"]+=1
                if field=="revision":last["Revision"]+=9
                if field=="time":last["ChapterThree"]["EconomyUtcTicks"]=START
                if field=="unlock":last["ChapterThree"]["LyraRecruited"]=False
                if field=="timer":last["RecruitmentCompletesUtcTicks"]=START+400
                with self.assertRaises(ValueError):
                    replay_interval(first,last)

    def test_cap(self):
        first=state()
        self.assertTrue(replay_interval(first,settled(first,1,172801)))
        with self.assertRaises(ValueError):
            replay_interval(first,settled(first,2,172801))

    def exercise_feed(self, rows, clicks=0):
        first=state()
        last=settled(first,6,1664)
        path="/idbfs/example/PlayerPrefs"
        closed=dict(**BASE, db="/idbfs",path=path,saveSha256=fingerprint(first),playerPrefsSha256="a"*64)
        view=dict(revision=last["Revision"],wood=last["Resources"]["Wood"],stone=last["Resources"]["Stone"],
                  objective="b3.complete", utc="2026-11-29T16:30:00Z")
        samples=[]
        for i,(count,delta) in enumerate(rows):
            v=settled(first,count,delta)
            b=b"UnityPrf\0"+PREF.encode()+b"\0"+json.dumps(v).encode()
            samples.append(dict(index=i,body=b64encode(b).decode(),key=path,db="/idbfs"))
        with TemporaryDirectory() as tmp:
            root=Path(tmp)
            private=root/"private"; private.mkdir()
            record(private/"closed-save-proof.json",dict(save=first,public=closed))
            record(root/"closed-save-evidence.json",closed)
            with patch("time.monotonic",side_effect=[0,99,99,99]):
                return verify_elapsed(root,private,Feed(samples,clicks),view,last,
                                      dict(lastObserved={k:v for k,v in view.items() if k!="utc"}))

    def test_actual_revision_pattern(self):
        rows=[(1,1655),(3,1658),(5,1662),(6,1664)]
        got=self.exercise_feed(rows)
        self.assertEqual(got["revisionChain"],[1398,1399,1401,1403,1404])
        self.assertEqual([r["coalesced"] for r in got["transitions"]],[False,True,True,False])

    def test_missing_final_input_and_reordering(self):
        for rows,inputs in [([(1,1655),(3,1658)],0), ([(6,1664)],1),
                            ([(3,1658),(1,1655),(6,1664)],0)]:
            with self.subTest(rows=rows, inputs=inputs), self.assertRaises(ValueError):
                self.exercise_feed(rows,inputs)


if __name__ == "__main__":
    main()
