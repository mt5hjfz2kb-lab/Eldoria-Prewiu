"""Fast offline tests for the advanced fixture's strictly anchored pointer adapter."""
import importlib.util
import unittest
from pathlib import Path

spec = importlib.util.spec_from_file_location("advanced_driver", Path(__file__).with_name("run.py"))
driver = importlib.util.module_from_spec(spec)
spec.loader.exec_module(driver)

class RealPointerPatchTests(unittest.TestCase):
    def test_sequence_and_line_endings(self):
        anchor = b"                Need(ExecuteEvents.Execute<IPointerClickHandler>(handler,data,"
        for newline in (b"\n", b"\r\n"):
            with self.subTest(newline=newline):
                sample = b"first-hit guard" + newline + anchor + newline + b"original suffix"
                result = driver.patch_real_pointer(sample)
                self.assertLess(result.index(b"first-hit guard"), result.index(b"ExecuteEvents.Execute<IPointerDownHandler>"))
                self.assertLess(result.index(b"ExecuteEvents.Execute<IPointerDownHandler>"), result.index(b"ExecuteEvents.Execute<IPointerUpHandler>"))
                self.assertLess(result.index(b"ExecuteEvents.Execute<IPointerUpHandler>"), result.index(anchor))
                self.assertEqual(result.count(anchor), 1)
                self.assertNotIn(b".onClick.Invoke(", result)
                self.assertTrue(result.endswith(b"original suffix"))
                if newline == b"\r\n":
                    self.assertNotIn(b"\n", result.replace(newline, b""))
    def test_missing_or_duplicate_anchor_fails_closed(self):
        anchor = b"                Need(ExecuteEvents.Execute<IPointerClickHandler>(handler,data,"
        for sample in (b"missing", anchor + b"\n" + anchor):
            with self.assertRaises(ValueError):
                driver.patch_real_pointer(sample)

if __name__ == "__main__":
    unittest.main()
