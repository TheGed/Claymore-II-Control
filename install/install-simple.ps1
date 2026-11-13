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
# up to v1.6 the program was called "Claymore Control": these are its program folder (program files only, never the
# settings), Start menu shortcut, Installed apps entry, sign-in task and tray Run value. Removed on install/uninstall.
$oldDest = Join-Path $env:LOCALAPPDATA 'Programs\ClaymoreControl'
$oldLnk  = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Claymore Control.lnk'
$oldArp  = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\ClaymoreControl'
$oldTask = 'Claymore Control'; $oldTray = 'Claymore Control (tray)'
function Remove-OldInstall {
    Unregister-ScheduledTask -TaskName $oldTask -Confirm:$false -ErrorAction SilentlyContinue
    Remove-ItemProperty $run -Name $oldTray -ErrorAction SilentlyContinue
    Remove-Item $oldLnk -ErrorAction SilentlyContinue
    Remove-Item $oldArp -Recurse -ErrorAction SilentlyContinue
    if (Test-Path "$oldDest\ClaymoreBridge.exe") { Remove-Item $oldDest -Recurse -Force -ErrorAction SilentlyContinue }
}

Get-Process ClaymoreIIBridge, ClaymoreIIControl, ClaymoreBridge, ClaymoreControl -ErrorAction SilentlyContinue | Where-Object SessionId -ne 0 | Stop-Process -Force
Start-Sleep 1
if ($Uninstall) {
    Remove-ItemProperty $run -Name 'Claymore II Bridge' -ErrorAction SilentlyContinue
    Remove-ItemProperty $run -Name 'Claymore II Control (tray)' -ErrorAction SilentlyContinue
    Unregister-ScheduledTask -TaskName 'Claymore II Control' -Confirm:$false -ErrorAction SilentlyContinue
    Remove-Item $lnk -ErrorAction SilentlyContinue
    Remove-Item $arp -Recurse -ErrorAction SilentlyContinue
    Remove-Item $dest -Recurse -Force -ErrorAction SilentlyContinue
    Remove-OldInstall
    'Uninstalled (settings in %LOCALAPPDATA%\ClaymoreIIControl kept; delete that folder to remove them too).'; return
}

# where the program comes from: the release zip (this script next to ClaymoreIIBridge.exe) or the source tree's build\
if (Test-Path "$PSScriptRoot\ClaymoreIIBridge.exe") { $src = $PSScriptRoot }
else { $src = Join-Path (Split-Path -Parent $PSScriptRoot) 'build' }
if (-not (Test-Path "$src\ClaymoreIIBridge.exe")) { throw 'Run .\build.ps1 first.' }

# keep the start-with-Windows choice made in the app: an existing task's delay, or "Off" (installed before, no task)
# (an update from v1.6 or older: the same, read from the old "Claymore Control" task and program folder)
$old = Get-ScheduledTask -TaskName 'Claymore II Control' -ErrorAction SilentlyContinue
if (-not $old) { $old = Get-ScheduledTask -TaskName $oldTask -ErrorAction SilentlyContinue }
$delay = if ($old) { ($old.Triggers | Where-Object { $_.Delay } | Select-Object -First 1).Delay } else { $null }
$startupOff = (-not $old) -and ((Test-Path "$dest\ClaymoreIIBridge.exe") -or (Test-Path "$oldDest\ClaymoreBridge.exe"))
$oldTrayOn = $null -ne (Get-ItemProperty $run -Name $oldTray -ErrorAction SilentlyContinue)

# clean copy (only program files live here; settings are in %LOCALAPPDATA%\ClaymoreIIControl)
if (Test-Path $dest) { Get-ChildItem $dest -Force | Remove-Item -Recurse -Force }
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
        -Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit ([TimeSpan]::Zero) -MultipleInstances IgnoreNew) `
        -Action (New-ScheduledTaskAction -Execute "$dest\ClaymoreIIBridge.exe" -WorkingDirectory $dest) | Out-Null
}
$appExe = "$dest\ClaymoreIIControl.exe"
if (Test-Path $appExe) {
    $l = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
    $l.TargetPath = $appExe; $l.WorkingDirectory = $dest; $l.Save()
    # tray icon at sign-in was on in the old version: keep it on, pointing at the new app
    if ($oldTrayOn) { Set-ItemProperty $run -Name 'Claymore II Control (tray)' -Value "`"$appExe`" --tray" }
}
Remove-OldInstall

# Windows Settings > Apps > Installed apps (per-user entry, no admin)
$ver = if (Test-Path $appExe) { (Get-Item $appExe).VersionInfo.ProductVersion -replace '\+.*$', '' } else { '' }
$kb = [int]((Get-ChildItem $dest -Recurse -File | Measure-Object Length -Sum).Sum / 1KB)
New-Item $arp -Force | Out-Null
$vals = @{ DisplayName = 'Claymore II Control'; DisplayVersion = $ver; Publisher = 'Claymore II Control (open source, MIT)'
           InstallLocation = $dest; DisplayIcon = $(if (Test-Path $appExe) { $appExe } else { "$dest\ClaymoreIIBridge.exe" })
           UninstallString = "powershell.exe -NoProfile -ExecutionPolicy Bypass -File `"$dest\install-simple.ps1`" -Uninstall" }
foreach ($k in $vals.Keys) { Set-ItemProperty $arp -Name $k -Value $vals[$k] }
foreach ($k in 'NoModify', 'NoRepair') { Set-ItemProperty $arp -Name $k -Value 1 -Type DWord }
Set-ItemProperty $arp -Name EstimatedSize -Value $kb -Type DWord

# The everyday build of the app needs the .NET 10 Desktop Runtime (the release zip brings its own: coreclr.dll is
# there). Without it the app only shows a Windows error when opened, so say it here.
if ((Test-Path $appExe) -and -not (Test-Path "$dest\coreclr.dll")) {
    $runtimes = try { & dotnet --list-runtimes 2>$null } catch { $null }
    if (-not ($runtimes -match '^Microsoft\.WindowsDesktop\.App 10\.')) {
        Write-Warning "The app needs the .NET 10 Desktop Runtime, which wasn't found. Get it from https://dotnet.microsoft.com/download/dotnet/10.0 (the keyboard lighting itself works without it)."
    }
}

Start-Process "$dest\ClaymoreIIBridge.exe" -WorkingDirectory $dest
"Installed to $dest. The bridge is running$(if ($startupOff) { " (start with Windows stays off)" } else { " and will start at sign-in" }). Open 'Claymore II Control' from the Start menu."
if ($OpenApp -and (Test-Path $appExe)) { Start-Process $appExe -WorkingDirectory $dest }
