<#
  ClaymoreControl — normal install (recommended for most people). No admin rights needed.
      powershell -ExecutionPolicy Bypass -File install\install-simple.ps1        (after .\build.ps1)
      powershell -ExecutionPolicy Bypass -File install\install-simple.ps1 -Uninstall
  Installs to %LOCALAPPDATA%\Programs\ClaymoreControl, starts ClaymoreBridge.exe right after sign-in (a per-user
  sign-in task, no admin; change it in the app's Settings) and adds a "Claymore Control" Start menu shortcut. Settings: %LOCALAPPDATA%\ClaymoreControl\ClaymoreBridge.ini
  Works on its own (built-in effects) or with a normal OpenRGB install (E1.31 device, see README).
#>
param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$dest = Join-Path $env:LOCALAPPDATA 'Programs\ClaymoreControl'
$run  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$lnk  = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Claymore Control.lnk'

Get-Process ClaymoreBridge, ClaymoreControl -ErrorAction SilentlyContinue | Where-Object SessionId -ne 0 | Stop-Process -Force
Start-Sleep 1
if ($Uninstall) {
    Remove-ItemProperty $run -Name 'Claymore II Bridge' -ErrorAction SilentlyContinue
    Remove-ItemProperty $run -Name 'Claymore Control (tray)' -ErrorAction SilentlyContinue
    Unregister-ScheduledTask -TaskName 'Claymore Control' -Confirm:$false -ErrorAction SilentlyContinue
    Remove-Item $lnk -ErrorAction SilentlyContinue
    Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue
    'Uninstalled (settings in %LOCALAPPDATA%\ClaymoreControl kept).'; return
}
if (-not (Test-Path "$repo\build\ClaymoreBridge.exe")) { throw 'Run .\build.ps1 first.' }
# keep the start-with-Windows choice made in the app: an existing task's delay, or "Off" (installed before, no task)
$old = Get-ScheduledTask -TaskName 'Claymore Control' -ErrorAction SilentlyContinue
$delay = if ($old) { ($old.Triggers | Where-Object { $_.Delay } | Select-Object -First 1).Delay } else { $null }
$startupOff = (-not $old) -and (Test-Path "$dest\ClaymoreBridge.exe")
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item "$repo\build\ClaymoreBridge.exe" $dest -Force
if (Test-Path "$repo\build\app") { Copy-Item "$repo\build\app\*" $dest -Recurse -Force }

Remove-ItemProperty $run -Name 'Claymore II Bridge' -ErrorAction SilentlyContinue
$me = "$env:USERDOMAIN\$env:USERNAME"
if (-not $startupOff) {
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $me
    if ($delay) { $trigger.Delay = $delay }
    Register-ScheduledTask -TaskName 'Claymore Control' -Force -Description 'Claymore II keyboard lighting (per-user, starts at sign-in).' `
        -Principal (New-ScheduledTaskPrincipal -UserId $me -LogonType Interactive -RunLevel Limited) `
        -Trigger $trigger `
        -Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew) `
        -Action (New-ScheduledTaskAction -Execute "$dest\ClaymoreBridge.exe" -WorkingDirectory $dest) | Out-Null
}
if (Test-Path "$dest\ClaymoreControl.exe") {
    $l = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
    $l.TargetPath = "$dest\ClaymoreControl.exe"; $l.WorkingDirectory = $dest; $l.Save()
}
Start-Process "$dest\ClaymoreBridge.exe" -WorkingDirectory $dest
"Installed to $dest. The bridge is running$(if ($startupOff) { " (start with Windows stays off)" } else { " and will start at sign-in" }). Open 'Claymore Control' from the Start menu."
