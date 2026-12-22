<#
  ClaymoreIIControl — per-user install. No admin rights needed.
  From the release zip:  double-click Install.cmd (or Uninstall.cmd).
  From the source:       .\build.ps1, then
      powershell -ExecutionPolicy Bypass -File install\install-simple.ps1
      powershell -ExecutionPolicy Bypass -File install\install-simple.ps1 -Uninstall
  Installs to %LOCALAPPDATA%\Programs\ClaymoreIIControl, starts ClaymoreIIBridge.exe right after sign-in (a per-user
  sign-in task, no admin; change it in the app's Settings), adds a "Claymore II Control" Start menu shortcut and an entry
  in Windows' Installed apps (uninstall from there). Settings: %LOCALAPPDATA%\ClaymoreIIControl\ClaymoreIIBridge.ini (kept on uninstall).
  -OpenApp opens the app when done (used by Install.cmd).
#>
param([switch]$Uninstall, [switch]$OpenApp)
$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:LOCALAPPDATA 'Programs\ClaymoreIIControl'
$run  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$lnk  = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Claymore II Control.lnk'
$arp  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ClaymoreIIControl'

# v2.0.6 (review): the released Setup's own entry, when it installed to the same folder. Its uninstaller (unins*) then
# stays, and no second "Installed apps" entry is made.
$inno = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{6F0C2D41-9B7E-4E52-A3C8-2D7A1B5E9C40}_is1'
$innoLoc = (Get-ItemProperty $inno -ErrorAction SilentlyContinue).InstallLocation
$overSetup = $innoLoc -and $innoLoc.TrimEnd('\') -eq $dest -and (Test-Path "$dest\unins000.exe")
if (-not ($innoLoc -and $innoLoc.TrimEnd('\') -eq $dest)) { $inno = $arp }       # a Setup install elsewhere is left alone

# v1.20 (review SEC-12): ask the bridge to close first (WM_CLOSE: it hands the lighting back and lets go of held keys)
if (Get-Process ClaymoreIIBridge -ErrorAction SilentlyContinue) {
    & "$env:SystemRoot\System32\taskkill.exe" /IM ClaymoreIIBridge.exe 2>&1 | Out-Null
    for ($i = 0; $i -lt 12 -and (Get-Process ClaymoreIIBridge -ErrorAction SilentlyContinue); $i++) { Start-Sleep -Milliseconds 250 }
}
Get-Process ClaymoreIIBridge, ClaymoreIIControl -ErrorAction SilentlyContinue | Where-Object SessionId -ne 0 | Stop-Process -Force
Start-Sleep 1
if ($Uninstall) {
    Remove-ItemProperty $run -Name 'Claymore II Bridge' -ErrorAction SilentlyContinue
    Remove-ItemProperty $run -Name 'Claymore II Control (tray)' -ErrorAction SilentlyContinue
    Unregister-ScheduledTask -TaskName 'Claymore II Control' -Confirm:$false -ErrorAction SilentlyContinue
    Remove-Item $lnk -ErrorAction SilentlyContinue
    Remove-Item $arp, $inno -Recurse -ErrorAction SilentlyContinue
    Remove-Item 'HKCU:\Software\Classes\claymoreii-control', 'HKCU:\Software\Classes\AppUserModelId\ClaymoreIIControl' -Recurse -ErrorAction SilentlyContinue   # focus notifications
    Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue
    'Uninstalled (settings in %LOCALAPPDATA%\ClaymoreIIControl kept; delete that folder to remove them too).'; return
}

# where the program comes from: the release zip (this script next to ClaymoreIIBridge.exe) or the source tree's build\
if (Test-Path "$PSScriptRoot\ClaymoreIIBridge.exe") { $src = $PSScriptRoot }
else { $src = Join-Path (Split-Path -Parent $PSScriptRoot) 'build' }
if (-not (Test-Path "$src\ClaymoreIIBridge.exe")) { throw 'Run .\build.ps1 first.' }

# keep the start-with-Windows choice made in the app: an existing task's delay, or "Off" (installed before, no task)
$old = Get-ScheduledTask -TaskName 'Claymore II Control' -ErrorAction SilentlyContinue
$delay = if ($old) { ($old.Triggers | Where-Object { $_.Delay } | Select-Object -First 1).Delay } else { $null }
$startupOff = (-not $old) -and (Test-Path "$dest\ClaymoreIIBridge.exe")

# clean copy (only program files live here; settings are in %LOCALAPPDATA%\ClaymoreIIControl)
if (Test-Path $dest) { Get-ChildItem $dest -Force | Where-Object { -not ($overSetup -and $_.Name -like 'unins*') } | Remove-Item -Recurse -Force }
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item "$src\ClaymoreIIBridge.exe" $dest -Force
if (Test-Path "$src\app") { Copy-Item "$src\app\*" $dest -Recurse -Force }
Copy-Item $PSCommandPath "$dest\install-simple.ps1" -Force      # used by the Installed apps "Uninstall" button
# files from a downloaded zip carry the "from the internet" mark; the user chose to install them, so clear it
Get-ChildItem $dest -Recurse -File | Unblock-File

Remove-ItemProperty $run -Name 'Claymore II Bridge' -ErrorAction SilentlyContinue
$me = "$env:USERDOMAIN\$env:USERNAME"
if (-not $startupOff) {
    $trigger = New-ScheduledTaskTrigger -AtLogOn -User $me
    if ($delay) { $trigger.Delay = $delay }
    Register-ScheduledTask -TaskName 'Claymore II Control' -Force -Description 'Claymore II keyboard lighting (per-user, starts at sign-in).' `
        -Principal (New-ScheduledTaskPrincipal -UserId $me -LogonType Interactive -RunLevel Limited) `
        -Trigger $trigger `
        -Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew -RestartCount 3 -RestartInterval (New-TimeSpan -Minutes 1)) `
        -Action (New-ScheduledTaskAction -Execute "$dest\ClaymoreIIBridge.exe" -WorkingDirectory $dest) | Out-Null
}
# v1.9.8: the app's tray icon starts at sign-in by default (the app adds/keeps its own per-user Run entry once, see
# StartupManager.TrayDefault); here only re-point an existing entry at this copy
if ((Get-ItemProperty $run -ErrorAction SilentlyContinue).'Claymore II Control (tray)' -and (Test-Path "$dest\ClaymoreIIControl.exe")) {
    Set-ItemProperty $run -Name 'Claymore II Control (tray)' -Value "`"$dest\ClaymoreIIControl.exe`" --tray"
}
$appExe = "$dest\ClaymoreIIControl.exe"
if (Test-Path $appExe) {
    $l = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
    $l.TargetPath = $appExe; $l.WorkingDirectory = $dest; $l.Save()
}

# Windows Settings > Apps > Installed apps (per-user entry, no admin); over a Setup install, the Setup's entry stays
if (-not $overSetup) {
$ver = if (Test-Path $appExe) { (Get-Item $appExe).VersionInfo.ProductVersion -replace '\+.*$', '' } else { '' }
$kb = [int]((Get-ChildItem $dest -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
New-Item $arp -Force | Out-Null
$vals = @{ DisplayName = 'Claymore II Control'; DisplayVersion = $ver; Publisher = 'Claymore II Control (open source, MIT)'
           InstallLocation = $dest; DisplayIcon = $(if (Test-Path $appExe) { $appExe } else { "$dest\ClaymoreIIBridge.exe" })
           UninstallString = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$dest\install-simple.ps1`" -Uninstall" }
foreach ($k in $vals.Keys) { Set-ItemProperty $arp -Name $k -Value $vals[$k] }
foreach ($k in 'NoModify', 'NoRepair') { Set-ItemProperty $arp -Name $k -Value 1 -Type DWord }
Set-ItemProperty $arp -Name EstimatedSize -Value $kb -Type DWord
}

# The everyday build of the app needs the .NET 10 Desktop Runtime (the release zip brings its own: coreclr.dll is
# there). Without it the app only shows a Windows error when opened, so say it here.
if ((Test-Path $appExe) -and -not (Test-Path "$dest\coreclr.dll")) {
    $runtimes = try { & dotnet --list-runtimes 2>$null } catch { $null }
    if (-not ($runtimes -match '^Microsoft\.WindowsDesktop\.App 10\.')) {
        Write-Warning "The app needs the .NET 10 Desktop Runtime, which wasn't found. Get it from https://dotnet.microsoft.com/download/dotnet/10.0 (the keyboard lighting itself works without it)."
    }
}

# v1.9.9: through the sign-in task when there is one, so the bridge isn't a child of this shell (a bridge started from
# a terminal / tool window died when that window's process tree was closed, 2026-11-25)
$viaTask = $false
try { if (Get-ScheduledTask -TaskName 'Claymore II Control' -ErrorAction Stop) { Start-ScheduledTask -TaskName 'Claymore II Control' -ErrorAction Stop; $viaTask = $true } } catch { }
if (-not $viaTask) { Start-Process "$dest\ClaymoreIIBridge.exe" -WorkingDirectory $dest }
"Installed to $dest. The bridge is running$(if ($startupOff) { " (start with Windows stays off)" } else { " and will start at sign-in" }). Open 'Claymore II Control' from the Start menu."
if ($OpenApp -and (Test-Path $appExe)) { Start-Process $appExe -WorkingDirectory $dest }
# v1.9.11 (user): never leave the app closed after an install - its tray icon comes back (when it starts with Windows)
elseif ((Get-ItemProperty $run -ErrorAction SilentlyContinue).'Claymore II Control (tray)' -and (Test-Path $appExe)) { Start-Process $appExe -ArgumentList '--tray' -WorkingDirectory $dest }
