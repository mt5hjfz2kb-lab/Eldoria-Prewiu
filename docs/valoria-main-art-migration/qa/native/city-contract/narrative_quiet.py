"""Fail-closed story provenance for actual city framebuffer measurements."""
import base64


def narrative_quiet_trace(raw, samples):
    """Require one observed unobstructed state per frame and per level reload.
    Action counts are observed, not a gameplay contract (typewriter timing).
    The completed story-key sets can be compared on the matched player pair.
    """
    expected = {(width, level, state) for width in (390, 844)
                for level in range(1, 6)
                for state in ("reload", "overview", "bastion", "sawmill", "barracks", "granary", "stoneworks")}
    quiet, actions = {}, {}
    last_frame = -1
    for line in raw.splitlines():
        if not line.startswith(("VALORIA_CITY_QUIET ", "VALORIA_CITY_NARRATIVE_ACTION ")):
            continue
        tag, *parts = line.split()
        row = dict(part.split("=", 1) for part in parts)
        fields = {"width", "level", "state", "frame"}
        extra = ({"selected", "actions", "quietFrames", "seen"} if tag.endswith("_QUIET")
                 else {"action", "speaker64"})
        if len(parts) != len(row) or set(row) != fields | extra:
            raise ValueError("Malformed narrative observation")
        key = (int(row["width"]), int(row["level"]), row["state"])
        frame = int(row["frame"])
        if key not in expected or key in quiet or frame < last_frame:
            raise ValueError("Unexpected, duplicate or out-of-order narrative state")
        last_frame = frame
        previous = actions.setdefault(key, [])
        if tag.endswith("_ACTION"):
            if int(row["action"]) != len(previous) + 1 or len(previous) >= 40:
                raise ValueError("Missing or repeated canonical narrative action")
            previous.append({"frame": frame, "speaker": base64.b64decode(row["speaker64"], validate=True).decode("utf-8")})
            continue
        seen = row["seen"].split(",") if row["seen"] else []
        if not seen or len(seen) != len(set(seen)) or int(row["quietFrames"]) < 3 or int(row["actions"]) != len(previous):
            raise ValueError("Incomplete unobstructed narrative observation")
        width, level, state = key
        if state == "reload":
            if row["selected"]:
                raise ValueError("Narrative reload retained a selection")
        else:
            height = 844 if width == 390 else 390
            sample = samples["real-unity-contract-"+str(level)+"-"+state+"-"+str(width)+"x"+str(height)]
            if sample["frame"] < frame or (sample["selected"] or "") != row["selected"]:
                raise ValueError("Narrative observation and captured frame differ")
        quiet[key] = {"frame": frame, "selected": row["selected"], "seen": seen,
                      "quietFrames": int(row["quietFrames"]), "actions": previous}
    if set(quiet) != expected:
        raise ValueError("Missing unobstructed city states: "+str(sorted(expected-set(quiet))))
    return {"/".join(map(str, key)): value for key, value in quiet.items()}


def compare_narrative(left, right):
    """Compare completed story state, not asynchronous text-reveal click counts."""
    if left.keys() != right.keys() or len(left) != 70:
        raise ValueError("Unmatched narrative state matrix")
    for key in left:
        a, b = left[key], right[key]
        if a['selected'] != b['selected'] or set(a['seen']) != set(b['seen']):
            raise ValueError("Narrative or selection contract differs: " + key)
    return {"status": "MATCHED_COMPLETED_STORY_STATE", "observations": len(left)}
