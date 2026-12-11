"""Fail-closed source checks for the native advanced fixture's pointer contract.

The candidate must own the complete gesture in C#. The pinned historical
Main fixture may receive the identical gesture at disposable staging only.
These checks guard the source contract; Unity still verifies actual commands.
"""
from pathlib import Path
import unittest
from run import ensure_pointer_contract, LEGACY_POINTER, COMPLETE_POINTER

ROOT = Path(__file__).resolve().parents[5]
SOURCE = ROOT / "Unity/Assets/Eldoria/BreachWatch/Editor/BreachWatchDestinationNativeEvidence.cs"
START = "static void ClickActualMailControl("
END = "static Screen Capture("
ANCHORS = (
    "system.RaycastAll(data,hits);",
    "Need(hits.Count>0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(",
    "hits[0].gameObject)==button.gameObject,",
    "data.pointerPressRaycast=hits[0];",
    "data.eligibleForClick=true;",
    "Need(ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)==handler &&",
    "ExecuteEvents.GetEventHandler<IPointerUpHandler>(hits[0].gameObject)==handler,",
    "ExecuteEvents.Execute<IPointerDownHandler>(handler,data,ExecuteEvents.pointerDownHandler)",
    "ExecuteEvents.Execute<IPointerUpHandler>(handler,data,ExecuteEvents.pointerUpHandler)",
    '"Actual pointer target disappeared before click: "',
    "ExecuteEvents.Execute<IPointerClickHandler>(handler,data,",
    "ExecuteEvents.pointerClickHandler)",
)


def verify(source):
    if source.count(START) != 1 or source.count(END) != 1:
        raise ValueError("Missing or ambiguous native pointer fixture boundary")
    start, end = source.index(START), source.index(END)
    if end <= start:
        raise ValueError("Native pointer fixture boundaries are reversed")
    method = source[start:end]
    if ".onClick.Invoke(" in method:
        raise ValueError("Native pointer contract must not invoke a button directly")
    positions = []
    for anchor in ANCHORS:
        if method.count(anchor) != 1:
            raise ValueError("Missing or ambiguous pointer contract: " + anchor)
        positions.append(method.index(anchor))
    if positions != sorted(positions):
        raise ValueError("Native first hit, ownership and Down-Up-Click must remain ordered")


class RealPointerContractTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.source = SOURCE.read_text(encoding="utf-8-sig")

    def test_native_sequence_and_line_endings(self):
        for newline in ("\n", "\r\n"):
            with self.subTest(newline=newline):
                verify(self.source.replace("\n", newline))

    def test_historical_main_gets_the_identical_gesture_only(self):
        for newline in (b"\n", b"\r\n"):
            with self.subTest(newline=newline):
                full = self.source.encode().replace(b"\n", newline)
                old = LEGACY_POINTER.replace(b"\n", newline)
                current = COMPLETE_POINTER.replace(b"\n", newline)
                self.assertEqual(full.count(current), 1)
                legacy = full.replace(current, old)
                with self.assertRaises(ValueError):
                    verify(legacy.decode())
                repaired = ensure_pointer_contract(legacy, "main")
                self.assertEqual(repaired, full)
                verify(repaired.decode())
                self.assertEqual(ensure_pointer_contract(full, "integration"), full)
                self.assertEqual(ensure_pointer_contract(full, "main"), full)
                with self.assertRaises(ValueError):
                    ensure_pointer_contract(legacy, "integration")
                with self.assertRaises(ValueError):
                    ensure_pointer_contract(legacy, None)
                with self.assertRaises(ValueError):
                    ensure_pointer_contract(legacy.replace(old, old + old), "main")
                with self.assertRaises(ValueError):
                    ensure_pointer_contract(legacy.replace(old, old + b"IPointerDownHandler>"), "main")
                with self.assertRaises(ValueError):
                    ensure_pointer_contract(legacy.replace(old, old + b".onClick.Invoke("), "main")

    def test_missing_and_duplicate_anchors_fail_closed(self):
        for anchor in (START, END, *ANCHORS):
            with self.subTest(anchor=anchor):
                with self.assertRaises(ValueError):
                    verify(self.source.replace(anchor, "", 1))
                with self.assertRaises(ValueError):
                    verify(self.source.replace(anchor, anchor + anchor, 1))

    def test_reversed_gesture_and_direct_invocation_fail_closed(self):
        down, up = ANCHORS[7:9]
        with self.assertRaises(ValueError):
            verify(self.source.replace(down, "__DOWN__", 1).replace(up, down, 1).replace("__DOWN__", up, 1))
        with self.assertRaises(ValueError):
            verify(self.source.replace(ANCHORS[10], "button.onClick.Invoke(); " + ANCHORS[10], 1))


if __name__ == "__main__":
    unittest.main()
