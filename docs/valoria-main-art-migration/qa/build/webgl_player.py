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
from viewport_contract import selected_rotation

HERE = Path(__file__).resolve().parent
WIDTH, HEIGHT = 390, 844
CHUNK = re.compile(r"VALORIA_PLAYTEST_CHUNK (\d+) (\d+) (\d+) ([A-Za-z0-9+/=]+)")


# Keep a small, typed receipt from the isolated player. Do not retain raw console text.
FOLEY_LOAD = re.compile(r"phase=load-state cue=(Latch|Discovery|GrandDiscovery) load=(Missing|Unloaded|Loading|Loaded|Failed) frame=(\d{1,9})", re.ASCII)
FOLEY_ROUTE = re.compile(r"phase=button-route route=(entry|primary) frame=(\d{1,9})", re.ASCII)
FOLEY_REQUEST = re.compile(r"phase=(request-before|request-returned) cue=(Latch|Discovery|GrandDiscovery) load=(Missing|Unloaded|Loading|Loaded|Failed) stage=(Daily|Explorers|Lyra|Vigilants|Bastion) sourcePlaying=(True|False) frame=(\d{1,9})", re.ASCII)

def collect_foley_observation(session,text,frame_serial,input_count,elapsed_ms):
    prefix="VALORIA_TREASURE_FOLEY "
    if not text.startswith(prefix) or len(text)>196:
        return
    body=text[len(prefix):]
    if match:=FOLEY_LOAD.fullmatch(body):
        cue,load,frame=match.groups()
        event=dict(phase="load-state",cue=cue,load=load)
    elif match:=FOLEY_ROUTE.fullmatch(body):
        route,frame=match.groups()
        event=dict(phase="button-route",route=route)
    elif match:=FOLEY_REQUEST.fullmatch(body):
        phase,cue,load,stage,playing,frame=match.groups()
        event=dict(phase=phase,cue=cue,load=load,ceremonyStage=stage,sourcePlaying=(playing=="True"))
    else:
        return
    observations=session.setdefault("treasureFoleyObservations",[])
    if len(observations)>=64:
        session["treasureFoleyObservationsTruncated"]=True
        return
    observations.append(dict(event,unityFrame=int(frame),frameSerial=frame_serial,inputCount=input_count,elapsedMs=elapsed_ms))

# Only in the isolated QA browser. Keep numeric WASM locations, never arguments,
# URLs, saves or typed player names. Forward the original error unchanged.
NULL_REFERENCE_TRACE = r"""(() => {
    const trace = window.valoriaQANullReferences = [];
    const original = console.error;
    console.error = function (...args) {
        try {
            if (trace.length < 16 && args.some(value =>
                typeof value === "string" && value.startsWith("NullReferenceException:"))) {
                const stack = String(new Error().stack || "");
                trace.push({elapsedMs:Math.round(performance.now()),
                    wasm:(stack.match(/wasm-function\[\d+\](?::0x[0-9a-f]+)?/gi) || []).slice(0,12)});
            }
        } catch { /* Optional diagnostics must never interrupt the real logger. */ }
        return Reflect.apply(original, this, args);
    };
})();"""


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


def canvas_is_selected(page):
    return page.evaluate("""() => {
        const selection = window.getSelection(), canvas = document.querySelector("canvas");
        if (!canvas || !selection || selection.isCollapsed) return false;
        const bounds = document.createRange();
        bounds.selectNode(canvas);
        for (let i = 0; i < selection.rangeCount; i++) {
            const range = selection.getRangeAt(i);
            if (range.compareBoundaryPoints(Range.START_TO_START, bounds) <= 0 &&
                range.compareBoundaryPoints(Range.END_TO_END, bounds) >= 0) return true;
        }
        return false;
    }""")


def fresh_name_points():
    """Candidate anchors are only enabled by the integration package runner."""
    if os.environ.get("VALORIA_QA_INTEGRATED_NAME_LAYOUT") == "1":
        return (195,547),(195,671)
    return (195,490),(195,614)


def run_session(browser,profile,uri,output,receipt,second,software,mobile_template,engine="chromium"):
    phase = "reopened" if second else "fresh"
    session = {"measurements":{}, "checkpoints":[], "inputs":[], "stateTransitions":[], "pageErrors":[], "consoleErrors":[], "mainDocumentNavigations":0}
    receipt["sessions"][phase] = session
    boot = time.monotonic()
    webkit = engine == "webkit"
    viewport = {"width": WIDTH, "height": HEIGHT}
    if webkit and second:
        viewport = {"width": HEIGHT, "height": WIDTH}
    options = dict(executable_path=receipt["browserExecutable"], viewport=viewport,
                   device_scale_factor=1, service_workers="block")
    if webkit and mobile_template:
        options["user_agent"] = receipt["responsiveTemplateUA"]
    if not webkit:
        options["args"] = ["--enable-webgl","--disable-dev-shm-usage"] + (
            ["--use-gl=angle","--use-angle=swiftshader","--enable-unsafe-swiftshader"] if software else [])
    context = getattr(browser, engine).launch_persistent_context(str(profile), **options)
    try:
        context.route("**/*",lambda r:r.continue_() if r.request.url.startswith((uri+"/","blob:","data:")) else r.abort())
        context.add_init_script(NULL_REFERENCE_TRACE)
        if not webkit:
            context.add_init_script(path=str(HERE/"webgl-observer.js"))
        context.add_init_script("""window.valoriaQAContextEvents=[];
            for(const name of ['webglcontextlost','webglcontextrestored'])
                document.addEventListener(name,e=>window.valoriaQAContextEvents.push({name,time:performance.now()}),true);""")
        if webkit:
            # Record public API estimates and error provenance. The listeners never
            # cancel an event or alter the player's storage/cache behaviour.
            context.add_init_script(r"""window.valoriaStorageDiagnostics = {events:[], start:null};
                window.valoriaReadStorageEstimate = async () => {
                    if (!navigator.storage || !navigator.storage.estimate) return {unavailable: "StorageManager.estimate"};
                    try {
                        const {quota, usage} = await navigator.storage.estimate();
                        return {quota, usage};
                    } catch (error) { return {unavailable: error.name}; }
                };
                window.valoriaReadStorageEstimate().then(v => window.valoriaStorageDiagnostics.start = v);
                function record(type, error) {
                    const data = window.valoriaStorageDiagnostics.events;
                    if (data.length >= 12) return;
                    const trace = String(error?.stack || "").split("\n").slice(0,6)
                        .map(line => line.replace(/https?:\/\/[^/ ]+/g, "[origin]").replace(/[?#][^ )]+/g, ""));
                    data.push({type, name:String(error?.name || "").slice(0,80), trace,
                               elapsedMs:Math.round(performance.now())});
                }
                addEventListener("error", event => record("error", event.error));
                addEventListener("unhandledrejection", event => record("unhandledrejection", event.reason));
            """)
        page=context.pages[0] if context.pages else context.new_page()
        cdp=None if webkit else context.new_cdp_session(page)
        # The canonical Unity Minimal template chooses responsive canvas size on mobile clients.
        # Preserve this real template decision. The graphics implementation is still desktop Chromium.
        ua=page.evaluate("navigator.userAgent")
        if mobile_template and cdp:
            cdp.send("Network.setUserAgentOverride",{"userAgent":ua+" Mobile Android"})
        session["browserVersion"]=cdp.send("Browser.getVersion") if cdp else {"engine":"webkit","version":context.browser.version,"userAgent":ua}
        state={}; latest={}; chunks={}; frame_serial=0
        stage="page entry"
        def receive(message):
            nonlocal frame_serial
            match=CHUNK.search(message.text)
            if not match:
                if message.text.startswith("VALORIA_TREASURE_FOLEY "):
                    collect_foley_observation(session,message.text,frame_serial,
                                             len(session["inputs"]),round((time.monotonic()-boot)*1000))
                if message.type=="error" and message.text.startswith("NullReferenceException:"):
                    events=session.setdefault("nullReferenceObservations",[])
                    if len(events)<16:
                        events.append({"elapsedMs":round((time.monotonic()-boot)*1000),
                            "stage":stage,"frameSerial":frame_serial,"inputCount":len(session["inputs"]),
                            "configured":state.get("configured"),"inWorld":state.get("inWorld"),
                            "narrative":state.get("narrative")})
                if message.text.splitlines()[:1]==["VALORIA_TREASURE_ENTRY_BUILT cues=Latch,Discovery,GrandDiscovery"]:
                    session["treasureEntryBuiltWithAllCues"]=True
                if message.type=="error" and ("AudioClip.SetData" in message.text or "Missing WebGL treasure sound" in message.text or "Loading FSB failed for audio clip " in message.text):
                    session["treasureAudioError"]=True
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
            frame_serial+=1
            if not session["stateTransitions"] or session["stateTransitions"][-1]["world"]!=frame["inWorld"]:
                session["stateTransitions"].append({"world":frame["inWorld"],"observedMs":(time.monotonic()-boot)*1000})
        def navigated(frame):
            if frame==page.main_frame:
                session["mainDocumentNavigations"]+=1
        page.on("framenavigated",navigated)
        page.on("console",receive)
        page.on("pageerror",lambda err:session["pageErrors"].append(str(err)[:1000]))
        def wait(predicate,label,timeout=90):
            nonlocal stage
            stage=label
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
        need((state["width"],state["height"],state["clock"],state["timeScale"])==(viewport["width"],viewport["height"],"SystemClock",1),
             "Unexpected actual Unity display size or clock: "+str((state["width"],state["height"],state["clock"],state["timeScale"])))
        session["gpu"]=None if webkit else page.evaluate("""() => {const c=document.querySelector('canvas'),g=c.getContext('webgl2');
            if(!g)return null;const d=g.getExtension('WEBGL_debug_renderer_info');return {version:g.getParameter(g.VERSION),
            renderer:d?g.getParameter(d.UNMASKED_RENDERER_WEBGL):g.getParameter(g.RENDERER)};}""")
        def click(x,y):
            box=page.locator("canvas").bounding_box(timeout=15000)
            need(box,"Unity canvas bounds unavailable")
            session["inputs"].append([x,y])
            page.mouse.click(box["x"]+x*box["width"]/WIDTH,box["y"]+y*box["height"]/HEIGHT,delay=160)
        def snap(label,group="checkpoints"):
            nonlocal stage
            stage=label
            if webkit:page.wait_for_timeout(3500)
            shot=output/(phase+"-"+label+".png")
            for attempt in range(4 if webkit else 1):
                page.screenshot(path=str(shot),timeout=120000)
                if not webkit:break
                # Decode only the captured PNG on a detached 2D canvas. A confirmed
                # Unity resize may precede the first newly composited frame.
                encoded=base64.b64encode(shot.read_bytes()).decode("ascii")
                colors=page.evaluate("""async data => {
                    const image=new Image(); image.src='data:image/png;base64,'+data; await image.decode();
                    const c=document.createElement('canvas'); c.width=80; c.height=80;
                    const g=c.getContext('2d'); g.drawImage(image,0,0,80,80);
                    return new Set(new Uint32Array(g.getImageData(0,0,80,80).data.buffer)).size;
                }""",encoded)
                session.setdefault("rasterChecks",{}).setdefault(label,[]).append(colors)
                if colors>=120:break
                if attempt<3:page.wait_for_timeout(1500)
            if webkit:need(colors>=120,"Flat WebKit capture: "+label)
            selected_canvas=canvas_is_selected(page)
            session.setdefault(group,[]).append({"label":label,"screenshotSha256":digest(shot),
                 "documentSelectedCanvas":selected_canvas,
                 "state":{k:state[k] for k in ("inWorld","selected","sawmill","wood","revision","narrative","objective")},
                 "playerName":latest["PlayerName"],"unityDimensions":[state["width"],state["height"]]})
            write(output/"playtest.json",receipt)
            need(not selected_canvas,"Browser selection covers the captured Unity canvas: "+label)
        def advance_story():
            for _ in range(12):
                if not state.get("narrative"):break
                click(272,781);page.wait_for_timeout(1200)
            wait(lambda:not state["narrative"],"Narrative dismissal")
        def sample(label):
            if webkit:return  # Browser-compatibility pass; Chromium measures draw calls separately.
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
                **({"chromiumHeapUsageInBytes":cdp.send("Runtime.getHeapUsage")} if cdp else {}),
                "unityMemoryAtStart":observation["unityMemoryAtStart"],"unityMemoryAtEnd":observation["unityMemoryAtEnd"]}
        def world_cycles(cycles):
            for cycle in range(1,cycles+1):
                begin=time.monotonic();click(266,760)
                if webkit:
                    page.wait_for_timeout(2500)
                    if not state["inWorld"] and not state["selected"] and not state["narrative"]:
                        click(266,760)  # Explore is idempotent in Main.
                wait(lambda:state["inWorld"],"World entry")
                session["measurements"][f"world-entry-{cycle}-observedMs"]=(time.monotonic()-begin)*1000
                advance_story();sample(f"world-{cycle}")
                if cycle==1:
                    snap("world")
                    if webkit:
                        page.set_viewport_size({"width":HEIGHT,"height":WIDTH})
                        wait(lambda:(state["width"],state["height"])==(HEIGHT,WIDTH),"Landscape world")
                        snap("world-landscape")
                        page.set_viewport_size({"width":WIDTH,"height":HEIGHT})
                        wait(lambda:(state["width"],state["height"])==(WIDTH,HEIGHT),"Portrait world")
                        page.wait_for_timeout(1500)
                begin=time.monotonic();click(121,760);wait(lambda:not state["inWorld"],"City return")
                session["measurements"][f"city-return-{cycle}-observedMs"]=(time.monotonic()-begin)*1000
                if state["selected"]:
                    click(348,460);wait(lambda:not state["selected"],"Building panel close")
                sample(f"city-{cycle}")
        if second:
            wait(lambda:latest.get("PlayerName")=="Valoria QA" and state["sawmill"]==1 and
                 state["revision"]==receipt["saved"]["revision"] and state["wood"]==receipt["saved"]["wood"],
                 "Persisted name, building, resource balance and revision")
            snap("restored")
            if webkit:
                sample("restored-landscape")
                hotspot=next(h for h in state["hotspots"] if h["id"]=="sawmill" and h["visible"])
                box=page.locator("canvas").bounding_box()
                page.mouse.click(box["x"]+hotspot["x"]*box["width"]/state["width"],
                                 box["y"]+(state["height"]-hotspot["y"])*box["height"]/state["height"],delay=160)
                wait(lambda:state["selected"]=="sawmill","Landscape building selection")
                snap("landscape-selection")
                page.set_viewport_size({"width":WIDTH,"height":HEIGHT})
                wait(lambda:(state["width"],state["height"])==(WIDTH,HEIGHT),"Return to portrait layout")
                page.wait_for_timeout(1500)
                click(350,460)
                wait(lambda:not state["selected"],"Close restored sawmill")
                page.wait_for_timeout(2000)
                world_cycles(2)
                snap("city-after-reentry")
            if receipt.get("checkTreasureAudio"):
                check_treasure_calendar(state,latest,wait,click,snap,session)
            return
        need(not latest.get("PlayerName") and state["sawmill"]==0 and not state["inWorld"],"Profile not fresh")
        snap("name")
        name_point,confirm_point=fresh_name_points()
        stage="focus player name"
        click(*name_point);page.wait_for_timeout(800)
        # The fresh Unity prompt explicitly clears its editor. A document-wide
        # Select All can leave the rendered canvas highlighted in WebKit.
        stage="enter player name"
        page.keyboard.type("Valoria QA",delay=100);page.wait_for_timeout(650)
        # Unity opens its HTML input/OK overlay on some mobile-agent templates.
        inputs=page.locator("input:visible, textarea:visible")
        if mobile_template and inputs.count() and inputs.first.input_value()=="Valoria QA":
            ok=page.get_by_role("button",name=re.compile("^(OK|Done|Aceptar)$",re.I))
            if ok.count() and ok.first.is_visible():ok.first.click()
        stage="confirm player name"
        click(*confirm_point)
        wait(lambda:latest.get("PlayerName")=="Valoria QA" and state["narrative"],"Accepted player name")
        advance_story()
        # Project the genuine live hotspot rather than replay a stale pixel.
        hotspot=next(h for h in state["hotspots"] if h["id"]=="sawmill" and h["visible"])
        x=hotspot["x"]*WIDTH/state["width"]
        y=(state["height"]-hotspot["y"])*HEIGHT/state["height"]
        need(0<x<WIDTH and 0<y<HEIGHT,"Sawmill hotspot is outside the viewport")
        click(x,y)
        wait(lambda:state["selected"]=="sawmill","Sawmill selection")
        snap("selection")
        if os.environ.get("VALORIA_QA_REAL_VIEWPORT")=="1":
            session["selectedRotation"]=selected_rotation(page,state,latest,lambda:frame_serial,
                wait,snap,output,phase,digest)
            write(output/"playtest.json",receipt)
        click(310,667);wait(lambda:state["sawmill"]==1,"Sawmill construction")
        click(350,460);wait(lambda:not state["selected"],"Sawmill close");sample("initial-city")
        # Building the sawmill opens the early guidance after its panel closes.
        # Wait for the HUD transition and dismiss the ordinary dialogue before navigation.
        page.wait_for_timeout(1500)
        advance_story()
        if not webkit:world_cycles(3)
        snap("city")
        receipt["saved"]={k:state[k] for k in ("revision","wood","sawmill")}
        page.wait_for_timeout(2000)
    except Exception:
        if "page" in locals() and not page.is_closed():
            try:page.screenshot(path=str(output/(phase+"-failure.png")),timeout=10000)
            except Exception:pass
        raise
    finally:
        try:
            if "page" in locals() and not page.is_closed():
                if webkit:
                    try:
                        session["storageDiagnostics"] = page.evaluate("""async () => ({
                            ...window.valoriaStorageDiagnostics, end:await window.valoriaReadStorageEstimate()
                        })""")
                    except Exception as exc:
                        session["storageObservationError"] = str(exc)[:180]
                try:session["nullReferenceWasmFrames"]=page.evaluate("window.valoriaQANullReferences")
                except Exception:session["nullReferenceWasmFrames"]=None
                try:session["contextEvents"]=page.evaluate("window.valoriaQAContextEvents")
                except Exception as exc:session["contextTraceError"]=str(exc)[:240]
        finally:context.close()
        write(output/"playtest.json",receipt)


def exercise(site,output,receipt,software=False,engine="chromium"):
    handler=partial(PlayerFiles,directory=str(site))
    with ThreadingHTTPServer(("127.0.0.1",0),handler) as server:
        worker=Thread(target=server.serve_forever,daemon=True);worker.start()
        try:
            with sync_playwright() as browser,tempfile.TemporaryDirectory(prefix="pr201-webgl-") as profile:
                executable=(os.environ.get("VALORIA_QA_WEBKIT") or browser.webkit.executable_path) if engine=="webkit" else find_browser(browser)
                need(executable and Path(executable).is_file(),"Missing installed "+engine+" browser")
                receipt.update(browserExecutable=str(executable),browserSha256=digest(Path(executable)),
                    playwright=version("playwright"),softwareRequested=software,sessions={})
                mobile_template = 'id="play"' not in (site/"index.html").read_text(encoding="utf-8-sig")
                receipt.update(mobileTemplateUserAgent=mobile_template,engine=engine,platform=sys.platform,physicalIphone=False)
                if engine=="webkit" and mobile_template:
                    stock=browser.webkit.launch(executable_path=str(executable))
                    try:
                        receipt["responsiveTemplateUA"]=stock.new_page().evaluate("navigator.userAgent")+" Mobile Android"
                    finally:stock.close()
                    # This suffix selects Unity Minimal's responsive layout on the desktop port.
                for second in (False,True):
                    run_session(browser,profile,"http://127.0.0.1:"+str(server.server_port),output,receipt,second,software,mobile_template,engine)
                need(all(not x["pageErrors"] and x.get("contextEvents")==[] and x["mainDocumentNavigations"]==1 for x in receipt["sessions"].values()),"Unexpected reload, uncaught page error, missing context trace, or lost context")
        finally:
            server.shutdown();worker.join()


def check_treasure_calendar(state,save,wait,click,snap,session):
    """Use only the two real portrait controls. Opening the calendar must not pay a reward."""
    def visible(key):
        point=(state.get("controls") or {}).get(key) or {}
        if ((state["width"],state["height"])!=(WIDTH,HEIGHT) or state["inWorld"] or
                state["narrative"] or state["selected"] or not point.get("enabled")):
            return None
        x,y=point["x"],point["y"]
        return (x,HEIGHT-y) if 0<x<WIDTH and 0<y<HEIGHT else None
    def press(key):
        wait(lambda:visible(key) is not None,"visible "+key)
        click(*visible(key))
    claims=save["DailyTreasures"]["TotalClaims"]
    press("treasureEntry")
    wait(lambda:state.get("treasureOpen") and visible("treasureClose"),"ordinary treasure calendar")
    snap("treasure-calendar","treasureCheckpoints")
    press("treasureClose")
    wait(lambda:not state.get("treasureOpen") and visible("treasureEntry"),"ordinary return from treasures")
    snap("treasure-return","treasureCheckpoints")
    need(save["DailyTreasures"]["TotalClaims"]==claims,"Opening the calendar granted a reward")
    session["treasureCalendarOpenedClosedWithoutClaim"]=True


def check_treasure_sessions(sessions):
    for phase in ("fresh","reopened"):
        session=sessions[phase]
        need(session.get("treasureEntryBuiltWithAllCues") and not session.get("treasureAudioError"),
             "Treasure UI/audio initialization failed in "+phase)
    need(sessions["reopened"].get("treasureCalendarOpenedClosedWithoutClaim"),
         "Missing a real post-reload treasure calendar interaction")


def main():
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--package",required=True,type=Path);p.add_argument("--output",required=True,type=Path)
    p.add_argument("--check-treasure-audio",action="store_true")
    p.add_argument("--engine",choices=("chromium","webkit"),default="chromium");p.add_argument("--source",required=True);a=p.parse_args()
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
        receipt["checkTreasureAudio"]=a.check_treasure_audio
        exercise(site,a.output,receipt,engine=a.engine)
        if a.check_treasure_audio:
            check_treasure_sessions(receipt["sessions"])
        need(measure(site)==measured,"Player package was modified during the exercise")
        receipt["status"]="OBSERVED"
    except Exception as exc:
        receipt["error"]=str(exc)
    finally:write(a.output/"playtest.json",receipt)
    return 0 if receipt["status"]=="OBSERVED" else 1

if __name__=="__main__":sys.exit(main())
