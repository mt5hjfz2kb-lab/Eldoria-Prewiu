param([Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference='Stop'
$evidence=[ordered]@{utc=[DateTime]::UtcNow.ToString('o');usbAppleMobileInterfaces=$null;usbmuxListedWiredDevices=$null;
  androidReadyDevices=$null;androidEmulators=$null;localPrivateNetworkState=$null;physicalTestExecuted=$false}
function Read-Pnp {
  if (Get-Command Get-PnpDevice -ErrorAction SilentlyContinue) {
    $interfaces=@(Get-PnpDevice -PresentOnly -ErrorAction Stop | Where-Object {
      $_.Status -eq 'OK' -and $_.InstanceId -match 'VID_05AC' -and $_.FriendlyName -match 'iPhone|Apple Mobile Device'
    })
    return $interfaces.Count
  }
  return $null
}
try {$evidence.usbAppleMobileInterfaces=Read-Pnp} catch {$evidence.usbAppleMobileInterfaces=$null}
$ids=Get-Command idevice_id.exe -ErrorAction SilentlyContinue
if ($ids) {
  $rows=@(& $ids.Source -l 2>$null | Where-Object { $_ -match '^[a-fA-F0-9-]{20,64}$' })
  if ($LASTEXITCODE -eq 0) {$evidence.usbmuxListedWiredDevices=$rows.Count}
}
# Do not start an ADB server as part of discovery. Observe an existing one only.
if (Get-Process adb -ErrorAction SilentlyContinue) {
  $adb=Join-Path (Split-Path $env:UNITY_EDITOR_PATH) 'Data/PlaybackEngines/AndroidPlayer/SDK/platform-tools/adb.exe'
  if (Test-Path -LiteralPath $adb) {
    $rows=@(& $adb devices 2>$null)
    if ($LASTEXITCODE -eq 0) {
      $online=@($rows | Where-Object { $_ -match '\sdevice\s*$' })
      $evidence.androidReadyDevices=$online.Count
      $evidence.androidEmulators=@($online | Where-Object { $_ -match '^emulator-' }).Count
    }
  }
}
$tailscale=Get-Command tailscale.exe -ErrorAction SilentlyContinue
if (!$tailscale -and (Test-Path "$env:ProgramFiles/Tailscale/tailscale.exe")) { $tailscale=Get-Item "$env:ProgramFiles/Tailscale/tailscale.exe" }
if ($tailscale) {
  try {
    $exe=if ($tailscale.Source) { $tailscale.Source } else { $tailscale.FullName }
    $status=(& $exe status --json 2>$null | Out-String) | ConvertFrom-Json
    if ($status.BackendState -in @('Running','Stopped','NeedsLogin','NeedsMachineAuth','Starting','NoState')) {
      $evidence.localPrivateNetworkState=$status.BackendState
    }
  } catch { $evidence.localPrivateNetworkState=$null }
}
$evidence | ConvertTo-Json | Set-Content -LiteralPath $Output -Encoding utf8
