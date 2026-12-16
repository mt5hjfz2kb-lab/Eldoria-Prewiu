"""Prepare Main's real WebGL terrain input using the pinned scene, collider and routes."""
import contextlib
from pathlib import Path
import re
import shutil
import struct
import xml.etree.ElementTree as ET

TAPE = "Assets/Eldoria/World4XCanon/Resources/World4X/Blender/RuntimeTerrainQueries.bytes"
CASE = "Eldoria.Tests.ValoriaTerrainTapeObservation.ObserveTerrain"

def evidence(xml, log, phase, count):
    cases = ET.parse(xml).getroot().findall(".//test-case")
    if len(cases) != 1 or cases[0].get("fullname") != CASE or cases[0].get("result") != "Passed":
        raise ValueError("Incomplete real terrain PlayMode result in "+phase)
    diagnostic = log.read_text(encoding="utf-8",errors="replace")
    marker = ("BAKED",) if phase == "bake" else ("TAPE","PARITY")
    for kind in marker:
        suffix = {"BAKED":r" bytes=\d+", "TAPE":" runtime_cooking=0", "PARITY":" exact_source_responses=1"}[kind]
        matches = re.findall(r"(?m)^ELDORIA_TERRAIN_QUERY_"+kind+r" count=(\d+)"+suffix+r"\s*$",diagnostic)
        if {int(n) for n in matches} != {count}:
            raise ValueError("Expected native terrain "+kind+" count "+str(count)+" in "+phase)

def header(path):
    with path.open("rb") as stream:
        magic, vertices, indices, x, y, z, count = struct.unpack("<IiQ3fi",stream.read(32))
    if magic != 0x45545131 or vertices <= 0 or indices <= 0 or count <= 10000 or path.stat().st_size < 32+17*count:
        raise ValueError("Incomplete canonical terrain tape")
    return count

@contextlib.contextmanager
def prepared(root, project, out, unity, env, run_command, digest, manifest):
    here = Path(__file__).resolve().parent
    target = project/TAPE
    meta = Path(str(target)+".meta")
    if target.exists() or meta.exists():
        raise ValueError("Unexpected existing terrain input in the disposable checkout")
    test_dir = project/"Assets/Eldoria/Tests/PlayMode"
    sources = [here.parent/"tests/RegionParityObservation.cs", here/"ValoriaTerrainTapeObservation.cs"]
    if any((test_dir/(s.name+suffix)).exists() for s in sources for suffix in ("",".meta")):
        raise ValueError("Existing terrain measurement fixture")
    with contextlib.ExitStack() as cleanup:
        for path in (target,meta):
            cleanup.callback(path.unlink,missing_ok=True)
        with contextlib.ExitStack() as tests:
            for source in sources:
                fixture = test_dir/source.name
                shutil.copyfile(source,fixture)
                tests.callback(fixture.unlink,missing_ok=True)
                tests.callback(Path(str(fixture)+".meta").unlink,missing_ok=True)
            result = {}
            for phase in ("bake","replay"):
                directory = out/("terrain-"+phase)
                directory.mkdir()
                xml,log = directory/"test.xml",out/("terrain-"+phase+".log")
                runtime_env = dict(env, VALORIA_GAMEPLAY_PROBE="1", VALORIA_QA_REGION_PARITY=str(directory),
                                   ELDORIA_BAKE_TERRAIN_QUERIES=str(int(phase=="bake")),
                                   ELDORIA_VALIDATE_TERRAIN_RAYCAST=str(int(phase=="replay")))
                run_command([unity,"-batchmode","-force-d3d11","-buildTarget","Win64","-projectPath",project,
                             "-runTests","-testPlatform","PlayMode","-testFilter",CASE,"-testResults",xml,"-logFile",log],
                            root,runtime_env)
                if phase=="bake":
                    raw = directory/"terrain.bytes"
                    count = header(raw)
                    shutil.copyfile(raw,target)
                evidence(xml,log,phase,count)
                result[phase] = {k:digest(directory/k) for k in ("grid.bin","routes.bin","test.xml")}
        if any(result["bake"][k] != result["replay"][k] for k in ("grid.bin","routes.bin")) or digest(target) != digest(raw):
            raise ValueError("Terrain grid, march routes or tape changed during replay")
        asset_hash = digest(target)
        manifest["terrainQueries"] = dict(path=TAPE,sha256=asset_hash,queryCount=count,passes=result)
        yield
        if digest(target) != asset_hash:
            raise ValueError("Terrain tape changed during packaging")
