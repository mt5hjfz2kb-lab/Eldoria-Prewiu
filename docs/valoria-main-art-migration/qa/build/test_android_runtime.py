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
        env=patch.dict(os.environ,ANDROID_HOME="",ANDROID_SDK_ROOT="",LOCALAPPDATA="")
        env.start()
        self.addCleanup(env.stop)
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
    def test_configured_studio_sdk_without_modifying_it(self,run):
        studio=self.temp/"Android/Sdk"
        (studio/"licenses").mkdir(parents=True)
        other=studio/"licenses/android-sdk-license"
        self.license.rename(other)
        with patch.dict(os.environ,ANDROID_HOME=str(studio)):
            run.return_value.returncode=1
            with self.assertRaises(driver.Unavailable):self.install()
        run.assert_called_once()
        self.assertEqual((self.output/"sdk/licenses/android-sdk-license").read_bytes(),other.read_bytes())
        self.assertFalse(self.license.exists())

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


class RotationTests(unittest.TestCase):
    def setUp(self):
        scope=tempfile.TemporaryDirectory()
        self.addCleanup(scope.cleanup)
        self.out=Path(scope.name)
        self.commands=[]
        self.rotation=0
        self.shown=True
        self.focus=driver.PACKAGE
        self.pid="45"

    def shell(self,*args):
        self.commands.append(args)
        if args[0]=="pidof":return self.pid
        if args==("dumpsys","window"):return "mCurrentFocus=Window{u0 "+self.focus+"/activity}"
        if args==("dumpsys","input_method"):return "mInputShown="+str(self.shown).lower()
        if args[0]=="wm":self.rotation=int(args[-1])
        if args[:2]==("input","keyevent"):self.shown=False
        if args[:2]==("input","tap"):self.shown=True
        return ""

    def frame(self):
        dims=(2340,1080) if self.rotation else (1080,2340)
        return bytes(16)+driver.struct.pack(">II",*dims)

    @patch.object(driver.time,"sleep")
    def test_roundtrip(self,sleep):
        result=driver.rotation_probe(self.shell,lambda:None,self.frame,"45",self.out)
        self.assertEqual(result["landscape"]["size"],[2340,1080])
        self.assertEqual(result["portrait"]["size"],[1080,2340])
        self.assertTrue(result["tap"]["keyboardShown"])
        self.assertEqual([x[1] for x in self.commands if x[0]=="input"],["keyevent","tap"])

    def test_no_input_if_other_app(self):
        self.focus="other"
        with self.assertRaises(ValueError):driver.rotation_probe(self.shell,lambda:None,self.frame,"45",self.out)
        self.assertFalse(any(x[0] in ("wm","input") for x in self.commands))

    def test_no_input_after_restart(self):
        self.pid="46"
        with self.assertRaises(ValueError):driver.rotation_probe(self.shell,lambda:None,self.frame,"45",self.out)
        self.assertFalse(any(x[0] in ("wm","input") for x in self.commands))

    @patch.object(driver.time,"sleep")
    def test_unchanged_dimensions_rejected(self,sleep):
        frozen=self.frame()
        with self.assertRaises(ValueError):driver.rotation_probe(self.shell,lambda:None,lambda:frozen,"45",self.out)
        self.assertFalse(any(x[0]=="input" for x in self.commands))
