"""Run a private signed APK on a freshly created local offline emulator, never on attached devices."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import re
import shlex
import socket
import struct
import subprocess
import sys
import tempfile
import time
import uuid

PACKAGE="com.eldoria.valoria.v5test"
SIGNER="f479ca92ccfa256a991936b23d0153ffad247b352a8a5ed569457db8274443d8"


class Unavailable(RuntimeError):
    pass


def require(ok,reason):
    if not ok:raise ValueError(reason)


def sha(path):
    with path.open("rb") as file:return hashlib.file_digest(file,"sha256").hexdigest()


def read(path):return json.loads(path.read_text(encoding="utf-8-sig"))


def run(command,env=None,timeout=120,strict=True):
    result=subprocess.run(list(map(str,command)),stdin=subprocess.DEVNULL,capture_output=True,
                          timeout=timeout,env=env,text=True,encoding="utf-8",errors="replace")
    if strict and result.returncode:raise RuntimeError(f"{Path(str(command[0])).name} failed: "+(result.stderr or result.stdout)[-1000:])
    return result


def sdk_roots(unity,extra=None):
    roots=[unity.parent/"Data/PlaybackEngines/AndroidPlayer/SDK"]
    roots.extend(Path(os.environ[k]) for k in ("ANDROID_HOME","ANDROID_SDK_ROOT") if os.environ.get(k))
    if os.environ.get("LOCALAPPDATA"):roots.append(Path(os.environ["LOCALAPPDATA"])/"Android/Sdk")
    if extra:roots.insert(0,extra)
    return list(dict.fromkeys(p.resolve() for p in roots if p.is_dir()))


def inspect(unity,extra=None):
    roots=sdk_roots(unity,extra)
    exe=".exe" if os.name=="nt" else ""
    def first(pattern):
        return next((p for root in roots for p in sorted(root.glob(pattern),reverse=True) if p.is_file()),None)
    tools={k:first(pattern) for k,pattern in (("adb","platform-tools/adb"+exe),("emulator","emulator/emulator"+exe),
                                               ("aapt","build-tools/*/aapt"+exe))}
    images=[]
    for root in roots:
        for prop in sorted(root.glob("system-images/*/*/*/source.properties")):
            p=prop.parent
            entry=dict(line.split("=",1) for line in prop.read_text(errors="replace").splitlines() if "=" in line)
            api=entry.get("AndroidVersion.ApiLevel","");abi=entry.get("SystemImage.Abi",p.name)
            tag=entry.get("SystemImage.TagId",p.parent.name)
            if api.isdigit() and (p/"system.img").is_file():
                images.append(dict(path=str(p),root=str(root),api=int(api),abi=abi,tag=tag,
                                   propertiesSha256=sha(prop)))
    return tools,images


def free_port():
    with socket.socket() as sock:
        sock.bind(("127.0.0.1",0));return sock.getsockname()[1]


def port_pair():
    for port in range(5554,5682,2):
        try:
            with socket.socket() as a,socket.socket() as b:
                a.bind(("127.0.0.1",port));b.bind(("127.0.0.1",port+1));return port
        except OSError:continue
    raise Unavailable("No free local emulator port pair")


def package_metadata(root,source,aapt):
    m=read(root/"manifest.json");receipt=read(root/"android-build.json");apk=root/"player.apk"
    require(re.fullmatch("[0-9a-f]{40}",source) and (m["source"],m["target"],m["status"],m["verifiedCertificateSha256"])==
        (source,"Android","PRIVATE_PACKAGE_VERIFIED",SIGNER),"Missing matching signed private build")
    digest=sha(apk)
    require(m["files"]==[{"name":"player.apk","sha256":digest,"bytes":apk.stat().st_size}] and
            receipt["source_sha"]==source and receipt["apk_sha256"]==digest and sha(root/"android-build.json")==m["receiptSha256"],
            "APK bytes or builder receipt differ")
    badging=run([aapt,"dump","badging",apk]).stdout
    name=re.search(r"^package: name='([^']+)'",badging,re.M)
    activity=re.search(r"^launchable-activity: name='([\w.$]+)'",badging,re.M)
    minimum=re.search(r"^sdkVersion:'(\d+)'",badging,re.M)
    require(name and name[1]==PACKAGE and activity and minimum,"Unrecognized package, activity or Android requirement")
    return apk,dict(sha256=digest,signer=SIGNER,activity=activity[1],minSdk=int(minimum[1]))


def create_private_avd(tmp,name,image):
    # AVD search paths and disk images are entirely inside the newly allocated temp root.
    prefs=tmp/"android-user";avds=prefs/"avd";content=avds/(name+".avd")
    content.mkdir(parents=True)
    rel=Path(image["path"]).relative_to(image["root"]).as_posix()+"/"
    (avds/(name+".ini")).write_text("avd.ini.encoding=UTF-8\npath="+str(content.resolve())+
            "\ntarget=android-"+str(image["api"])+"\n",encoding="utf-8")
    ini={"AvdId":name,"avd.ini.displayname":name,"abi.type":image["abi"],"hw.cpu.arch":"arm64" if image["abi"]=="arm64-v8a" else image["abi"],
         "hw.cpu.ncore":"2","hw.ramSize":"8192","hw.gpu.enabled":"yes","hw.gpu.mode":"auto",
         "hw.lcd.width":"540","hw.lcd.height":"1170","hw.lcd.density":"210",
         "disk.dataPartition.size":"4G","image.sysdir.1":rel,"tag.id":image["tag"],
         "PlayStore.enabled":"false","showDeviceFrame":"no"}
    (content/"config.ini").write_text("".join(k+"="+v+"\n" for k,v in ini.items()),encoding="utf-8")
    return prefs,avds


def rotation_probe(shell,owned,grab,pid,out,client):
    """Exercise rotation on this disposable AVD only. Preserve the PNGs for visual review."""
    result={}
    def foreground():
        owned()
        require(shell("pidof",PACKAGE,strict=False)==pid,"Player restarted while rotating")
        require(any(PACKAGE in line and "mCurrentFocus" in line for line in
                    shell("dumpsys","window").splitlines()),"Player lost input focus")
    for rotation,label in ((1,"landscape"),(0,"portrait")):
        foreground()
        shell("wm","user-rotation","free")
        shell("settings","put","system","accelerometer_rotation","1")
        gravity="9.81:0:0" if rotation else "0:9.81:0"
        client("emu","sensor","set","acceleration",gravity)
        print("Sensor",client("emu","sensor","get","acceleration").stdout.strip(),flush=True)
        for _ in range(12):
            time.sleep(2)
            owned()
            png=grab()
            width,height=struct.unpack(">II",png[16:24])
            if (width>height if rotation else height>width):break
        else:
            print("Display", [l for l in shell("dumpsys","window","displays").splitlines() if "Rotation" in l or "Orientation" in l][:12],flush=True)
            raise ValueError("No Android "+label+" frame")
        foreground()
        (out/(label+".png")).write_bytes(png)
        result[label]=dict(size=[width,height],sha256=hashlib.sha256(png).hexdigest())
    # A fresh prompt may open the IME itself. Close only that keyboard before
    # tapping the authentic name field. Never send text, accept or submit.
    def keyboard():
        return bool(re.search(r"\b(?:mInputShown|inputShown)=true\b",shell("dumpsys","input_method")))
    if keyboard():
        foreground()
        shell("input","keyevent","KEYCODE_BACK")
        time.sleep(2)
    foreground()
    require(not keyboard(),"Cannot distinguish an already open keyboard from a tap")
    x,y=width//2,round(height*547/844)
    shell("input","tap",str(x),str(y))
    for _ in range(10):
        time.sleep(1)
        if keyboard():break
    foreground()
    print("IME", [l for l in shell("dumpsys","input_method").splitlines() if "inputshown" in l.lower() or "showrequested" in l.lower()][:5],flush=True)
    frame=grab()
    (out/"field-tap.png").write_bytes(frame)
    result["tap"]=dict(pixel=[x,y],keyboardShown=keyboard(),sha256=hashlib.sha256(frame).hexdigest())
    return result


def exercise(tools,image,apk,meta,out,attempt):
    with tempfile.TemporaryDirectory(prefix="valoria201-avd-") as scratch:
        tmp=Path(scratch);name="valoria201_"+uuid.uuid4().hex[:16];prefs,avds=create_private_avd(tmp,name,image)
        port=port_pair();server=free_port();serial="emulator-"+str(port)
        env=dict(os.environ,ANDROID_HOME=image["root"],ANDROID_SDK_ROOT=image["root"],ANDROID_USER_HOME=str(prefs),
                 ANDROID_EMULATOR_HOME=str(prefs),ANDROID_AVD_HOME=str(avds),ANDROID_PREFS_ROOT=str(tmp),
                 ANDROID_ADB_SERVER_PORT=str(server),ADB_MDNS_AUTO_CONNECT="0",ADB_LOCAL_TRANSPORT_MAX_PORT="1")
        for k in ("ADB_SERVER_SOCKET","ANDROID_SERIAL","ADB_VENDOR_KEYS"):env.pop(k,None)
        def client(*cmd,**kw):
            if daemon.poll() is not None:raise Unavailable("Private USB-filtered ADB server exited")
            return run([tools["adb"],"-H","127.0.0.1","-P",server,"-s",serial,*cmd],env,**kw)
        def shell(*cmd,**kw):return client("shell",*cmd,**kw).stdout.strip()
        def owned():
            if emu.poll() is not None:raise Unavailable("Own emulator process exited")
            found=client("emu","avd","name",strict=False,timeout=6)
            if name not in found.stdout.splitlines():raise Unavailable("Cannot verify private emulator AVD name")
            require(shell("getprop","ro.kernel.qemu")=="1" or shell("getprop","ro.boot.qemu")=="1","Target is not an emulator")
        # No USB transport will match this unique synthetic serial. Neither server uses port 5037.
        cmd=[tools["adb"],"--one-device","NO_USB_"+name,"-L","tcp:"+str(server),"server","nodaemon"]
        with (out/"adb-private.log").open("wb") as log:
            daemon=subprocess.Popen(cmd,env=env,stdin=subprocess.DEVNULL,stdout=log,stderr=subprocess.STDOUT)
            try:
                for _ in range(50):
                    if daemon.poll() is not None:raise Unavailable("Private ADB startup failed; see adb-private.log")
                    try:
                        with socket.create_connection(("127.0.0.1",server),.2):break
                    except OSError:time.sleep(.15)
                else:raise Unavailable("Private ADB server did not start")
                accel=run([tools["emulator"],"-accel-check"],env,strict=False)
                software=accel.returncode!=0 or "not installed" in accel.stdout.lower()
                attempt["cpuMode"]="software" if software else "auto"
                flags=[tools["emulator"],"-avd",name,"-ports",f"{port},{port+1}","-no-snapshot","-no-window","-no-audio","-no-boot-anim","-no-metrics"]
                if sys.platform=="linux":flags.extend(["-memory","8192","-gpu","lavapipe","-no-snapshot-save"])
                if software:
                    env["ANDROID_I_WANT_MY_TCG"]="yes"
                    flags.extend(["-accel","off","-gpu","host"])
                with (tmp/"emulator.log").open("wb") as emulog:
                    emu=subprocess.Popen(flags,env=env,stdin=subprocess.DEVNULL,stdout=emulog,stderr=subprocess.STDOUT)
                    try:
                        deadline=time.monotonic()+(1800 if software else 420)
                        # ADB's host:emulator service takes the odd ADB port.
                        # Notify only our dedicated server, never the default endpoint.
                        next_notify=0
                        while time.monotonic()<deadline:
                            if time.monotonic()>next_notify:
                                next_notify=time.monotonic()+15
                                listed=run([tools["adb"],"-H","127.0.0.1","-P",server,"devices"],env,strict=False)
                                if serial not in listed.stdout:
                                    with socket.create_connection(("127.0.0.1",server),3) as sock:
                                        msg=f"host:emulator:{port+1}".encode()
                                        sock.sendall(f"{len(msg):04x}".encode()+msg)
                                else:attempt["adbSerialObserved"]=True
                            if emu.poll() is not None:raise Unavailable("Private AVD failed to boot. Inspect emulator.log.")
                            try:
                                if shell("getprop","sys.boot_completed",strict=False,timeout=15)=="1":break
                            except subprocess.TimeoutExpired:
                                pass
                            time.sleep(4 if software else 1)
                        else:raise Unavailable("Guest did not finish booting before deadline")
                        owned()
                        abis=shell("getprop","ro.product.cpu.abilist").split(",")
                        attempt.update(guestABIs=abis,guestSdk=shell("getprop","ro.build.version.sdk"),
                                       fingerprint=shell("getprop","ro.build.fingerprint"))
                        if "arm64-v8a" not in abis:raise Unavailable("Booted image cannot run the exact ARM64-only player")
                        # Use a debuggable system image. Deny guest IPv4 and IPv6 before package installation.
                        if shell("id","-u")!="0":
                            client("root",strict=False)
                            for _ in range(25):
                                if shell("id","-u",strict=False)=="0":break
                                time.sleep(1)
                        if shell("id","-u",strict=False)!="0":raise Unavailable("Private guest cannot enforce network isolation")
                        owned()
                        for firewall in ("iptables","ip6tables"):
                            rule=["OUTPUT","!","-o","lo","-j","REJECT"]
                            if client("shell",firewall,"-I",*rule,strict=False).returncode or client("shell",firewall,"-C",*rule,strict=False).returncode:
                                raise Unavailable("Private guest offline firewall unavailable: "+firewall)
                        attempt["guestNetwork"]="Verified IPv4/IPv6 OUTPUT reject except loopback"
                        installed=shell("pm","list","packages","--user","0").splitlines()
                        require("package:android" in installed and "package:"+PACKAGE not in installed,"Guest package list invalid or app already installed")
                        owned()
                        result=client("install","--no-streaming",apk,timeout=240)
                        require("Success" in result.stdout,"Private install not confirmed")
                        remote=shell("pm","path",PACKAGE)
                        require(remote.startswith("package:/data/app/") and len(remote.splitlines())==1,"Unexpected installed APK path")
                        path=remote.removeprefix("package:")
                        installed_hash=shell("sha256sum",path).split()[0]
                        require(installed_hash.lower()==meta["sha256"],"Installed APK hash differs")
                        attempt["installedSha256"]=installed_hash
                        attempt["memory"]=shell("head","-2","/proc/meminfo")
                        print("Guest RAM",attempt["memory"],flush=True)
                        print("ABI",shell("dumpsys","package",PACKAGE,"|","grep","primaryCpuAbi",strict=False),flush=True)
                        import threading
                        def observe():
                            for i in range(48):
                                if emu.poll() is not None:return
                                try:
                                    status=client("shell","pidof",PACKAGE,strict=False,timeout=7)
                                    print("Live guest",i,status.returncode,status.stdout.strip(),status.stderr[:90],Path("/proc/meminfo").read_text().splitlines()[2],flush=True)
                                except Exception as exc:print("Live error",type(exc).__name__,Path("/proc/meminfo").read_text().splitlines()[2],flush=True)
                                time.sleep(6)
                        threading.Thread(target=observe,daemon=True).start()
                        trace=subprocess.Popen([str(tools["adb"]),"-H","127.0.0.1","-P",str(server),"-s",serial,"logcat","-T","1","Unity:I","libc:F","DEBUG:F","AndroidRuntime:E","lmkd:I","*:S"],env=env,stdout=subprocess.PIPE,stderr=subprocess.STDOUT,text=True,errors="replace")
                        def log():
                            for line in trace.stdout:
                                if re.search("Unity|F libc|F DEBUG|lmkd|AndroidRuntime",line):
                                    print("Tracker",line[:195].strip(),flush=True)
                        threading.Thread(target=log,daemon=True).start()
                        for phase in ("cold","relaunch"):
                            owned()
                            if phase=="relaunch":shell("am","force-stop",PACKAGE)
                            stamp=time.monotonic()
                            start=shell("am","start","-W","-n",PACKAGE+"/"+meta["activity"],timeout=90)
                            require("Status: ok" in start and "Error:" not in start,"Android activity failed to start: "+start)
                            phase_result={"activityStart":start,"activityWaitMs":round((time.monotonic()-stamp)*1000)}
                            attempt[phase]=phase_result
                            pid=shell("pidof",PACKAGE,strict=False).strip()
                            require(pid.isdigit(),"Player process missing after launch")
                            layer=None
                            for _ in range(30):
                                time.sleep(2)
                                require(shell("pidof",PACKAGE,strict=False)==pid,"Player died or restarted")
                                lines=shell("dumpsys","SurfaceFlinger","--list").splitlines()
                                layer=next((x for x in lines if PACKAGE in x and "SurfaceView" in x and "BLAST" in x),None)
                                if not layer:layer=next((x for x in lines if PACKAGE in x and "SurfaceView" in x),None)
                                if layer:break
                            require(layer,"Activity alive, but no app-owned native SurfaceView observed")
                            phase_result["activityToSurfaceObservedMs"]=round((time.monotonic()-stamp)*1000)
                            phase_result["surfaceLayer"]=layer
                            # Main emits its named gameplay milestone only on WebGL. A SurfaceView is
                            # evidence of native startup; the actual game content is reviewed in the PNG.
                            time.sleep(60);require(shell("pidof",PACKAGE,strict=False)==pid,"Player died after first native surface")
                            timing=shell("dumpsys","SurfaceFlinger","--latency",shlex.quote(layer),strict=False)
                            (out/(phase+"-surface-latency.txt")).write_text(timing,encoding="utf-8")
                            times=[]
                            for line in timing.splitlines():
                                columns=line.split()
                                if len(columns)==3 and all(x.isdigit() for x in columns):
                                    t=int(columns[1])
                                    if 0<t<2**63-1:times.append(t)
                            phase_result["actualSurfacePresentationTimestampCount"]=len(set(times))
                            phase_result["gameContentReviewed"]=False
                            foreground=shell("dumpsys","activity","activities")
                            require(any(PACKAGE in line and ("ResumedActivity" in line or "topResumedActivity" in line) for line in foreground.splitlines()),"Player is not resumed")
                            owned()
                            def grab():
                                png=subprocess.check_output([tools["adb"],"-H","127.0.0.1","-P",str(server),"-s",serial,"exec-out","screencap","-p"],env=env,timeout=90)
                                require(png[:16]==b"\x89PNG\r\n\x1a\n\x00\x00\x00\rIHDR" and png.endswith(b"IEND\xaeB\x60\x82"),"Invalid Android screenshot")
                                return png
                            png=grab()
                            (out/(phase+".png")).write_bytes(png)
                            phase_result.update(imageSha256=hashlib.sha256(png).hexdigest(),widthHeight=struct.unpack(">II",png[16:24]))
                            (out/(phase+"-meminfo.txt")).write_text(shell("dumpsys","meminfo",PACKAGE),encoding="utf-8")
                            (out/(phase+"-gfxinfo.txt")).write_text(shell("dumpsys","gfxinfo",PACKAGE,"framestats"),encoding="utf-8")
                            if phase=="relaunch":
                                attempt["rotation"]=rotation_probe(shell,owned,grab,pid,out,client)
                                require(attempt["rotation"]["tap"]["keyboardShown"],"No keyboard observed after the field tap")
                        attempt["status"]="ANDROID_AVD_ACTIVITY_SURFACE_OBSERVED"
                    finally:
                        if emu.poll() is None:
                            if attempt.get("installedSha256"):
                                try:
                                    print("Host guest status",emu.poll(),client("get-state",strict=False,timeout=12).stderr[:125],flush=True)
                                    info=shell("dumpsys","activity","exit-info",PACKAGE,strict=False,timeout=35)
                                    print("Exit records",info[:1700],flush=True)
                                    events=shell("logcat","-b","all","-d","-t","7000",strict=False,timeout=35)
                                    for line in [s for s in events.splitlines() if re.search("am_kill|am_crash|lowmemorykiller|lmkd:|F libc|F DEBUG|Out of memory|Killed process|ANR in com.eldoria| E Unity| I Unity",s)][-28:]:
                                        print("AVD:",line[:245],flush=True)
                                    lines=shell("logcat","-d","-t","3000","Unity:I","AndroidRuntime:E","libc:F","DEBUG:F","ActivityManager:W","lmkd:I","NativeBridge:W","'*:S'",strict=False,timeout=20)
                                    (out/"player-diagnostic.log").write_text(lines[-32000:],encoding="utf-8")
                                except Exception as error:attempt["logError"]=type(error).__name__
                            try:
                                owned();client("emu","kill",strict=False,timeout=8);emu.wait(12)
                            except (RuntimeError,ValueError,subprocess.TimeoutExpired):
                                if os.name=="nt":run(["taskkill","/PID",emu.pid,"/T","/F"],strict=False)
                                else:emu.terminate()
                                emu.wait(20)
            finally:
                if (tmp/"emulator.log").is_file():
                    lines=(tmp/"emulator.log").read_text(errors="replace").splitlines()
                    print("Guest driver",str([l[:145] for l in lines if "ERROR" in l or "FATAL" in l][-8:]),flush=True)
                    (out/"emulator.log").write_text("\n".join(line for line in lines if not
                        re.search(r"IPv[46]|auth_token|jwt|token=|password|grpc.*key",line,re.I))[-9000:],encoding="utf-8")
                if daemon.poll() is None:daemon.terminate()
                daemon.wait(12)


def temporary_sdk(unity,directory,report):
    """Use Unity's manager in a temporary SDK. Owner consent is limited to the approved APK."""
    import shutil
    player=unity.parent/"Data/PlaybackEngines/AndroidPlayer"
    sdk=player/"SDK"
    exe="sdkmanager.bat" if os.name=="nt" else "sdkmanager"
    managers=sorted(sdk.glob("cmdline-tools/*/bin/"+exe),reverse=True)
    managers.extend([sdk/"cmdline-tools/bin"/exe,sdk/"tools/bin"/exe])
    manager=next((x for x in managers if x.is_file()),None)
    if not manager:raise Unavailable("Unity SDK manager unavailable")
    configured=sdk_roots(unity)
    accepted=next((root/"licenses" for root in configured
                   if (root/"licenses/android-sdk-license").is_file() and
                   not (root/"licenses/android-sdk-license").is_symlink()),None)
    report["sdkDiscovery"]=dict(configuredRoots=len(configured),existingLicense=accepted is not None)
    authorized=(report.get("source")=="64630a5021c2d590dd4f85cafe83a40be066d5e0" and
                report.get("apk",{}).get("sha256")=="f73a31b8f307ec9b50982f03fec811280f1bf3ef9ac8d0676b6b31a21176c0b3" and
                os.environ.get("GITHUB_REPOSITORY")=="mt5hjfz2kb-lab/Eldoria-Prewiu" and
                os.environ.get("GITHUB_REF")=="refs/heads/integration/valoria-main-art-20261128")
    if not accepted and not authorized:
        raise Unavailable("SDK consent does not cover this build")
    if shutil.disk_usage(directory).free<15*1024**3:
        raise Unavailable("Less than 15 GiB free for disposable Android runtime")
    if platform.machine().lower() not in ("amd64","x86_64"):
        raise Unavailable("Disposable SDK requires x86_64 host")
    root=directory/"sdk";root.mkdir()
    licenses=root/"licenses";licenses.mkdir()
    for f in (accepted.iterdir() if accepted else []):
        if f.is_file() and not f.is_symlink() and f.name.startswith("android-"):
            shutil.copyfile(f,licenses/f.name)
    env=dict(os.environ,ANDROID_HOME=str(root),ANDROID_SDK_ROOT=str(root),
             ANDROID_USER_HOME=str(directory/"prefs"))
    if (player/"OpenJDK").is_dir():env["JAVA_HOME"]=str(player/"OpenJDK")
    packages=["emulator","platform-tools","system-images;android-34;google_apis;x86_64"]
    report["temporarySdk"]={"packages":packages,"acceptedNewLicenses":False}
    command=[str(manager),"--sdk_root="+str(root),"--channel=0","--install",*packages]
    try:
        # Only the named stable packages, never sdkmanager --licenses.
        # Inspect the request first and supply at most one affirmative response.
        result=run(command,env,timeout=900,strict=False)
        transcript=result.stdout+"\n"+result.stderr
        prompts=re.findall(r"(?im)^\s*License\s+([\w.-]+)\s*:",transcript)
        report["temporarySdk"]["requested"]=prompts
        if authorized and prompts==["android-sdk-license"] and "Accept?" in transcript:
            result=subprocess.run(command,input="y\n",env=env,timeout=1200,capture_output=True,
                                  text=True,encoding="utf-8",errors="replace")
            report["temporarySdk"]["acceptedNewLicenses"]=(licenses/"android-sdk-license").is_file()
        report["temporarySdk"]["diagnostics"]=[line[-250:] for line in
            (result.stdout+"\n"+result.stderr).splitlines() if re.search(r"Warning:|Error:|Exception:",line)][-5:]
    except subprocess.TimeoutExpired as e:
        raise Unavailable("Temporary Android SDK install timed out") from e
    report["temporarySdk"]["exit"]=result.returncode
    if result.returncode or not (root/"system-images/android-34/google_apis/x86_64/system.img").is_file():
        raise Unavailable("Official SDK failed to supply the temporary emulator image")
    return root


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--unity",type=Path,required=True);p.add_argument("--package",type=Path,required=True)
    p.add_argument("--source",required=True);p.add_argument("--output",type=Path,required=True)
    p.add_argument("--mode",choices=("preflight","smoke"),default="smoke");a=p.parse_args()
    a.output.mkdir(parents=True,exist_ok=False)
    r=dict(source=a.source,mode=a.mode,status="PENDING",physicalAndroidTest=False,attempts=[])
    with tempfile.TemporaryDirectory(prefix="eldoria-android-tools-") as directory:
        return check_runtime(a,r,Path(directory))


def check_runtime(a,r,directory):
    try:
        tools,images=inspect(a.unity)
        if a.mode=="smoke" and (not tools["emulator"] or not images):
            r["initialSdk"]={"emulator":bool(tools["emulator"]),"imageCount":len(images)}
            if not tools["aapt"]:raise Unavailable("Missing aapt for APK verification")
            _,r["apk"]=package_metadata(a.package,a.source,tools["aapt"])
            tools,images=inspect(a.unity,temporary_sdk(a.unity,directory,r))
        r.update(sdkTools={k:str(v) if v else None for k,v in tools.items()},installedImages=images,
                 hostArchitecture=platform.machine(),driverSha256=sha(Path(__file__)))
        missing=[k for k,v in tools.items() if not v]
        if missing:raise Unavailable("No installed tool(s): "+", ".join(missing))
        apk,meta=package_metadata(a.package,a.source,tools["aapt"]);r["apk"]=meta
        help_text=run([tools["adb"],"help"],strict=False)
        if "--one-device" not in help_text.stdout+help_text.stderr:raise Unavailable("ADB lacks USB isolation option")
        native_abi="arm64-v8a" if platform.machine().lower() in ("arm64","aarch64") else "x86_64"
        compatible=sorted([i for i in images if i["api"]>=meta["minSdk"] and i["tag"] in ("default","google_apis")
                           and i["abi"] in ("x86_64","arm64-v8a")], key=lambda i:(i["abi"]!=native_abi,-i["api"]))
        if not compatible:raise Unavailable("No installed compatible debug-capable system image found")
        if a.mode=="preflight":r["status"]="SDK_FOUND_RUNTIME_UNVERIFIED"
        else:
            for idx,image in enumerate(compatible):
                attempt={"systemImage":image,"status":"INCOMPLETE"};r["attempts"].append(attempt)
                out=a.output/str(idx);out.mkdir()
                try:
                    exercise(tools,image,apk,meta,out,attempt)
                except Unavailable as e:
                    attempt.update(status="UNAVAILABLE",reason=str(e));continue
                r["status"]=attempt["status"];break
            else:raise Unavailable("Installed system images could not provide a compatible offline guest")
    except Unavailable as e:r.update(status="ANDROID_RUNTIME_UNAVAILABLE",reason=str(e))
    except Exception as e:r.update(status="ANDROID_RUNTIME_FAILED",reason=str(e))
    finally:(a.output/"android-runtime.json").write_text(json.dumps(r,ensure_ascii=False,indent=2),encoding="utf-8")
    if a.mode=="smoke" and r["status"]!="ANDROID_AVD_ACTIVITY_SURFACE_OBSERVED":return 1
    return 1 if r["status"]=="ANDROID_RUNTIME_FAILED" else 0


if __name__=="__main__":sys.exit(main())
