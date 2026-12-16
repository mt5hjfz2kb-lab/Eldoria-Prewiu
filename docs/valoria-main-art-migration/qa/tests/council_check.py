"""Exercise the visible production council at a pinned source and require its exact NUnit result."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import re
import subprocess
import xml.etree.ElementTree as ET

from run import need, text_blob

FIXTURE = "Unity/Assets/Eldoria/Tests/PlayMode/RoyalGoldV3IntegratedAcceptanceTests.cs"
CASE = "Eldoria.Tests.RoyalGoldV3IntegratedAcceptanceTests.CityObjectiveOffersTheThreeCouncilPrioritiesOnTheActiveCanvas"
ASSEMBLY = "Eldoria.Tests.PlayMode"
RECIPE = "tools/bastion-iii/author-frontier.py"


def verify_result(filename):
    data = filename.read_bytes()
    report = ET.fromstring(data)
    cases = report.findall(".//test-case")
    need(report.tag == "test-run" and report.get("total") == "1" and report.get("passed") == "1"
         and report.get("result") == "Passed" and len(cases) == 1, "Missing, extra, or unsuccessful PlayMode case")
    case = cases[0]
    need(case.get("fullname") == CASE and case.get("result") == "Passed" and not case.get("label")
         and case.find("failure") is None and case.find("reason") is None,
         "Unexpected, ignored or unsuccessful council test")
    return {"case": CASE, "result": "Passed", "seconds": case.get("duration"),
            "xmlSha256": hashlib.sha256(data).hexdigest()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("checkout", "output", "unity", "blender"):
        parser.add_argument("--" + key, type=Path, required=True)
    parser.add_argument("--source", required=True)
    args = parser.parse_args()
    tree, output = args.checkout.resolve(), args.output.resolve()
    need(tree != output and not output.is_relative_to(tree), "Evidence must be outside the pinned checkout")
    output.mkdir(parents=True, exist_ok=False)
    receipt = {"status": "INCOMPLETE", "source": args.source, "case": CASE}
    try:
        source = subprocess.check_output(["git", "-C", tree, "rev-parse", "HEAD"], text=True).strip()
        need(re.fullmatch(r"[0-9a-f]{40}", source) and source == args.source, "Wrong checkout")
        fixture = text_blob(tree, FIXTURE)
        recipe = text_blob(tree, RECIPE)
        need(fixture and recipe, "Missing pinned council fixture or canonical frontier recipe")
        receipt.update(fixtureBlob=fixture, recipeBlob=recipe)
        env = dict(os.environ, VALORIA_GAMEPLAY_PROBE="1", ELDORIA_NEW_UI_ONLY="1", GITHUB_SHA=source)
        with (output / "frontier.log").open("wb") as log:
            subprocess.run([args.blender.resolve(), "--background", "--python-exit-code", "1",
                            "--python", tree / RECIPE], cwd=tree, env=env, stdout=log,
                           stderr=subprocess.STDOUT, check=True)
        editor = [args.unity.resolve(), "-batchmode", "-force-d3d11", "-projectPath", tree / "Unity"]
        subprocess.run(editor + ["-executeMethod", "Eldoria.ReferenceClean.Editor.BastionIIIArtBake.Build",
                                 "-logFile", output / "main-granary.log"], cwd=tree, env=env, check=True)
        xml = output / "PlayMode.xml"
        result = subprocess.run(editor + ["-runTests", "-testPlatform", "PlayMode", "-assemblyNames", ASSEMBLY,
                                          "-testFilter", CASE, "-testResults", xml, "-logFile", output / "PlayMode.log"],
                                cwd=tree, env=env)
        receipt["exit"] = result.returncode
        receipt.update(verify_result(xml))
        need(result.returncode == 0, "Unity PlayMode process returned an error")
        receipt["status"] = "COUNCIL_PLAYMODE_PASSED"
    except Exception as error:
        receipt["error"] = str(error)
        raise
    finally:
        (output / "council-result.json").write_text(json.dumps(receipt, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
