import os
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch
from types import SimpleNamespace
import android_runtime as driver


class TemporarySdkTests(unittest.TestCase):
    def setUp(self):
        scope=tempfile.TemporaryDirectory()
        self.addCleanup(scope.cleanup)
        self.temp=Path(scope.name)
        self.unity=self.temp/"editor/Unity.exe"
        self.sdk=self.unity.parent/"Data/PlaybackEngines/AndroidPlayer/SDK"
        self.manager=self.sdk/"cmdline-tools/latest/bin"/("sdkmanager.bat" if os.name=="nt" else "sdkmanager")
        self.manager.parent.mkdir(parents=True)
        self.manager.touch()
        self.license=self.sdk/"licenses/android-sdk-license"
        self.license.parent.mkdir()
        self.license.write_text("test-only")
        self.output=self.temp/"test"
        self.output.mkdir()
        disk=patch("shutil.disk_usage",return_value=SimpleNamespace(free=20*1024**3))
        self.addCleanup(disk.stop)
        self.disk=disk.start()
        cpu=patch.object(driver.platform,"machine",return_value="AMD64")
        self.addCleanup(cpu.stop)
        cpu.start()

    def install(self):
        return driver.temporary_sdk(self.unity,self.output,{})

    @patch.object(driver,"run")
    def test_no_new_license(self,run):
        self.license.unlink()
        with self.assertRaises(driver.Unavailable):self.install()
        run.assert_not_called()

    @patch.object(driver,"run")
    def test_no_disk(self,run):
        self.disk.return_value.free=0
        with self.assertRaises(driver.Unavailable):self.install()
        run.assert_not_called()

    @patch.object(driver,"run")
    def test_no_image_despite_success_exit(self,run):
        run.return_value.returncode=0
        with self.assertRaises(driver.Unavailable):self.install()

    @patch.object(driver,"run")
    def test_installs_only_to_disposable_sdk(self,run):
        def simulate(args,env,**kw):
            self.assertEqual(args[0],self.manager)
            root=self.output/"sdk"
            self.assertEqual(env["ANDROID_HOME"],str(root))
            self.assertIn("--sdk_root="+str(root),args)
            self.assertNotIn("--licenses",args)
            image=root/"system-images/android-34/google_apis/x86_64/system.img"
            image.parent.mkdir(parents=True)
            image.touch()
            return SimpleNamespace(returncode=0)
        run.side_effect=simulate
        self.assertEqual(self.install(),self.output/"sdk")
        self.assertFalse((self.sdk/"system-images").exists())
        self.assertEqual(self.license.read_text(),"test-only")

    @patch.object(driver,"inspect",return_value=({"emulator":None,"aapt":None},[]))
    def test_missing_runtime_cannot_pass_smoke(self,inspect):
        a=SimpleNamespace(mode="smoke",unity=self.unity,output=self.output)
        report={"status":"PENDING"}
        self.assertEqual(driver.check_runtime(a,report,self.output),1)
        self.assertEqual(report["status"],"ANDROID_RUNTIME_UNAVAILABLE")
