"""Replay a verified D3D11 capture. Use qrenderdoc --python with paths supplied by the operator."""
import hashlib
import json
import math
import sys
import os
from pathlib import Path

def progress(stage, **fields):
    # Flush milestones to a small independent file before expensive GPU calls.
    path=Path(os.environ["VALORIA_GPU_RESULT"]+".progress.ndjson")
    with path.open("a",encoding="utf-8") as f:
        f.write(json.dumps(dict(stage=stage,**fields))+"\n")

def measure(rd, controller, info):
    draws={}
    def visit(nodes):
        for node in nodes:
            if node.flags & rd.ActionFlags.Drawcall:
                draws[node.eventId]=node
            visit(node.children)
    visit(controller.GetRootActions())
    progress("draws",count=len(draws))
    if not draws:
        raise ValueError("Captured frame contains no draws")
    names={r.resourceId:r.name for r in controller.GetResources()}
    supported=controller.EnumerateCounters()
    counters=[c for c in (rd.GPUCounter.PSInvocations,rd.GPUCounter.EventGPUDuration) if c in supported]
    data={}
    progress("counters-start",count=len(counters))
    for row in (controller.FetchCounters(counters) if counters else []):
        if row.eventId not in draws:continue
        entry=data.setdefault(row.eventId,{})
        if row.counter==rd.GPUCounter.PSInvocations:
            if row.value.u64<2**64-1:entry["pixelShaderInvocations"]=row.value.u64
        elif row.value.d>=0 and math.isfinite(row.value.d):entry["replayGpuSeconds"]=row.value.d
    progress("counters-end")
    result=[]
    for tex in controller.GetTextures():
        if (tex.width,tex.height)!=(info["width"],info["height"]) or not tex.creationFlags & rd.TextureCategory.ColorTarget:continue
        event_ids={eid for eid,action in draws.items() if tex.resourceId in action.outputs}
        if not event_ids:continue
        target={"resource":str(tex.resourceId),"name":names.get(tex.resourceId,""),"drawEvents":sorted(event_ids),
                "samples":tex.msSamp,"format":tex.format.Name(),"pixels":[]}
        progress("attachment",resource=str(tex.resourceId),draws=len(event_ids))
        controller.SetFrameEvent(max(event_ids),True)
        for rx,ry in ((1,1),(3,1),(5,1),(1,3),(3,3),(5,3),(1,5),(3,5),(5,5)):
            x,y=tex.width*rx//6,tex.height*ry//6
            progress("pixel-start",resource=str(tex.resourceId),x=x,y=y)
            history=controller.PixelHistory(tex.resourceId,x,y,rd.Subresource(0,0,0),rd.CompType.Typeless)
            progress("pixel-end",resource=str(tex.resourceId),x=x,y=y)
            rows=[]
            for mod in history:
                if mod.eventId not in event_ids:continue
                rows.append({"event":mod.eventId,"fragment":mod.fragIndex,"passed":mod.Passed(),
                             "unboundPS":mod.unboundPS,"directShaderWrite":mod.directShaderWrite,
                             "depthFailed":mod.depthTestFailed,"stencilFailed":mod.stencilTestFailed,"discarded":mod.shaderDiscarded})
            target["pixels"].append({"x":x,"y":y,"sample":0,"observedRasterWrites":sum(1 for r in rows if
                r["passed"] and not r["unboundPS"] and not r["directShaderWrite"]),"history":rows})
        result.append(target)
    if not any(any(p["history"] for p in t["pixels"]) for t in result):
        raise ValueError("No real pixel history for any matched color target")
    return {"status":"SAMPLED_PIXEL_HISTORY","captureSha256":info["captureSha256"],"source":info["source"],
            "state":info["state"],"width":info["width"],"height":info["height"],"rdVersion":rd.GetVersionString(),
            "targets":result,"drawCounters":data,
            "scope":"Nine sample-zero pixels per matching attachment. Color attachments include intermediate/post passes. Counters are per draw, on replay. Do not sum attachments or extrapolate to the frame."}

def run():
    progress("script-start")
    import renderdoc as rd
    receipt=Path(os.environ["VALORIA_GPU_RECEIPT"])
    capture=Path(os.environ["VALORIA_GPU_CAPTURE"])
    output=Path(os.environ["VALORIA_GPU_RESULT"])
    info=json.loads(receipt.read_text(encoding="utf-8-sig"))
    if info["captureStatus"]!="PRIVATE_D3D11_CAPTURE" or info["api"]!="Direct3D11":raise ValueError("Not a captured D3D11 frame")
    digest=hashlib.sha256()
    with capture.open("rb") as f:
        for data in iter(lambda:f.read(1<<20),b""):digest.update(data)
    if digest.hexdigest()!=info["captureSha256"]:raise ValueError("Wrong capture hash")
    if output.exists():raise ValueError("Refusing to overwrite evidence")
    progress("capture-verified")
    handle=rd.OpenCaptureFile()
    try:
        if handle.OpenFile(str(capture),"",None)!=rd.ResultCode.Succeeded:raise ValueError("Could not open capture")
        progress("capture-opened")
        status,controller=handle.OpenCapture(rd.ReplayOptions(),None)
        if status!=rd.ResultCode.Succeeded:raise ValueError(str(status))
        progress("replay-opened")
        try:result=measure(rd,controller,info)
        finally:controller.Shutdown()
    finally:handle.Shutdown()
    with output.open("x",encoding="utf-8") as f:json.dump(result,f,indent=2)
    progress("completed")
def execute():
    standalone=os.environ.get("VALORIA_GPU_STANDALONE")=="1"
    started=False
    try:
        if standalone:
            import renderdoc as rd
            rd.InitialiseReplay(rd.GlobalEnvironment(),[])
            started=True
        run()
    except Exception as e:
        failed=Path(os.environ["VALORIA_GPU_RESULT"]+".failed")
        with failed.open("x",encoding="utf-8") as f:f.write(str(e))
    finally:
        if started:rd.ShutdownReplay()
    raise SystemExit()

# This file is the dedicated entry script, not a reusable imported module.
# Explicit environment guard also works in embedded Python's custom globals.
if os.environ.get("VALORIA_GPU_RESULT") or __name__=="__main__":
    execute()
