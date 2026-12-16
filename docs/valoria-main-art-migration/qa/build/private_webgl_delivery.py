"""Derive a private offline WebGL delivery from a hash-pinned Unity build."""
import argparse
import gzip
import hashlib
import importlib.util
from importlib.metadata import version
import json
from pathlib import Path
import re
import shutil
import struct
import tempfile
import zlib

from private_build import digest, measure

HERE = Path(__file__).resolve().parent
DEDUP = HERE / "deduplicate_exact_textures.py"
if not DEDUP.is_file():
    DEDUP = HERE.parents[3] / "tools/eldoria-private-beta/deduplicate_exact_textures.py"
DEDUP_SHA = "3cd73786ecb0a1f6fd6fdff2942d561902cfc156a7309c3c53993549ab6a5a9e"
CHUNK = 16 * 1024 * 1024
MAGIC = b"UnityWebData1.0\0"
DEPS = {"UnityPy":"1.25.4", "lz4":"4.4.5", "Brotli":"1.2.1"}


def require(ok, reason):
    if not ok:
        raise ValueError(reason)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def write(path, obj):
    path.write_bytes((json.dumps(obj, indent=2, sort_keys=True) + "\n").encode())


def sha(data):
    return hashlib.sha256(data).hexdigest()


def pump(src, dst, count):
    hash_ = hashlib.sha256()
    while count:
        block = src.read(min(count, 1024 * 1024))
        require(block, "Truncated Unity container")
        dst.write(block)
        hash_.update(block)
        count -= len(block)
    return hash_.hexdigest()


def members(file):
    with file.open("rb") as f:
        require(f.read(16) == MAGIC, "Missing UnityWebData1.0 header")
        end = struct.unpack("<I", f.read(4))[0]
        require(20 < end <= min(file.stat().st_size, 8*1024*1024), "Invalid Unity header length")
        result = []
        while f.tell() < end:
            off, size, n = struct.unpack("<III", f.read(12))
            require(0 < n <= end - f.tell(), "Invalid member name length")
            name = f.read(n).decode("utf-8")
            require(off >= end and off + size <= file.stat().st_size, "Invalid Unity member bounds")
            result.append((name, off, size))
        require(f.tell() == end and len({x[0] for x in result}) == len(result), "Duplicate Unity member")
        occupied = sorted((off, off + size) for _, off, size in result if size)
        require(all(a[1] <= b[0] for a,b in zip(occupied, occupied[1:])), "Overlapping Unity members")
        require(sum(name == "data.unity3d" for name,_,_ in result) == 1, "Expected one data.unity3d")
    return result, end


def decoded_file(source, dest):
    with source.open("rb") as f:
        signature = f.read(2)
    opener = gzip.open if signature == b"\x1f\x8b" else open
    with opener(source,"rb") as src, dest.open("xb") as out:
        shutil.copyfileobj(src,out,1024*1024)


def deduplicate(bundle, dest):
    require(__debug__, "Exact verifier requires Python assertions enabled")
    require(all(version(k) == v for k,v in DEPS.items()), "Pinned private packaging dependencies required: "+str(DEPS))
    require(digest(DEDUP) == DEDUP_SHA, "Canonical exact alias verifier changed")
    spec = importlib.util.spec_from_file_location("eldoria_exact_aliases",DEDUP)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    before = digest(bundle)
    try:
        module.apply(bundle,dest,before)
    except AssertionError as error:
        # This exact assertion follows the complete candidate scan. Every other
        # exception is a genuine verification failure and must propagate.
        if str(error) != "No safe exact texture aliases":
            raise
        return bundle, {"source_sha256":before,"candidate_sha256":before,
                        "removed_exact_texture_objects":0,"serialized_bytes_removed":0,
                        "aliases":[],"redirected":[],"unchanged_container":True}
    proof = read(dest/"integrity.json")
    output = dest/"data.unity3d"
    require(proof["source_sha256"] == before and proof["candidate_sha256"] == digest(output),
            "Exact alias bundle digest mismatch")
    aliases = proof["aliases"]
    require(len(aliases) == proof["removed_exact_texture_objects"] ==
            proof["original_objects"] - proof["all_objects_verified"], "Alias object count mismatch")
    require(proof["references_redirected"] == len(proof["redirected"]), "Redirect receipt mismatch")
    return output,proof


def assemble(original, selected, result):
    entries, head_size = members(original)
    offset = head_size
    header = bytearray(MAGIC + struct.pack("<I",head_size))
    for name,_,size in entries:
        n = name.encode()
        size = selected.stat().st_size if name == "data.unity3d" else size
        header.extend(struct.pack("<III",offset,size,len(n)) + n)
        offset += size
    require(len(header) == head_size, "Unity header not losslessly expressible")
    checks = {}
    with result.open("xb") as out, original.open("rb") as src:
        out.write(header)
        for name,pos,size in entries:
            if name == "data.unity3d":
                with selected.open("rb") as replacement:
                    checks[name] = pump(replacement,out,selected.stat().st_size)
            else:
                src.seek(pos)
                checks[name] = pump(src,out,size)
    actual,_ = members(result)
    require([x[0] for x in entries] == [x[0] for x in actual], "Unity member order changed")
    with result.open("rb") as src, open_null() as sink:
        for name,pos,size in actual:
            src.seek(pos)
            require(pump(src,sink,size) == checks[name], "Repacked member differs: "+name)
    return checks


def open_null():
    import os
    return open(os.devnull,"wb")


def chunks(decoded, player):
    parts = []
    dest = player/"payload-decoded"
    dest.mkdir()
    reconstructed = hashlib.sha256()
    with decoded.open("rb") as src:
        while block := src.read(CHUNK):
            p = dest/("part-%04d.gz"%len(parts))
            with p.open("xb") as out, gzip.GzipFile(fileobj=out,filename="",mode="wb",compresslevel=6,mtime=0) as enc:
                enc.write(block)
            restored = gzip.decompress(p.read_bytes())
            require(restored == block, "Delivery chunk failed re-read")
            reconstructed.update(restored)
            parts.append({"url":p.relative_to(player).as_posix(),"encoding":"gzip",
                          "decoded_bytes":len(block),"decoded_sha256":sha(block),"encoded_sha256":digest(p)})
    require(reconstructed.hexdigest() == digest(decoded), "Complete delivery reconstruction differs")
    return parts


def single(paths, suffix):
    found = [p for p in paths if p.startswith("Build/") and p.endswith(suffix)]
    require(len(found) == 1, "Expected one native "+suffix)
    return found[0]


def verified_input(raw, source, expected):
    require(re.fullmatch(r"[0-9a-f]{40}",source) and re.fullmatch(r"[0-9a-f]{64}",expected), "Invalid source/manifest hashes")
    require(digest(raw/"manifest.json") == expected, "Wrong original package manifest")
    m = read(raw/"manifest.json")
    require((m["source"],m["target"],m["status"]) == (source,"WebGL","PRIVATE_PACKAGE_VERIFIED"), "Unverified original Unity package")
    require("rawPackageManifestSha256" not in m, "Already transformed WebGL delivery")
    for path,k in [("packed-assets.json","packedSha256"),("web-build.json","receiptSha256")]:
        require(digest(raw/path) == m[k], "Raw build evidence differs: "+path)
    report,receipt = read(raw/"packed-assets.json"),read(raw/"web-build.json")
    require((report["source"],report["target"],report["unity"]) == (source,"WebGL",m["unityExpected"]) and
            m["packedRows"] == len(report["entries"]) > 0, "Wrong packed BuildReport")
    require(receipt["source_sha"] == source and receipt["scene"] == m["scene"], "Wrong raw Unity receipt")
    player = raw/"player"
    require(player.is_dir() and not player.is_symlink() and not any(p.is_symlink() for p in player.rglob("*")),
            "Invalid raw player tree")
    actual = measure(player)
    expected_files = {r["name"]:r for r in m["files"]}
    require(len(expected_files) == len(m["files"]) and expected_files == {r["name"]:r for r in actual["files"]}
            and actual["packageBytes"] == m["packageBytes"], "Raw player bytes differ from receipt")
    return m,expected_files


def build(raw, source, expected, output):
    raw,output = raw.resolve(),output.resolve()
    require(not output.exists() and not output.is_relative_to(raw) and not raw.is_relative_to(output), "Output must be fresh and separate")
    manifest,files = verified_input(raw,source,expected)
    input_player = raw/"player"
    data_name = single(files,".data.unityweb")
    framework,code = single(files,".framework.js.unityweb"),single(files,".wasm.unityweb")
    loader = single(files,".loader.js")
    reserved = {"build-manifest.json","private-webgl-transport.js"}
    require(not reserved.intersection(files) and not any(p.startswith("payload-decoded/") for p in files),
            "Raw package already contains a delivery adapter")
    output.parent.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="eldoria-webgl-delivery-",dir=output.parent) as temp:
        work = Path(temp)
        staged = work/"result"
        player = staged/"player"
        player.mkdir(parents=True)
        original = work/"raw-webdata.bin"
        decoded_file(input_player/data_name,original)
        entries,_ = members(original)
        bundle = work/"original.unity3d"
        _,pos,size = next(e for e in entries if e[0] == "data.unity3d")
        with original.open("rb") as src,bundle.open("xb") as dst:
            src.seek(pos)
            pump(src,dst,size)
        with bundle.open("rb") as f: require(f.read(8)==b"UnityFS\0","Unexpected raw asset bundle")
        selected,proof = deduplicate(bundle,work/"dedup")
        write(staged/"exact-dedup-integrity.json",proof)
        delivery = work/"delivered.bin"
        unity_members = assemble(original,selected,delivery)
        for name, row in files.items():
            if name == data_name: continue
            target = player/name
            target.parent.mkdir(parents=True,exist_ok=True)
            shutil.copyfile(input_player/name,target)
            require(digest(target) == row["sha256"],"Copied player member changed: "+name)
        transport = HERE/"private_webgl_transport.js"
        shutil.copyfile(transport,player/"private-webgl-transport.js")
        html = (player/"index.html").read_bytes()
        # Only the exact Unity instance call and one local script import change.
        require(len(re.findall(rb'\bcreateUnityInstance\s*\(',html)) == 1 and html.count(b"</head>") == 1,
                "Unsupported raw Unity entry point")
        html = html.replace(b"</head>",b'<script src="private-webgl-transport.js"></script></head>',1)
        html = re.sub(rb'\bcreateUnityInstance\s*\(', b'startPrivateEldoriaDelivery(createUnityInstance, ',html,count=1)
        (player/"index.html").write_bytes(html)
        decoded_parts = {data_name:chunks(delivery,player)}
        sizes = {data_name:delivery.stat().st_size}
        for name in [framework,code]:
            p = player/name
            with p.open("rb") as f:require(f.read(2)==b"\x1f\x8b","Expected canonical gzip "+name)
            decoded = gzip.decompress(p.read_bytes())
            sizes[name] = len(decoded)
            decoded_parts[name] = [{"url":name,"encoding":"gzip","decoded_bytes":len(decoded),"decoded_sha256":sha(decoded)}]
        write(player/"build-manifest.json",dict(revision="private-"+source[:12]+"-"+expected[:12],
              loader=loader,data=data_name,framework=framework,code=code,decoded_sizes=sizes,
              decoded_parts=decoded_parts,delivery_adapter="private-exact-unitywebdata-gzip-v1"))
        evidence = {"schema":1,"source":source,"rawPackageManifestSha256":expected,
                    "rawPackedReportSha256":manifest["packedSha256"],"rawBuildReceiptSha256":manifest["receiptSha256"],
                    "rawDataEncodedSha256":files[data_name]["sha256"],"rawDataDecodedSha256":digest(original),
                    "deliveredUnityWebDataSha256":digest(delivery),"deliveredUnityWebDataBytes":delivery.stat().st_size,
                    "deliveredContainerMembers":unity_members,"rawBundleSha256":proof["source_sha256"],
                    "deliveredBundleSha256":proof["candidate_sha256"],"exactAliasEvidenceSha256":digest(staged/"exact-dedup-integrity.json"),
                    "chunkManifestSha256":digest(player/"build-manifest.json"),"rawIndexSha256":files["index.html"]["sha256"],
                    "deliveredIndexSha256":digest(player/"index.html"),"transportSha256":digest(transport),
                    "packagerSha256":digest(Path(__file__)),"canonicalDedupScriptSha256":DEDUP_SHA,
                    "dependencyVersions":DEPS,"zlib":zlib.ZLIB_RUNTIME_VERSION,"copiedPlayerFiles":sorted(set(files)-{data_name,"index.html"}),
                    "textureProfileApplied":False,"newTextureCompression":False,"runtimeVerified":False,
                    "physicalIphoneVerified":False,"published":False}
        write(staged/"delivery-integrity.json",evidence)
        for name in ("web-build.json","packed-assets.json","manifest.json","integration-input-signature.txt","integration-input-manifest.txt","integration-result.json"):
            if (raw/name).is_file():shutil.copyfile(raw/name,staged/("raw-manifest.json" if name=="manifest.json" else name))
        m=dict(manifest)
        m.update(measure(player),rawPackageManifestSha256=expected,rawManifestSha256=expected,
                 packageStage="PRIVATE_EXACT_TEXTURE_DELIVERY",packedReportStage="RAW_UNITY_BUILD",
                 rawPackageBytes=manifest["packageBytes"],deliveryIntegritySha256=digest(staged/"delivery-integrity.json"))
        write(staged/"manifest.json",m)
        require(not output.exists(),"Private output concurrently created")
        staged.rename(output)


if __name__ == "__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("--raw-package",type=Path,required=True)
    p.add_argument("--source",required=True)
    p.add_argument("--raw-manifest-sha256",required=True)
    p.add_argument("--output",type=Path,required=True)
    args=p.parse_args()
    build(args.raw_package,args.source,args.raw_manifest_sha256,args.output)
