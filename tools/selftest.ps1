<#
  Self-test of an INSTALLED Claymore Control bridge (run after build.ps1 and install/install-simple.ps1).
  Talks to the running bridge on 127.0.0.1:5570 and checks: version, every built-in effect, fixed key colours
  (over an effect, in OpenRGB mode, over the battery gauge), app rules and the indicator finder.
  It rewrites ClaymoreBridge.ini for a few seconds per test (the keyboard flashes) and restores it at the end.
  Needs the keyboard connected. The app-rule "switches on" check needs an unlocked desktop (a program can't come
  to the front while the PC is locked); every other check also works on a locked PC.
      powershell -ExecutionPolicy Bypass -File tools/selftest.ps1
#>
$ErrorActionPreference = 'Stop'
$data = "$env:LOCALAPPDATA\ClaymoreControl"
$ini = "$data\ClaymoreBridge.ini"
$backup = "$ini.selftest-backup"; Copy-Item $ini $backup -Force
function Ask($msg) {
    $u = New-Object System.Net.Sockets.UdpClient(0); $u.Client.ReceiveTimeout = 1500
    $ep = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, 5570)
    $b = [Text.Encoding]::ASCII.GetBytes($msg); [void]$u.Send($b, $b.Length, $ep)
    $r = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
    try { [Text.Encoding]::ASCII.GetString($u.Receive([ref]$r)) } catch { 'no reply' } finally { $u.Close() }
}
function Frame() { $f = Ask 'FRAME'; ($f -split ' ')[2] }
function Key($hex, $i) { $hex.Substring($i * 6, 6) }
function SetIni($text) { Set-Content -Path $ini -Value $text -Encoding UTF8; Start-Sleep -Milliseconds 1600 }
function Check($name, $ok, $detail) { '{0,-34} {1}  {2}' -f $name, $(if ($ok) { 'PASS' } else { 'FAIL' }), $detail }
$base = @"
[keyboard]
base = effect
base_color = 0040FF
layout = iso
numpad = auto
[ripple]
mode = off
[battery]
gauge = off
indicator = lighting
[effect]
color1 = FFC800
color2 = FF2000
speed = 1.0
brightness = 100
fps = 30

"@
try {
    $st = Ask 'STATUS'; Check 'status / version 1.3' ($st -match 'version=1\.3' -and $st -match 'connected=1') ($st -replace '^STATUS ', '').Substring(0, 60)

    # effects
    foreach ($fx in 'gradient', 'aurora', 'fire', 'heatmap', 'wave') {
        SetIni ($base + "name = $fx`n")
        $a = Frame; Start-Sleep -Milliseconds 400; $b = Frame
        $lit = ($a -replace '0', '').Length -gt 0
        $moves = $a -ne $b
        $expectMove = $fx -in 'aurora', 'fire', 'wave'
        Check "effect $fx" ($lit -and ($moves -eq $expectMove)) "lit=$lit moves=$moves esc=$(Key $a 2) last=$(Key $a 107) bar1=$(Key $a 108)"
    }
    # gradient ends: left key = colour 1, right side = colour 2 (numpad side decides which key is where)
    SetIni ($base + "name = gradient`n"); $g = Frame
    Check 'gradient blends two colours' ((Key $g 2) -ne (Key $g 15)) "esc=$(Key $g 2) pause=$(Key $g 15)"

    # fixed keys: over an effect, over a static colour and over OpenRGB mode
    SetIni ($base + "name = fire`n[fixed]`nEsc = 00FF00`nSpace = 0000FF`nLogoLeft = FFFFFF`n")
    $f = Frame; Check 'fixed keys over an effect' ((Key $f 2) -eq '00FF00' -and (Key $f 0) -eq 'FFFFFF') "esc=$(Key $f 2) logo=$(Key $f 0)"
    SetIni (($base -replace 'base = effect', 'base = follow') + "name = fire`n[fixed]`nEsc = 00FF00`n")
    $f = Frame; Check 'fixed key in OpenRGB mode' ((Key $f 2) -eq '00FF00') "esc=$(Key $f 2) f1=$(Key $f 3) sync=$((Ask 'STATUS') -match 'sync=1')"
    SetIni (($base -replace 'gauge = off', 'gauge = always') + "name = static`n[fixed]`nF1 = 123456`n")
    $f = Frame; Check 'fixed key beats battery gauge' ((Key $f 3) -eq '123456') "f1=$(Key $f 3) f2=$(Key $f 4)"

    # OpenRGB idle fallback can't be forced while OpenRGB is sending; check the setting parses and holds
    SetIni (($base -replace 'base = effect', "base = follow`nfollow_idle = effect") + "name = static`n")
    $f = Frame; Check 'follow_idle=effect while synced' ((Ask 'STATUS') -match 'base=follow') "esc=$(Key $f 2) (OpenRGB colour while it sends)"

    # app rule: lighting profile + macro set while charmap.exe is in front
    New-Item -ItemType Directory -Force "$data\Macros" | Out-Null
    Set-Content "$data\Macros\_selftest.ini" "[keys]`n" -Encoding UTF8
    Set-Content "$data\Apps.ini" "[charmap.exe]`nprofile = Warm white`nmacros = _selftest`n" -Encoding UTF8
    SetIni ($base + "name = static`n")
    $before = Frame
    $p = Start-Process charmap.exe -PassThru; Start-Sleep -Milliseconds 1200
    # a program started from a background script doesn't get the front by itself: bring it there like a user click would
    Add-Type -Namespace W -Name F -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);'
    [W.F]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [W.F]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    $p.Refresh(); [void][W.F]::SetForegroundWindow($p.MainWindowHandle); Start-Sleep -Milliseconds 2500
    Add-Type -Namespace W -Name U -MemberDefinition '[DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);'
    $fp = 0; [void][W.U]::GetWindowThreadProcessId([W.U]::GetForegroundWindow(), [ref]$fp)
    $frontIsCharmap = $fp -eq $p.Id
    $st = Ask 'STATUS'; $during = Frame
    Check 'app rule switches on' ($st -match 'app=charmap\.exe' -and (Key $during 20) -eq 'FFD8A8') "app=$(([regex]'app=(\S+)').Match($st).Groups[1].Value) key=$(Key $during 20) before=$(Key $before 20) charmapInFront=$frontIsCharmap"
    Stop-Process -Id $p.Id -Force; Start-Sleep -Milliseconds 4500
    $st = Ask 'STATUS'; $after = Frame
    Check 'app rule switches back' ($st -match 'app=-' -and (Key $after 20) -eq (Key $before 20)) "app=$(([regex]'app=(\S+)').Match($st).Groups[1].Value) key=$(Key $after 20)"

    # indicator finder still answers
    $r = Ask 'IND ROUND 0'; [void](Ask 'IND OFF'); Check 'indicator finder' ($r -match '^IND ids=') $r
}
finally {
    Get-Process charmap -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item "$data\Apps.ini", "$data\Macros\_selftest.ini" -ErrorAction SilentlyContinue
    if (-not (Get-ChildItem "$data\Macros" -ErrorAction SilentlyContinue)) { Remove-Item "$data\Macros" -ErrorAction SilentlyContinue }
    Copy-Item $backup $ini -Force; (Get-Item $ini).LastWriteTime = Get-Date; Remove-Item $backup -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1600
    'restored: ' + ((Ask 'STATUS') -replace '.*(base=\S+).*(app=\S+).*', '$1 $2')
    Get-Content "$data\ClaymoreBridge.log" -Tail 12 | Where-Object { $_ -match 'App rule|error|Fatal|failed' }
}
