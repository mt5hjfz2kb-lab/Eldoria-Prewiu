"""Read-only selected-building rotation evidence from a real WebGL player."""
import math
import struct

SIZES = ((390, 844), (844, 390), (390, 844))
LABELS = ("portrait-before", "landscape", "portrait-return")


def identity(frame, save):
    if not frame.get("ready") or frame.get("inWorld") or frame.get("narrative"):
        raise ValueError("Expected the ready, unobstructed city")
    if (frame.get("bastion"), frame.get("sawmill"), frame.get("selected")) != (1, 0, "sawmill"):
        raise ValueError("Expected the original unbuilt sawmill selected at Bastion I")
    if (frame.get("clock"), frame.get("timeScale")) != ("SystemClock", 1):
        raise ValueError("Unexpected production clock")
    if not save.get("PlayerId") or not save.get("PlayerName") or not frame.get("objective"):
        raise ValueError("Missing live player or objective identity")
    return (save["PlayerId"], save["PlayerName"], frame["objective"])


def pose(frame):
    camera = frame["camera"]
    values = tuple(camera[k] for k in ("x", "y", "z", "zoom"))
    if any(type(v) not in (int, float) or not math.isfinite(v) for v in values) or values[-1] <= 0:
        raise ValueError("Invalid real camera telemetry")
    return values


class Settlement:
    def __init__(self, expected, size, serial):
        self.expected, self.size, self.last = expected, size, serial
        self.previous, self.count = None, 0

    def observe(self, frame, save, serial):
        if serial <= self.last:
            return self.count >= 3
        self.last = serial
        if identity(frame, save) != self.expected:
            raise ValueError("Player or objective changed during rotation")
        if (frame["width"], frame["height"]) != self.size:
            self.previous, self.count = None, 0
            return False
        current = pose(frame)
        self.count = self.count + 1 if current == self.previous else 1
        self.previous = current
        return self.count >= 3


def check_viewport(observed, expected, png):
    width, height = expected
    if (observed["innerWidth"], observed["innerHeight"], observed["canvasWidth"], observed["canvasHeight"], observed["dpr"]) != (width, height, width, height, 1):
        raise ValueError("Browser, Unity canvas and device scale disagree")
    if len(png) < 33 or png[:8] != b"\x89PNG\r\n\x1a\n" or png[8:16] != b"\x00\x00\x00\rIHDR":
        raise ValueError("Missing real PNG screenshot")
    if struct.unpack_from(">II", png, 16) != expected:
        raise ValueError("Screenshot dimensions differ from the live viewport")


def selected_rotation(page, state, save, serial, wait, snap, output, phase, digest):
    expected = identity(state, save)
    results = []
    for index, (label, size) in enumerate(zip(LABELS, SIZES)):
        settled = Settlement(expected, size, serial())
        if index:
            page.set_viewport_size({"width": size[0], "height": size[1]})
        wait(lambda: settled.observe(state, save, serial()), "real selected viewport " + label, 90)
        before = pose(state)
        shot_label = "viewport-" + label
        snap(shot_label)
        observed = page.evaluate("""() => {const c=document.querySelector('canvas');return {
            innerWidth:innerWidth,innerHeight:innerHeight,canvasWidth:c.width,canvasHeight:c.height,dpr:devicePixelRatio};}""")
        path = output / (phase + "-" + shot_label + ".png")
        check_viewport(observed, size, path.read_bytes())
        if identity(state, save) != expected or (state["width"], state["height"]) != size or pose(state) != before:
            raise ValueError("Live camera/selection changed during screenshot")
        results.append({"label": label, "dimensions": list(size), "camera": dict(zip(("x", "y", "z", "zoom"), before)),
                        "selected": state["selected"], "bastion": state["bastion"], "sawmill": state["sawmill"],
                        "objective": state["objective"], "viewport": observed, "serial": serial(),
                        "settledFrames": settled.count, "screenshotSha256": digest(path)})
    return {"status": "REAL_SELECTED_VIEWPORT_OBSERVED", "frames": results,
            "samePlayerAndObjective": True, "physicalDeviceTested": False}
