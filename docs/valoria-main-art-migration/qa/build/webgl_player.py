"""Exercise a hash-verified private Unity WebGL package over loopback using production input."""
import argparse
import base64
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from importlib.metadata import version
import json
import os
from pathlib import Path
import re
import shutil
from statistics import median
import sys
import tempfile
from threading import Thread
import time
from playwright.sync_api import sync_playwright
from private_build import digest, measure, need, read, write

HERE = Path(__file__).resolve().parent
WIDTH, HEIGHT = 390, 844
CHUNK = re.compile(r"VALORIA_PLAYTEST_CHUNK (\d+) (\d+) (\d+) ([A-Za-z0-9+/=]+)")


class PlayerFiles(SimpleHTTPRequestHandler):
    extensions_map = {**SimpleHTTPRequestHandler.extensions_map, ".wasm":"application/wasm"}
    def log_message(self,*args):
        pass


def find_browser(playwright):
    paths = [os.environ.get("VALORIA_QA_CHROMIUM"), playwright.chromium.executable_path,
             shutil.which("google-chrome"), shutil.which("chromium")]
    for folder in ("PROGRAMFILES","PROGRAMFILES(X86)","LOCALAPPDATA"):
        if os.environ.get(folder):
            for exe in ("Google/Chrome/Application/chrome.exe","Microsoft/Edge/Application/msedge.exe"):
                paths.append(Path(os.environ[folder])/exe)
    return next((Path(p) for p in paths if p and Path(p).is_file()),None)


def run_session(browser,profile,uri,output,receipt,second,software,mobile_template):
    phase = "reopened" if second else "fresh"
    session = {"measurements":{}, "checkpoints":[], "inputs":[], "stateTransitions":[], "pageErrors":[], "consoleErrors":[], "mainDocumentNavigations":0}
    receipt["sessions"][phase] = session
    boot = time.monotonic()
    context = browser.chromium.launch_persistent_context(
        str(profile), executable_path=receipt["browserExecutable"], viewport={"width":WIDTH,"height":HEIGHT},
        device_scale_factor=1, service_workers="block", args=["--enable-webgl","--disable-dev-shm-usage"]+
        (["--use-gl=angle","--use-angle=swiftshader","--enable-unsafe-swiftshader"] if software else []))
    try:
        context.route("**/*",lambda r:r.continue_() if r.request.url.startswith((uri+"/","blob:","data:")) else r.abort())
        context.add_init_script(path=str(HERE/"webgl-observer.js"))
        context.add_init_script("""window.valoriaQAContextEvents=[];
            for(const name of ['webglcontextlost','webglcontextrestored'])
                document.addEventListener(name,e=>window.valoriaQAContextEvents.push({name,time:performance.now()}),true);""")
        page=context.pages[0] if context.pages else context.new_page()
        cdp=context.new_cdp_session(page)
        # The canonical Unity Minimal template chooses responsive canvas size on mobile clients.
        # Preserve this real template decision. The graphics implementation is still desktop Chromium.
        ua=page.evaluate("navigator.userAgent")
        if mobile_template:
            cdp.send("Network.setUserAgentOverride",{"userAgent":ua+" Mobile Android"})
        session["browserVersion"]=cdp.send("Browser.getVersion")
        state={}; latest={}; chunks={}
        def receive(message):
            match=CHUNK.search(message.text)
            if not match:
                if message.type=="error" and len(session["consoleErrors"])<12:
                    # Do not export game saves, full URLs or account data.
                    text=re.sub(r"https?://[^\s]+","[URL]",message.text)[:350]
                    if text not in session["consoleErrors"]:session["consoleErrors"].append(text)
                return
            seq,index,count,part=match.groups()
            parts=chunks.setdefault(seq,{})
            parts[int(index)]=part
            if len(parts)!=int(count): return
            frame=json.loads(base64.b64decode("".join(parts[i] for i in range(int(count)))))
            save=json.loads(frame.pop("save"))
            chunks.pop(seq)
            state.clear();state.update(frame)
            latest.clear();latest.update(save)
            if not session["stateTransitions"] or session["stateTransitions"][-1]["world"]!=frame["inWorld"]:
                session["stateTransitions"].append({"world":frame["inWorld"],"observedMs":(time.monotonic()-boot)*1000})
        def navigated(frame):
            if frame==page.main_frame:
                session["mainDocumentNavigations"]+=1
        page.on("framenavigated",navigated)
        page.on("console",receive)
        page.on("pageerror",lambda err:session["pageErrors"].append(str(err)[:1000]))
        def wait(predicate,label,timeout=90):
            start=time.monotonic()
            while not predicate() and time.monotonic()-start<timeout:
                page.wait_for_timeout(90)
            need(predicate(),"Timed out at "+label+"; last state "+str({k:state.get(k) for k in
                    ("inWorld","revision","sawmill","wood","narrative","selected")}))
        page.goto(uri+"/?eldoriaPlaytest=1",wait_until="domcontentloaded",timeout=120000)
        if page.locator("#play").count():
            page.locator("#play").click()
        start=time.monotonic()
        wait(lambda:state.get("ready"),"Unity telemetry",240)
        session["browserStartToReadyMs"]=(time.monotonic()-boot)*1000
        session["pageEntryToReadyAfterDOMMs"]=(time.monotonic()-start)*1000
        need((state["width"],state["height"],state["clock"],state["timeScale"])==(WIDTH,HEIGHT,"SystemClock",1),
             "Unexpected actual Unity display size or clock: "+str((state["width"],state["height"],state["clock"],state["timeScale"])))
        session["gpu"]=page.evaluate("""() => {const c=document.querySelector('canvas'),g=c.getContext('webgl2');
            if(!g)return null;const d=g.getExtension('WEBGL_debug_renderer_info');return {version:g.getParameter(g.VERSION),
            renderer:d?g.getParameter(d.UNMASKED_RENDERER_WEBGL):g.getParameter(g.RENDERER)};}""")
        def click(x,y):
            box=page.evaluate("document.querySelector('canvas').getBoundingClientRect().toJSON()")
            session["inputs"].append([x,y])
            page.mouse.click(box["x"]+x*box["width"]/WIDTH,box["y"]+y*box["height"]/HEIGHT,delay=160)
        def snap(label):
            shot=output/(phase+"-"+label+".png");page.screenshot(path=str(shot),timeout=120000)
            session["checkpoints"].append({"label":label,"screenshotSha256":digest(shot),
                 "state":{k:state[k] for k in ("inWorld","selected","sawmill","wood","revision","narrative","objective")},
                 "playerName":latest["PlayerName"]})
            write(output/"playtest.json",receipt)
        def advance_story():
            for _ in range(12):
                if not state.get("narrative"):break
                click(272,781);page.wait_for_timeout(1200)
            wait(lambda:not state["narrative"],"Narrative dismissal")
        def sample(label):
            page.evaluate("window.valoriaMigrationMeasure.begin()");page.wait_for_timeout(3500)
            observation=page.evaluate("window.valoriaMigrationMeasure.finish()")
            rows=observation["rafSamples"];elapsed=sum(r["dt"] for r in rows)
            drawn=[r for r in rows if r["coreDrawCalls"]>0]
            need(drawn and elapsed>0 and observation["visibility"]=="visible" and not observation["webglContextEvents"],
                 "No valid visible WebGL draw sample at "+label)
            raw=output/(phase+"-"+label+"-draws.json")
            write(raw,observation)
            session["measurements"][label]={"rawSha256":digest(raw),"durationMs":elapsed,"rafIntervals":len(rows),
                "intervalsWithDraws":len(drawn),"drawBearingIntervalsPerSecond":len(drawn)*1000/elapsed,
                "medianCoreDrawCallsPerDrawBearingInterval":median(r["coreDrawCalls"] for r in drawn),
                "chromiumHeapUsageInBytes":cdp.send("Runtime.getHeapUsage"),
                "unityMemoryAtStart":observation["unityMemoryAtStart"],"unityMemoryAtEnd":observation["unityMemoryAtEnd"]}
        if second:
            wait(lambda:latest.get("PlayerName")=="Valoria QA" and state["sawmill"]==1 and
                 state["revision"]==receipt["saved"]["revision"] and state["wood"]==receipt["saved"]["wood"],
                 "Persisted name, building, resource balance and revision")
            snap("restored");return
        need(not latest.get("PlayerName") and state["sawmill"]==0 and not state["inWorld"],"Profile not fresh")
        snap("name")
        click(195,490);page.wait_for_timeout(800)
        page.keyboard.press("Control+a");page.keyboard.type("Valoria QA",delay=100);page.wait_for_timeout(650)
        # Unity opens its HTML input/OK overlay on some mobile-agent templates.
        inputs=page.locator("input:visible, textarea:visible")
        if inputs.count() and inputs.first.input_value()=="Valoria QA":
            ok=page.get_by_role("button",name=re.compile("^(OK|Done|Aceptar)$",re.I))
            if ok.count() and ok.first.is_visible():ok.first.click()
        click(195,614)
        wait(lambda:latest.get("PlayerName")=="Valoria QA" and state["narrative"],"Accepted player name")
        advance_story()
        # Known selectable position from the original 390 × 844 Main player journey.
        click(100,281)
        wait(lambda:state["selected"]=="sawmill","Sawmill selection")
        snap("selection")
        click(310,667);wait(lambda:state["sawmill"]==1,"Sawmill construction")
        click(350,460);wait(lambda:not state["selected"],"Sawmill close");sample("initial-city")
        for cycle in range(1,4):
            begin=time.monotonic();click(266,760);wait(lambda:state["inWorld"],"World entry")
            session["measurements"][f"world-entry-{cycle}-observedMs"]=(time.monotonic()-begin)*1000
            advance_story();sample(f"world-{cycle}")
            if cycle==1:snap("world")
            begin=time.monotonic();click(121,760);wait(lambda:not state["inWorld"],"City return")
            session["measurements"][f"city-return-{cycle}-observedMs"]=(time.monotonic()-begin)*1000
            if state["selected"]:
                click(348,460);wait(lambda:not state["selected"],"Building panel close")
            sample(f"city-{cycle}")
        snap("city")
        receipt["saved"]={k:state[k] for k in ("revision","wood","sawmill")}
        page.wait_for_timeout(2000)
    except Exception:
        if "page" in locals() and not page.is_closed():
            page.screenshot(path=str(output/(phase+"-failure.png")),timeout=30000)
        raise
    finally:
        try:
            if "page" in locals() and not page.is_closed():
                session["contextEvents"]=page.evaluate("window.valoriaQAContextEvents")
        finally:context.close()
        write(output/"playtest.json",receipt)


def exercise(site,output,receipt,software=False):
    handler=partial(PlayerFiles,directory=str(site))
    with ThreadingHTTPServer(("127.0.0.1",0),handler) as server:
        worker=Thread(target=server.serve_forever,daemon=True);worker.start()
        try:
            with sync_playwright() as browser,tempfile.TemporaryDirectory(prefix="pr201-webgl-") as profile:
                executable=find_browser(browser)
                need(executable,"No installed Chromium/Chrome/Edge executable")
                receipt.update(browserExecutable=str(executable),browserSha256=digest(executable),
                    playwright=version("playwright"),softwareRequested=software,sessions={})
                mobile_template = 'id="play"' not in (site/"index.html").read_text(encoding="utf-8-sig")
                receipt["mobileTemplateUserAgent"]=mobile_template
                for second in (False,True):
                    run_session(browser,profile,"http://127.0.0.1:"+str(server.server_port),output,receipt,second,software,mobile_template)
                need(all(not x["pageErrors"] and x.get("contextEvents")==[] and x["mainDocumentNavigations"]==1 for x in receipt["sessions"].values()),"Unexpected reload, uncaught page error, missing context trace, or lost context")
        finally:
            server.shutdown();worker.join()


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--package",required=True,type=Path);p.add_argument("--output",required=True,type=Path)
    p.add_argument("--source",required=True);a=p.parse_args()
    a.output.mkdir(parents=True,exist_ok=False)
    receipt={"source":a.source,"status":"INCOMPLETE","observerSha256":digest(HERE/"webgl-observer.js"),
             "driverSha256":digest(Path(__file__))}
    try:
        manifest=read(a.package/"manifest.json");site=a.package/"player"
        need(re.fullmatch("[0-9a-f]{40}",a.source) and manifest["source"]==a.source and
             manifest["target"]=="WebGL" and manifest["status"]=="PRIVATE_PACKAGE_VERIFIED","Unverified private source")
        measured=measure(site)
        need(all(manifest[k]==v for k,v in measured.items()),"WebGL bytes differ from the verified build")
        receipt.update(packageManifestSha256=digest(a.package/"manifest.json"),packageBytes=measured["packageBytes"])
        exercise(site,a.output,receipt)
        need(measure(site)==measured,"Player package was modified during the exercise")
        receipt["status"]="OBSERVED"
    except Exception as exc:
        receipt["error"]=str(exc)
    finally:write(a.output/"playtest.json",receipt)
    return 0 if receipt["status"]=="OBSERVED" else 1

if __name__=="__main__":sys.exit(main())
