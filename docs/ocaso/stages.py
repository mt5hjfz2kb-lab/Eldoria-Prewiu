"""Generate disposable, ordered checkpoints from the pinned WebGL driver.

Keep all build and QA commands intact. Separate the transfer, browser observations
and long journey so a later device/visual failure cannot destroy earlier evidence.
This never writes to the original driver or to the game checkout.
"""
from pathlib import Path
import hashlib
import sys

kit = Path(sys.argv[1]) / 'build'
source = (kit / 'package-local.ps1').read_bytes().replace(b'\r\n', b'\n')
if hashlib.sha256(source).hexdigest() != 'b30fa455b8766dc77dd538f1df16e2c1e7562eea27ce33c45f0ed51c497bff8e':
    raise ValueError('The original driver changed. Review checkpoint boundaries before running.')
lines = source.decode('utf-8').splitlines(keepends=True)


def part(start, end):
    return ''.join(lines[start-1:end])


def save(name, text):
    with (kit / (name + '.ps1')).open('x', encoding='utf-8', newline='\n') as out:
        out.write(text)


# Original canonical compile, raw validation, exact dedup, manifests and cleanup.
save('ocaso-compile', part(1,63) + part(134,159))
# Each checkpoint runs in a new shell, using the same immutable output.
resume = part(1,4) + part(7,9) + part(19,19) + part(35,54) + part(56,58) + part(62,63)
resume += """      node "$Kit/build/ocaso.cjs" verify $local $Evidence
      if ($LASTEXITCODE) { throw 'Private delivery no longer matches the original transfer' }
"""
save('ocaso-browsers', resume + part(64,101) + """
      @{ chromium=[int]$chromiumExit; webkit=[int]$webkitExit; packageIdentity=$builtManifest } |
        ConvertTo-Json | Set-Content -Encoding UTF8 (Join-Path $Evidence 'browser-results.json')
      if ($chromiumExit -or $webkitExit) { throw 'At least one browser did not complete its checks' }
""" + part(134,159))
# A failed or interrupted browser check still allows independent save/journey evidence.
save('ocaso-journey', resume + """
      $chromiumExit=1
      $webkitExit=1
      $referenceChromiumExit=0
      $referenceWebkitExit=0
      $quick=Join-Path $Evidence 'browser-results.json'
      if (Test-Path -LiteralPath $quick) {
        $checks=Get-Content -Raw -LiteralPath $quick | ConvertFrom-Json
        if ($checks.packageIdentity -cne $builtManifest) { throw 'Browser package changed' }
        $chromiumExit=$checks.chromium
        $webkitExit=$checks.webkit
      }
""" + part(102,125) + """
      node "$Kit/build/ocaso.cjs" journey $local $Evidence
      if ($LASTEXITCODE) { throw 'Mismatched or incomplete I-V observations' }
""" + part(134,159))
