"""Validate a native Unity city bake against its pre-bake text scene."""
import argparse
import hashlib
import json
import re
from pathlib import Path

HEADER = re.compile(r"^--- !u!(\d+) &(-?\d+)(?: stripped)?\n", re.M)
ROOTS = {1998548337:2,1590401695:2,126412279:6,2026306124:3,2065097092:7}
PREFABS = {"bastion-v","aserradero-v","cuartel-v","granero-v","cantera-v","stoneworks-base","granary"}

def must(condition, why):
    if not condition:
        raise ValueError(why)

def read(path):
    text = path.read_text(encoding="utf-8-sig")
    marks = list(HEADER.finditer(text))
    return {int(m[2]):(int(m[1]),text[m.end():marks[i+1].start() if i+1<len(marks) else None])
            for i,m in enumerate(marks)}

def field(body, name):
    match = re.search(r"^  "+name+r": \{fileID: (-?\d+)\}",body,re.M)
    return int(match[1]) if match else None

def owner_map(parts):
    return {n:field(body,"m_GameObject") for n,(_,body) in parts.items()}

def script(body):
    m = re.search(r"^  m_Script: \{fileID: 11500000, guid: (\w+),",body,re.M)
    return m[1] if m else None

def descendants(parts, root):
    trans = {n:field(body,"m_GameObject") for n,(t,body) in parts.items() if t in (4,224)}
    sub = {n for n,g in trans.items() if g==root}
    while True:
        parents = {n for n in trans if field(parts[n][1],"m_Father") in sub}
        if parents<=sub: return {trans[n] for n in sub}
        sub.update(parents)

def normalize_old(body, introduced, removed):
    lines=[]
    for line in body.splitlines():
        pointer=re.fullmatch(r"  - (?:component: )?\{fileID: (-?\d+)\}",line)
        if pointer and int(pointer[1]) in introduced|removed: continue
        lines.append(line)
    # Unity writes the empty Transform.children list inline.
    return "\n".join(lines).replace("  m_Children: []","  m_Children:")

def guid(path):
    return re.search(r"^guid: (\w+)",path.read_text(),re.M)[1]

def verify_lighting(before,after,art):
    source_guid="6edb5fc6af13c8847b361eabe53f6c1c"
    output=art/"CityBakedLighting.asset"
    digest=hashlib.sha256(output.read_bytes()).hexdigest()
    must(digest=="d44f85afd7a4a3707293cf091c961451c204a29387de8744af57442d0fa683c5",
         "Baked lighting bytes differ beyond the verified scene backlink")
    line="  m_LightingDataAsset: {fileID: 112000000, guid: %s, type: 2}"
    original=line%source_guid
    replacement=line%guid(Path(str(output)+".meta"))
    must(before.splitlines().count(original)==1 and after.splitlines().count(replacement)==1,
         "Lighting asset reference mismatch")
    return after.replace(replacement,original)

def audit_scene(before,scene):
    a,b=read(before),read(scene)
    folder=scene.parent
    painted=guid(folder/"ValoriaPaintedBuilding.cs.meta")
    catalog=guid(folder/"ValoriaCityModelPaint.cs.meta")
    old_owner=owner_map(a)
    roots={r:descendants(a,r) for r in ROOTS}
    old=set(a)-set(b)
    new=set(b)-set(a)
    removed=set()
    for r,group in roots.items():
        components=[n for n,(t,_) in a.items() if t in (23,33) and old_owner[n] in group]
        must(len(components)==2*ROOTS[r], f"Unexpected source geometry at {r}")
        removed.update(components)
    # Unity can reuse a deleted component's scene-local fileID on the same
    # GameObject. Validate both identities and their only inbound references.
    shared=set(a)&set(b)
    recycled={n for n in shared if a[n][0]!=b[n][0]}
    for n in recycled:
        owner=old_owner[n]
        must(n in removed and owner in ROOTS and b[n][0]==114 and
             script(b[n][1])==painted and field(b[n][1],"m_GameObject")==owner,
             f"Unapproved component identity change {n}")
        ref=re.compile(r"\{fileID: "+str(n)+r"\}")
        expected=f"  - component: {{fileID: {n}}}"
        for parts in (a,b):
            refs=[(key,line) for key,(_,body) in parts.items()
                  for line in body.splitlines() if ref.search(line)]
            must(refs==[(owner,expected)],f"Unexpected inbound binding to recycled fileID {n}")
    old.update(recycled)
    new.update(recycled)
    shared.difference_update(recycled)
    must(old==removed,f"Unexpected removal or residual references: {old^removed}")
    env=json.loads(Path(__file__).with_name("environment.json").read_text())
    art=folder/"ValoriaCityPaint"
    render_inputs={x["renderer"]:x["texture"]+".mat" for x in env}
    render_inputs.update({718051767:"OrganicCobbleRoad-paving.mat",2081606698:"DistrictPaving-paving.mat",1279767840:"DistrictPaving-paving.mat"})
    filters={x["filter"]:"env-"+str(x["renderer"])+".asset" for x in env}
    foliage=json.loads(Path(__file__).with_name("city-foliage.json").read_text())["groups"]
    group_materials={g["renderer"]:[tex+".mat" for tex in g["textures"]] for g in foliage}
    filters.update({g["filter"]:"env-"+str(g["renderer"])+".asset" for g in foliage})
    for n in shared:
        t,prev=a[n]; nt,cur=b[n]
        must(t==nt,f"Object type changed {n}")
        if n==3 and t==157:
            cur=verify_lighting(prev,cur,art)
        if t in (1,4,224):
            prev=normalize_old(prev,new,old); cur=normalize_old(cur,new,old)
        if n in render_inputs or n in group_materials:
            pattern=r"(?m)^  m_Materials:\n(?:  - \{fileID: [^\n]+\}\n)+"
            region=re.search(pattern,cur)
            must(region is not None,"Renderer missing material slots")
            actual=re.findall(r"guid: (\w+)",region[0])
            if n in group_materials:
                expected=[guid(art/(name+".meta")) for name in group_materials[n]]
                must(actual==expected,"Grouped foliage material slots changed")
            else:
                material=guid(art/(render_inputs[n]+".meta"))
                must(set(actual)=={material},"Invalid environment material")
            prev=re.sub(pattern,"",prev);cur=re.sub(pattern,"",cur)
        if n in filters or n in {1423032817,1423032818}:
            name="m_Mesh" if n in filters else "m_TerrainData"
            path=filters.get(n,"CityGround.asset")
            pattern=r"(?m)^  "+name+r": \{fileID: [^\n]+\}\n"
            ref=re.search(pattern,cur)
            must(ref is not None and guid(art/(path+".meta")) in ref[0],"Unexpected geometry/data asset")
            prev=re.sub(pattern,"",prev);cur=re.sub(pattern,"",cur)
        must(prev==cur,f"Existing serialized object changed {n}, type {t}")
    new_gos={n for n in new if b[n][0]==1}
    must(len(new_gos)==5,"Expected one visual per static city root")
    seen=set()
    counts={painted:0,catalog:0}
    for n in new:
        t,body=b[n]
        if t==114:
            k=script(body)
            must(k in counts,"Unexpected new scene behaviour")
            counts[k]+=1
            if k==painted:seen.add(field(body,"m_GameObject"))
        elif t in (4,23,33):must(field(body,"m_GameObject") in new_gos,"New geometry on unaudited object")
        else:must(t==1,f"New nonvisual object type {t}")
    must(seen==set(ROOTS) and counts=={painted:5,catalog:1},"Invalid city paint bindings")
    return dict(scene=str(scene),sourceRenderersRetired=20,sourceFiltersRetired=20,
                existingSerializedObjectsCompared=len(shared),recycledSceneFileIDs=sorted(recycled),
                preservedMeshColliders=[1998548339,1623036210],comparedRoots=sorted(ROOTS),
                environmentMeshSlots=len(filters),pavingSurfaces=3,terrainHeightAndHolesCheckedByNativeBake=True)


def audit_prefabs(folder):
    painted=guid(folder/"ValoriaPaintedBuilding.cs.meta")
    prefab_dir=folder/"Resources/ValoriaPaintedCity"
    prefabs={p.stem:p for p in prefab_dir.glob("*.prefab")}
    for name,file in {"granary":"Granary","stoneworks-base":"StoneWorkshop"}.items():
        path=folder/"Resources/BastionIII/Granary"/(file+".prefab")
        must(path.is_file() and name not in prefabs,"Missing or duplicated canonical III artwork")
        prefabs[name]=path
    for key in ("bastion-v","aserradero-v","cuartel-v","granero-v","cantera-v"):
        model=folder/"Resources/BastionIVV/Models"/(key+".prefab")
        archive=folder/"RetiredCityModels"/(key+".glb")
        must(model.is_file() and not model.with_suffix(".glb").exists() and archive.is_file() and key not in prefabs,"Ambiguous V model "+key)
        prefabs[key]=model
    must(set(prefabs)==PREFABS,"Unexpected dynamic prefabs")
    for name,path in prefabs.items():
        parts=read(path); types=[t for t,_ in parts.values()]
        must(set(types)<={1,4,23,33,114},name+" contains functional component")
        must(all(types.count(t)==1 for t in (23,33,114)),name+" visual duplication")
        must(all(script(body)==painted for t,body in parts.values() if t==114),name+" unknown presenter")
    return sorted(prefabs)


def run(before,scene,out):
    record=audit_scene(before,scene)
    record["dynamicVisualPrefabs"]=audit_prefabs(scene.parent)
    out.write_text(json.dumps(record,indent=2)+"\n")
    return record

if __name__=="__main__":
    parser=argparse.ArgumentParser()
    for name in ("before","scene","out"):parser.add_argument(name,type=Path)
    args=parser.parse_args()
    print(run(args.before,args.scene,args.out))
