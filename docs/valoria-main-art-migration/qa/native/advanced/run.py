"""Capture advanced fixture states with Main's production Vigilia canvas and PNG writer."""
import importlib.util
import json
import os
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
spec = importlib.util.spec_from_file_location("valoria_native_runner", HERE.parent / "run.py")
native = importlib.util.module_from_spec(spec)
spec.loader.exec_module(native)
SUITE = "advanced"
LABELS = ("city-level-4", "city-level-5", "bastion-before-priority", "council-before-priority", "objective-expanded",
          "world-preset-2", "world-preset-1", "world-preset-0", "three-active-marches", "regional-boar", "regional-spawnling")
SIZES = ("390x844", "844x390")
fixture = dict(native.SUITES["destinations"])
fixture["expected"] = [f"real-unity-{label}-{size}" for label in LABELS for size in SIZES]
native.SUITES = {SUITE: fixture}
native.CITY_STATES = {SUITE: {f"real-unity-city-level-{level}-{size}": level
                              for level in (4, 5) for size in SIZES}}
patch_writer = native.patched


def once(data, old, new):
    if data.count(old) != 1:
        raise ValueError("The original Unity fixture has changed at " + old[:75].decode())
    return data.replace(old, new)


# Historical Main's editor fixture dispatches Click without Down/Up, unlike
# the current candidate. RoyalButton requires an owned press and release.
# Adapt only that exact legacy fixture at disposable staging time; never
# mutate the runtime, narrative state, first-hit gate or completion assertions.
LEGACY_POINTER = "                var handler=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);\n                Need(ExecuteEvents.Execute<IPointerClickHandler>(handler,data,\n                    ExecuteEvents.pointerClickHandler),\"Actual mail first hit has no click handler\");".encode("utf-8")
COMPLETE_POINTER = "                var handler=ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject);\n                // Native input must exercise the same Down -> Up -> Click\n                // state machine as the player. RoyalButton deliberately\n                // rejects a standalone pointerClick (no ready press).\n                data.button=PointerEventData.InputButton.Left;\n                data.pointerId=-1;\n                data.pressPosition=data.position;\n                data.pointerCurrentRaycast=hits[0];\n                data.pointerPressRaycast=hits[0];\n                data.pointerPress=handler;\n                data.rawPointerPress=hits[0].gameObject;\n                data.eligibleForClick=true;\n                Need(ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)==handler &&\n                     ExecuteEvents.GetEventHandler<IPointerUpHandler>(hits[0].gameObject)==handler,\n                     \"First-hit target must own the full native pointer sequence: \"+button.name);\n                Need(ExecuteEvents.Execute<IPointerDownHandler>(handler,data,ExecuteEvents.pointerDownHandler),\n                     \"Actual first hit rejected pointer down: \"+button.name);\n                Need(ExecuteEvents.Execute<IPointerUpHandler>(handler,data,ExecuteEvents.pointerUpHandler),\n                     \"Actual first hit rejected pointer up: \"+button.name);\n                Need(button && button.isActiveAndEnabled && button.IsInteractable(),\n                     \"Actual pointer target disappeared before click: \"+button.name);\n                Need(ExecuteEvents.Execute<IPointerClickHandler>(handler,data,\n                    ExecuteEvents.pointerClickHandler),\"Actual mail first hit has no click handler\");".encode("utf-8")


def ensure_pointer_contract(data, target):
    if target not in ("main", "integration"):
        raise ValueError("Missing or unsupported advanced capture TARGET")
    start = b"static void ClickActualMailControl("
    end = b"static Screen Capture("
    if data.count(start) != 1 or data.count(end) != 1:
        raise ValueError("Missing or ambiguous native pointer fixture boundary")
    a, b = data.index(start), data.index(end)
    if a >= b:
        raise ValueError("Reversed native pointer fixture boundary")
    method = data[a:b]
    newline = b"\r\n" if b"\r\n" in method else b"\n"
    old = LEGACY_POINTER.replace(b"\n", newline)
    full = COMPLETE_POINTER.replace(b"\n", newline)
    markers = (b"IPointerDownHandler>", b"IPointerUpHandler>",
               b"data.eligibleForClick=true;")
    if b".onClick.Invoke(" in method:
        raise ValueError("Native pointer fixture must not directly invoke onClick")
    if method.count(full) == 1 and all(method.count(x) == n
                                       for x, n in zip(markers, (2, 2, 1))):
        return data
    if target != "main" or method.count(old) != 1 or any(x in method for x in markers):
        raise ValueError("Unexpected native pointer fixture: do not guess at gesture repair")
    return data[:a] + once(method, old, full) + data[b:]


# Main's owner-approved close uses a transparent root hit Image and a
# non-raycast painted child as targetGraphic. Its historical editor predicate
# incorrectly equates the tint graphic with the input surface.
LEGACY_CLOSE_SURFACE = b"""            Need(button.targetGraphic && button.targetGraphic.raycastTarget,
                "Actual mail control lost its configured pointer input after activation: "+button.name);"""
MAIN_CLOSE_SURFACE = b"""            if(button==ui.BuildingClose)
            {
                var root=button.GetComponent<Image>();
                var paint=button.targetGraphic as Image;
                var sprite=Resources.Load<Sprite>("VigiliaArt/OwnerControls/close_medallion");
                Need(root && root.isActiveAndEnabled && root.raycastTarget &&
                     paint && paint.isActiveAndEnabled && !paint.raycastTarget &&
                     paint.transform.parent==button.transform &&
                     paint.sprite==sprite && sprite,
                     "Actual historical close lost its separate root hit surface or approved paint");
            }
            else
                Need(button.targetGraphic && button.targetGraphic.raycastTarget,
                    "Actual mail control lost its configured pointer input after activation: "+button.name);"""


def ensure_main_close_surface(data, target):
    if target not in ("main", "integration"):
        raise ValueError("Missing or unsupported advanced capture TARGET")
    if target == "integration":
        return data
    start = b"static void ClickActualMailControl("
    end = b"static Screen Capture("
    if data.count(start) != 1 or data.count(end) != 1:
        raise ValueError("Missing or ambiguous native pointer fixture boundary")
    a, b = data.index(start), data.index(end)
    if a >= b:
        raise ValueError("Reversed native pointer fixture boundary")
    method = data[a:b]
    newline = b"\r\n" if b"\r\n" in method else b"\n"
    old = LEGACY_CLOSE_SURFACE.replace(b"\n", newline)
    new = MAIN_CLOSE_SURFACE.replace(b"\n", newline)
    if method.count(new) == 1 and method.count(old) == 0:
        return data
    # This is deliberately limited to the known Main fixture, not a generic
    # exception for missing input on arbitrary buttons or on the candidate.
    return data[:a] + once(method, old, new) + data[b:]


def instrument(data, suite):
    target = os.environ.get("TARGET")
    data = ensure_pointer_contract(data, target)
    data = ensure_main_close_surface(data, target)
    data = patch_writer(data, suite)
    # Compare each requested viewport using the canonical capture refresh,
    # after applying its aspect. Preserve the observed natural camera angle
    # in the log; production input/transition tests remain separate.
    aspect = b"                camera.aspect=width/(float)height;"
    settle = b"""
                if (name.StartsWith("world-preset-",StringComparison.Ordinal) && host.InWorld)
                {
                    var region=UnityEngine.Object.FindFirstObjectByType<global::Eldoria.World4XCanon.RegionOneCanonicalLandscape>();
                    Need(region && region.IsReady,"Canonical region missing before matched capture.");
                    Debug.Log("VALORIA_MATCHED_CAMERA_BEFORE "+name+" "+width+"x"+height+
                        " tilt="+host.WorldNavigation.tilt+" zoom="+camera.orthographicSize+
                        " heading="+host.WorldNavigation.heading);
                    region.RefreshForCapture();
                    // At the regional preset, the real resource center is
                    // inside both archived viewport apertures. Test the
                    // production pick ray, not only component metadata.
                    if(name=="world-preset-1")
                    {
                        var meat=host.WorldRoot.GetComponentsInChildren<global::Eldoria.Presentation.WorldHotspot>(true)
                            .Single(x=>x.Id=="meat-valoria");
                        var collider=meat.GetComponent<BoxCollider>();
                        Need(collider && collider.enabled && meat.gameObject.activeInHierarchy,
                            "Meat reserve unavailable in the regional fixture.");
                        Physics.SyncTransforms();
                        var pixel=camera.WorldToScreenPoint(collider.bounds.center);
                        var point=new Vector2(pixel.x,pixel.y);
                        Need(pixel.z>camera.nearClipPlane && pixel.z<camera.farClipPlane &&
                             camera.pixelRect.Contains(point),"Meat reserve outside the regional capture aperture.");
                        var picked=host.Pick(point);
                        if(picked!=meat)
                        {
                            var pickCamera=host.PlayerCamera;
                            Debug.Log("VALORIA_MEAT_PICK_FAIL frame="+Time.frameCount+
                                " resolved="+(picked?picked.Id:"<null>")+" inWorld="+host.InWorld+
                                " capture="+width+"x"+height+" screen="+UnityEngine.Screen.width+"x"+UnityEngine.Screen.height+
                                " point="+point.ToString("F6")+" sameCamera="+(pickCamera==camera)+
                                " targetLayer="+collider.gameObject.layer+" targetCenter="+collider.bounds.center.ToString("F6")+
                                " targetSize="+collider.bounds.size.ToString("F6")+" triggers="+Physics.queriesHitTriggers);
                            if(pickCamera)
                            {
                                var pickRay=pickCamera.ScreenPointToRay(point);
                                var pickHits=Physics.RaycastAll(pickRay,pickCamera.farClipPlane,1<<8)
                                    .OrderBy(x=>x.distance).ToArray();
                                bool directHit=collider.Raycast(pickRay,out var targetHit,pickCamera.farClipPlane);
                                Debug.Log("VALORIA_MEAT_PICK_RAY origin="+pickRay.origin.ToString("F6")+
                                    " direction="+pickRay.direction.ToString("F6")+" far="+pickCamera.farClipPlane+
                                    " cameraRect="+pickCamera.pixelRect+" hits="+pickHits.Length+
                                    " targetDirectHit="+directHit+" targetDistance="+(directHit?targetHit.distance:-1f));
                                for(int i=0;i<Math.Min(12,pickHits.Length);i++)
                                {
                                    var hit=pickHits[i];
                                    var direct=hit.collider.GetComponent<global::Eldoria.Presentation.WorldHotspot>();
                                    var parent=hit.collider.GetComponentInParent<global::Eldoria.Presentation.WorldHotspot>();
                                    Debug.Log("VALORIA_MEAT_PICK_HIT index="+i+" distance="+hit.distance+
                                        " collider="+hit.collider.name+" direct="+(direct?direct.Id:"<null>")+
                                        " parent="+(parent?parent.Id:"<null>")+
                                        " acceptedWorldChild="+(direct && direct.transform.IsChildOf(host.WorldRoot.transform))+
                                        " trigger="+hit.collider.isTrigger);
                                }
                            }
                        }
                        Need(picked==meat,"Canonical world pick did not return meat-valoria.");
                        // Main 46529020948, artifact 15432691560: same fixture, targets and camera.
                        bool portrait=width<height;
                        var boar=host.FindTarget("region1:boar:016");
                        var city=host.FindTarget("valoria-map-city");
                        Need(boar && city,"Missing original regional targets.");
                        void CheckInputBounds(global::Eldoria.Presentation.WorldHotspot target,Vector3 centre,Vector3 size)
                        {
                            var bounds=target.GetComponent<BoxCollider>().bounds;
                            Need(Vector3.Distance(bounds.center,centre)<.15f && Vector3.Distance(bounds.size,size)<.15f,
                                "Original regional bounds differ: "+target.Id+" centre="+bounds.center+" size="+bounds.size);
                        }
                        CheckInputBounds(meat,new Vector3(946,5.08394f,30),new Vector3(7,4,5));
                        CheckInputBounds(boar,new Vector3(940,portrait?25.23922f:9.99237f,-62),
                            portrait?new Vector3(25.31445f,45.07298f,78.98714f):new Vector3(12,14.57930f,25.54916f));
                        CheckInputBounds(city,new Vector3(1022.67664f,16.13398f,36.58326f),
                            new Vector3(53.50049f,26.28265f,53.86524f));
                        void CheckTouch(Vector3 ground,string expected)
                        {
                            var projected=camera.WorldToScreenPoint(ground);
                            Vector2 pixelPoint=new Vector2(projected.x,projected.y);
                            Need(camera.pixelRect.Contains(pixelPoint),"Reference touch outside regional aperture.");
                            var actual=host.Pick(pixelPoint);
                            Need(actual && actual.Id==expected,"Main touch parity: expected "+expected+
                                " at "+ground+", got "+(actual?actual.Id:"none"));
                        }
                        CheckTouch(collider.bounds.center+camera.transform.up*.5f,"meat-valoria");
                        var boarBounds=boar.GetComponent<BoxCollider>().bounds;
                        CheckTouch(boarBounds.center,"region1:boar:016");
                        CheckTouch(boarBounds.center-camera.transform.right*boarBounds.size.x*.125f,"region1:boar:016");
                        // The original portrait fixture's quarry overlaps the city centre.
                        // Verify the canonical first hit, plus the clear city taps in landscape.
                        var cityBounds=city.GetComponent<BoxCollider>().bounds;
                        CheckTouch(cityBounds.center,portrait?"quarry-valoria":"valoria-map-city");
                        CheckTouch(cityBounds.center+camera.transform.right*cityBounds.size.x*.1f,
                            portrait?"quarry-valoria":"valoria-map-city");
                        Debug.Log("VALORIA_MEAT_PICK_PASS "+width+"x"+height+" pixel="+point);
                    }
                    Debug.Log("VALORIA_MATCHED_CAMERA_AFTER "+name+" "+width+"x"+height+
                        " tilt="+host.WorldNavigation.tilt+" zoom="+camera.orthographicSize+
                        " heading="+host.WorldNavigation.heading);
                }
"""
    data = once(data, aspect, aspect + settle.replace(b"\n", b"\r\n" if b"\r\n" in data else b"\n"))
    insertion = b"        static void CaptureRealDestinations()"
    marker = b"                    CaptureRealDestinations();"
    newline = b"\r\n" if b"\r\n" in data else b"\n"
    extra = (HERE / "AdvancedFrames.cs.inc").read_bytes().replace(b"\r\n", b"\n").replace(b"\n", newline)
    data = once(data, insertion, extra + newline + insertion)
    start = data.index(marker)
    end = data.index(b"EditorApplication.Exit(0);", start) + len(b"EditorApplication.Exit(0);")
    data = once(data, data[start:end], b"                    host.StartCoroutine(AdvancedGuard());")
    writer = (native.RECORD + "(full,camera,width,height);").encode()
    city = b"""
                if (name=="city-level-5" || name=="objective-expanded")
                    VerifyObjectiveInk(ui,camera,rt,texture);
                if (name=="three-active-marches")
                    VerifyExpeditionInk(ui,camera,rt,texture,width,height);
                if (name.StartsWith("city-level-",StringComparison.Ordinal))
                    global::EldoriaCityBaselineSnapshot.Capture(Path.Combine(
                        Environment.GetEnvironmentVariable("VALORIA_MIGRATION_OUTPUT"),"advanced"),
                        Path.GetFileNameWithoutExtension(full));
"""
    return once(data, writer, writer + city)


validate_frames = native.validate


def validate(folder, suite_name, source, unity_version):
    result = validate_frames(folder, suite_name, source, unity_version)
    # Retired Royal controls can remain enabled beneath a disabled Canvas. Keep
    # candidate controls and owning Canvas evidence for subsequent input review.
    observations = []
    for size in SIZES:
        state = "real-unity-bastion-before-priority-" + size
        path = folder / (state + ".inventory.json")
        if not path.exists():
            continue
        report = json.loads(path.read_text(encoding="utf-8-sig"))
        observations.append({"state": state, "councilNamedControls": [
            row["path"] for row in report["controls"]
            if "council" in row["path"].lower() or "consejo" in row["path"].lower()],
            "enabledCanvases": [row["path"] for row in report["canvases"]
                                if row["activeInHierarchy"] and row["enabled"]]})
    result["councilObservations"] = observations
    result["councilInputParity"] = "Fixture completed genuine first-hit Down-Up-Click and gateway priority commit; compare Main/integration control inventories separately"
    result["provenance"] = "Disposable seeded Main states; canonical Vigilia UI; three real gateway commands plus two preparations."
    return result


native.validate = validate
native.patched = instrument

if __name__ == "__main__":
    sys.exit(native.main())
