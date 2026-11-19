<#
  Self-test of an INSTALLED Claymore II Control bridge (run after build.ps1 and install/install-simple.ps1).
  Talks to the running bridge on 127.0.0.1:5570 and checks: version, every built-in effect, fixed key colours
  (over an effect, in OpenRGB mode, over the battery gauge, on the indicator bars), profiles 1/2 (switches the
  keyboard's active profile and back), learn/pause commands, app rules and the indicator finder.
  It rewrites ClaymoreIIBridge.ini for a few seconds per test (the keyboard flashes) and restores it at the end.
  Needs the keyboard connected. v1.9.5: it runs in the background - no window is opened or brought to the front
  (app rules are tested with the bridge's FRONT command) and no sound is played - so it also works on a locked PC.
  Only the keyboard's own lights change while it runs.
      powershell -ExecutionPolicy Bypass -File tools/selftest.ps1
      -Sound       also plays a Windows sound to see the music effects react (you will hear it)
      -Foreground  tests app rules with a real Character Map window in front (takes the front for a few seconds)
#>
param([switch]$Sound, [switch]$Foreground)
$ErrorActionPreference = 'Stop'
$data = "$env:LOCALAPPDATA\ClaymoreIIControl"
$ini = "$data\ClaymoreIIBridge.ini"
$backup = "$ini.selftest-backup"; Copy-Item $ini $backup -Force
if (Test-Path "$data\Apps.ini") { Copy-Item "$data\Apps.ini" "$data\Apps.ini.selftest-backup" -Force }   # v1.9: the user's app rules come back at the end
# profile files (v1.4) would lay their lighting over the test settings: move them aside, put them back at the end
$slots = "$data\Slots"; $slotsBak = "$data\Slots.selftest-backup"
if (Test-Path $slots) { Remove-Item $slotsBak -Recurse -Force -ErrorAction SilentlyContinue; Move-Item $slots $slotsBak }
function Ask($msg) {
    $u = New-Object System.Net.Sockets.UdpClient(0); $u.Client.ReceiveTimeout = 1500
    $ep = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, 5570)
    $b = [Text.Encoding]::ASCII.GetBytes((Get-Content "$data\control.key" -Raw).Trim() + " " + $msg); [void]$u.Send($b, $b.Length, $ep)
    $r = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
    try { [Text.Encoding]::ASCII.GetString($u.Receive([ref]$r)) } catch { 'no reply' } finally { $u.Close() }
}
function Frame() { $f = Ask 'FRAME'; ($f -split ' ')[2] }
# -Sound: frame taken while a Windows sound plays
function PlayFrame($ms) { $sp = New-Object Media.SoundPlayer "$env:WINDIR\Media\Alarm01.wav"; $sp.PlayLooping(); Start-Sleep -Milliseconds $ms; $f = Frame; $sp.Stop(); $f }
# -Foreground: a real charmap window brought to the front like a user click would (a script's window doesn't get it by itself)
function StartFront() {
    $p = Start-Process charmap.exe -PassThru; Start-Sleep -Milliseconds 1200
    Add-Type -Namespace W -Name F -MemberDefinition '[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra); [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);' -ErrorAction SilentlyContinue
    [W.F]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [W.F]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
    $p.Refresh(); [void][W.F]::SetForegroundWindow($p.MainWindowHandle); Start-Sleep -Milliseconds 2500
    $fp = 0; [void][W.F]::GetWindowThreadProcessId([W.F]::GetForegroundWindow(), [ref]$fp); $script:frontIsCharmap = $fp -eq $p.Id
    $p
}
function EndFront($p) { if ($p) { Stop-Process -Id $p.Id -Force } else { [void](Ask 'FRONT -') } }
function Key($hex, $i) { $hex.Substring($i * 6, 6) }
# write a test file; the bridge may be reading it at this moment, so retry instead of failing the run (v1.9)
function Put($path, $text) {
    for ($i = 0; $i -lt 30; $i++) { try { [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding $true)); return } catch { Start-Sleep -Milliseconds 100 } }
    throw "couldn't write $path"
}
function SetIni($text) {
    # the bridge may be reading the file at this moment: retry instead of failing the run
    for ($i = 0; $i -lt 20; $i++) { try { [IO.File]::WriteAllText($ini, $text + "`r`n"); break } catch { Start-Sleep -Milliseconds 100 } }
    Start-Sleep -Milliseconds 1600
}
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
    # the version the bridge source says (so this check doesn't need editing every release)
    $want = [regex]::Match((Get-Content "$PSScriptRoot\..\bridge\ClaymoreIIBridge.cs" -Raw), 'const string VERSION = "([^"]+)"').Groups[1].Value
    # v1.9.3: right after the bridge (re)starts - e.g. after an install - the keyboard hasn't reported its active
    # profile yet (profile=0, worst on the dongle). Wait for it; without it the test can't switch back at the end.
    $st = ''
    foreach ($i in 1..20) { $st = "$(Ask 'STATUS')"; if ($st -match 'connected=1' -and $st -match ' profile=[1-6]') { break }; Start-Sleep -Milliseconds 500 }
    Check "status / version $want" ($st -match "version=$([regex]::Escape($want))(\s|$)" -and $st -match 'connected=1') ($st -replace '^STATUS ', '').PadRight(60).Substring(0, 60)
    # v1.9.5 (D5): nobat=1 only with the cable in and the battery disconnected; then no level / charging is reported
    $nb = ([regex]'nobat=(\d)').Match($st).Groups[1].Value; $bt = ([regex]'battery=(-?\d+)').Match($st).Groups[1].Value
    Check 'no-battery flag consistent' ($nb -eq '0' -or ($nb -eq '1' -and $bt -eq '-1' -and $st -match 'usb=wired')) "nobat=$nb battery=$bt"
    $origProfile = [int](([regex]' profile=(\d+)').Match($st).Groups[1].Value)
    # fallback: the profile the settings say is active
    if ($origProfile -lt 1) { $origProfile = [int](([regex]'(?m)^\s*active\s*=\s*(\d)').Match((Get-Content $ini -Raw)).Groups[1].Value) }

    # effects
    foreach ($fx in 'gradient', 'aurora', 'fire', 'heatmap', 'wave', 'breathe2', 'spot', 'starry', 'rain') {
        SetIni ($base + "name = $fx`n")
        $a = Frame; Start-Sleep -Milliseconds 400; $b = Frame
        $lit = ($a -replace '0', '').Length -gt 0
        $moves = $a -ne $b
        $expectMove = $fx -in 'aurora', 'fire', 'wave', 'breathe2', 'spot', 'starry', 'rain'   # v1.9.5: the new effects move
        # the typing heatmap only stays still while nobody types: check that it lights, not whether it moves
        Check "effect $fx" ($lit -and ($fx -eq 'heatmap' -or $moves -eq $expectMove)) "lit=$lit moves=$moves esc=$(Key $a 2) last=$(Key $a 107) bar1=$(Key $a 108)"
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

    # battery-indicator bars can be painted (Bar1..Bar4 = lights 108..111)
    SetIni ($base + "name = static`n[fixed]`nBar1 = 112233`nBar4 = 445566`n")
    $f = Frame; Check 'fixed colour on indicator bars' ((Key $f 108) -eq '112233' -and (Key $f 111) -eq '445566') "bar1=$(Key $f 108) bar4=$(Key $f 111)"

    # v1.9.4 sound meter: draws (a faint glow when quiet), reports audio=1, and never shows up as a microphone user
    SetIni ($base + "name = audio`n"); Start-Sleep -Milliseconds 600; $f = Frame; $st = Ask 'STATUS'
    $mic = Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged' -EA SilentlyContinue | Where-Object { $_.PSChildName -match 'Claymore' }
    Check 'sound meter effect' ($st -match ' audio=1' -and (Key $f 2) -ne '000000' -and -not $mic) "$(([regex]' audio=\d').Match($st).Value.Trim()) esc=$(Key $f 2) micEntry=$([bool]$mic)"
    # plays a Windows sound: the frame should change (shown only, not a FAIL: the PC's sound may be off or muted)
    if ($Sound) { $loud = PlayFrame 900; '{0,-34} {1}  {2}' -f 'sound meter reacts to sound', 'INFO', "frame changed while a sound played: $($loud -ne $f)" }
    SetIni ($base + "name = static`n"); Start-Sleep -Milliseconds 2500
    Check 'sound meter released' ((Ask 'STATUS') -match ' audio=0') ''
    # v1.9.5 equalizer + bass pulse: they listen to the speaker output (loopback), report audio=1, never the microphone.
    # Quiet = bars down (all dark); with a sound playing at least one bar should rise (INFO only: sound may be muted).
    foreach ($fx in 'eq', 'bass') {
        SetIni ($base + "name = $fx`n"); Start-Sleep -Milliseconds 700; $st = Ask 'STATUS'
        $mic = Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged' -EA SilentlyContinue | Where-Object { $_.PSChildName -match 'Claymore' }
        Check "music effect $fx" ($st -match ' audio=1' -and -not $mic) "$(([regex]' audio=\d').Match($st).Value.Trim()) micEntry=$([bool]$mic)"
        $quiet = Frame
        if ($Sound) { $loud = PlayFrame 1200; '{0,-34} {1}  {2}' -f "$fx reacts to sound", 'INFO', "frame changed while a sound played: $($loud -ne $quiet)" }
    }
    SetIni ($base + "name = static`n"); Start-Sleep -Milliseconds 2500
    Check 'music capture released' ((Ask 'STATUS') -match ' audio=0') ''
    # v1.9.4 focus timer: F1..F12 show the time left (600 of 1500 s = 5 keys red, the rest black); FLASH lights Esc
    SetIni ($base + "name = static`n")
    [void](Ask 'FOCUS focus 600 1500 0'); Start-Sleep -Milliseconds 300; $f = Frame
    Check 'focus timer on the F-row' ((Key $f 3) -eq 'FF1818' -and (Key $f 7) -eq 'FF1818' -and (Key $f 8) -eq '000000' -and (Key $f 14) -eq '000000') "f1=$(Key $f 3) f5=$(Key $f 7) f6=$(Key $f 8) f12=$(Key $f 14)"
    [void](Ask 'FOCUS focus 600 1500 1'); Start-Sleep -Milliseconds 300; $f = Frame      # paused: dim (breathing 20-55 %)
    Check 'focus paused is dim' ((Key $f 3) -ne 'FF1818' -and (Key $f 3) -ne '000000' -and (Key $f 8) -eq '000000') "f1=$(Key $f 3) f6=$(Key $f 8)"
    [void](Ask 'FOCUS break 300 300 2 112233'); Start-Sleep -Milliseconds 300; $f = Frame  # ready, own colour: all 12 faint
    Check 'focus ready look + own colour' ((Key $f 14) -ne '000000' -and (Key $f 14) -ne '112233' -and (Key $f 3) -ne '000000') "f1=$(Key $f 3) f12=$(Key $f 14)"
    $r = Ask 'FOCUS OFF'; Start-Sleep -Milliseconds 300; $f = Frame
    Check 'focus timer off again' ($r -match 'toggles=\d+' -and (Key $f 8) -ne '000000') "reply=$r f6=$(Key $f 8)"
    [void](Ask 'FLASH esc 00FF00'); Start-Sleep -Milliseconds 100; $f = Frame
    Check 'flash a light (Esc)' ((Key $f 2) -eq '00FF00') "esc=$(Key $f 2)"
    Start-Sleep -Milliseconds 2000
    # v1.9.5 used-up F keys: a colour, or "none" = the lighting shows through (static effect FFC800 here)
    [void](Ask 'FOCUS focus 600 1500 0 FF1818 0000FF'); Start-Sleep -Milliseconds 300; $f = Frame
    $spentColour = Key $f 8
    [void](Ask 'FOCUS focus 600 1500 0 FF1818 none'); Start-Sleep -Milliseconds 300; $f = Frame
    Check 'focus used-up keys: colour / lighting' ($spentColour -eq '0000FF' -and (Key $f 8) -eq 'FFC800' -and (Key $f 3) -eq 'FF1818') "colour=$spentColour lighting=$(Key $f 8)"
    [void](Ask 'FOCUS OFF')
    # v1.9.5 brightness: [effect] brightness also dims a static colour; per-key colours have their own brightness
    $dim = ($base -replace 'base = effect', 'base = static' -replace 'brightness = 100', 'brightness = 50' -replace 'base_color = 0040FF', "base_color = 0040FF`r`nfixed_brightness = 50") + "name = static`n[fixed]`nEsc = FF0000`n"
    SetIni $dim; $f = Frame
    Check 'brightness: static colour + per-key' ((Key $f 8) -eq '00207F' -and (Key $f 2) -eq '7F0000') "f6=$(Key $f 8) esc=$(Key $f 2)"
    SetIni ($base + "name = static`n")
    # profiles: Slots\<n>.ini lighting follows the keyboard's active profile; a rule can pick a profile.
    # These switch the keyboard's own profile, so they need it awake (asleep on the dongle it reports profile=0).
    $kbAwake = $st -match ' profile=[1-6]'
    if (-not $kbAwake) {
        foreach ($t in 'profile 1 / 2 lighting', 'profile uses its look', 'look back after going missing', 'wheel mode per profile') {
            '{0,-34} SKIP  keyboard asleep (no profile reported); press a key and run again' -f $t }
    }
    if ($kbAwake) {
    New-Item -ItemType Directory -Force $slots | Out-Null
    Put "$slots\1.ini" "[profile]`nname = T1`n[keyboard]`nbase = static`nbase_color = 0A0B0C`n[macros]`nset = Default`n"
    Put "$slots\2.ini" "[profile]`nname = T2`n[keyboard]`nbase = static`nbase_color = 0D0E0F`n[macros]`nset = Default`n"
    SetIni ($base + "name = static`n")
    [void](Ask 'ONBOARD SWITCH 1'); Start-Sleep -Milliseconds 1800; $f1 = Frame
    [void](Ask 'ONBOARD SWITCH 2'); Start-Sleep -Milliseconds 1800; $f2 = Frame; $st2 = Ask 'STATUS'
    Check 'profile 1 / 2 lighting' ((Key $f1 20) -eq '0A0B0C' -and (Key $f2 20) -eq '0D0E0F') "p1=$(Key $f1 20) p2=$(Key $f2 20) slot=$(([regex]'slot=(\d+)').Match($st2).Groups[1].Value)"

    # v1.6 looks: a profile names its look (Profiles\<name>.ini = lighting + its own fixed keys)
    $lookFile = "$data\Profiles\zz-selftest-look.ini"; New-Item -ItemType Directory -Force "$data\Profiles" | Out-Null
    Put $lookFile "[keyboard]`nbase = static`nbase_color = 112244`n[fixed]`nF1 = 00AA00`n[locks]`non = false`n"
    Put "$slots\2.ini" "[profile]`nname = T2`nlook = zz-selftest-look`n[keyboard]`nbase = static`nbase_color = 0D0E0F`n[macros]`nset = Default`n"
    Start-Sleep -Milliseconds 1800; $f = Frame
    Check 'profile uses its look' ((Key $f 20) -eq '112244' -and (Key $f 3) -eq '00AA00') "key=$(Key $f 20) f1=$(Key $f 3)"
    # the look file goes missing for a moment (backup restore): the profile's own lighting meanwhile, and the look's
    # changes are picked up again once it is back (v1.7 bug: the bridge ignored the look until another file changed)
    Move-Item $lookFile "$lookFile.away"; Start-Sleep -Milliseconds 1800; $fGone = Frame
    Move-Item "$lookFile.away" $lookFile; Start-Sleep -Milliseconds 1800
    Put $lookFile "[keyboard]`nbase = static`nbase_color = 112244`n[fixed]`nF1 = 00AA00`nEsc = 7A1F33`n[locks]`non = false`n"
    Start-Sleep -Milliseconds 1800; $f = Frame
    Check 'look back after going missing' ((Key $fGone 20) -eq '0D0E0F' -and (Key $f 2) -eq '7A1F33') "gone=$(Key $fGone 20) esc=$(Key $f 2)"
    Put "$slots\2.ini" "[profile]`nname = T2`n[keyboard]`nbase = static`nbase_color = 0D0E0F`n[macros]`nset = Default`n"
    Remove-Item $lookFile -ErrorAction SilentlyContinue
    Add-Content "$slots\2.ini" "[wheel]`nmode = scroll`n" -Encoding UTF8; Start-Sleep -Milliseconds 1600
    $kw = Ask 'KEYS'; Check 'wheel mode per profile' ($kw -match 'wheel=scroll') ([regex]'wheel=\S+').Match($kw).Value
    if ($origProfile -ge 1) { [void](Ask "ONBOARD SWITCH $origProfile"); Start-Sleep -Milliseconds 800 }
    }

    # learn mode and macro pause answer
    $l1 = Ask 'LEARN ON'; $l2 = Ask 'LEARN GET'; $l3 = Ask 'LEARN OFF'; $p1 = Ask 'PAUSE 1'; $p0 = Ask 'PAUSE 0'
    Check 'learn mode + pause commands' ($l1 -eq 'LEARN ok' -and $l2 -match '^LEARN n=0' -and $l3 -eq 'LEARN ok' -and $p1 -eq 'PAUSE ok' -and $p0 -eq 'PAUSE ok') "$l2"

    # onboard-memory mode: the bridge hands the lighting back and stops drawing; switching back resumes the frames
    SetIni (($base -replace 'base = effect', "base = effect`ncontrol = onboard") + "name = static`n")
    $st = Ask 'STATUS'; $k = Ask 'KEYS'
    Check 'onboard memory mode' ($st -match 'control=onboard' -and $k -match 'control=onboard' -and $k -match 'fn=\d+,\d+,\d+,\d+,\d+,\d+') ($k -replace '^KEYS ', '')
    SetIni ($base + "name = static`n[fixed]`nEsc = 040506`n")
    $f = Frame; Check 'back to app control' ((Ask 'STATUS') -match 'control=app' -and (Key $f 2) -eq '040506') "esc=$(Key $f 2)"
    Remove-Item $slots -Recurse -Force -ErrorAction SilentlyContinue

    # OpenRGB idle fallback can't be forced while OpenRGB is sending; check the setting parses and holds
    SetIni (($base -replace 'base = effect', "base = follow`nfollow_idle = effect") + "name = static`n")
    $f = Frame; Check 'follow_idle=effect while synced' ((Ask 'STATUS') -match 'base=follow') "esc=$(Key $f 2) (OpenRGB colour while it sends)"

    # app rule: lighting profile + macro set while charmap.exe is in front
    New-Item -ItemType Directory -Force "$data\Macros" | Out-Null
    Put "$data\Macros\_selftest.ini" "[keys]`n"
    Put "$data\Apps.ini" "[charmap.exe]`nprofile = Warm white`nmacros = _selftest`n"   # a rule as v1.3 wrote it
    SetIni ($base + "name = static`n")
    $before = Frame
    # v1.9.5: no window is started or brought to the front - the bridge is told to pretend charmap.exe is in front
    # (-Foreground runs the old way with a real charmap window, which takes the front for a few seconds)
    if ($Foreground) { $p = StartFront } else { $p = $null; [void](Ask 'FRONT charmap.exe'); Start-Sleep -Milliseconds 1500; $frontIsCharmap = 'pretended' }
    $st = Ask 'STATUS'; $during = Frame
    Check 'app rule switches on' ($st -match 'app=charmap\.exe' -and (Key $during 20) -eq 'FFD8A8') "app=$(([regex]'app=(\S+)').Match($st).Groups[1].Value) key=$(Key $during 20) before=$(Key $before 20) charmapInFront=$frontIsCharmap"
    EndFront $p; Start-Sleep -Milliseconds 4500
    $st = Ask 'STATUS'; $after = Frame
    Check 'app rule switches back' ($st -match 'app=-' -and (Key $after 20) -eq (Key $before 20)) "app=$(([regex]'app=(\S+)').Match($st).Groups[1].Value) key=$(Key $after 20)"

    # v1.9 game profile: a rule with its own profile (Games\<exe>.ini naming a look), app only
    New-Item -ItemType Directory -Force "$data\Games" | Out-Null
    Put "$data\Profiles\_selftest game.ini" "[keyboard]`nbase = static`nbase_color = 123ABC`n"
    Put "$data\Games\charmap.exe.ini" "[profile]`nname = Charmap`nlook = _selftest game`n"
    Put "$data\Apps.ini" "[charmap.exe]`nslot = 0`nown = true`n"
    Start-Sleep -Milliseconds 1600
    if ($Foreground) { $p = StartFront } else { $p = $null; [void](Ask 'FRONT charmap.exe'); Start-Sleep -Milliseconds 1500 }
    $st = Ask 'STATUS'; $during = Frame
    Check 'game profile switches on' ($st -match 'app=charmap\.exe' -and (Key $during 20) -eq '123ABC') "app=$(([regex]'app=(\S+)').Match($st).Groups[1].Value) key=$(Key $during 20)"
    EndFront $p; Start-Sleep -Milliseconds 4500
    $st = Ask 'STATUS'; $after = Frame
    Check 'game profile switches back' ($st -match 'app=-' -and (Key $after 20) -eq (Key $before 20)) "key=$(Key $after 20)"

    # indicator finder still answers
    $r = Ask 'IND ROUND 0'; [void](Ask 'IND OFF'); Check 'indicator finder' ($r -match '^IND ids=') $r

    # v1.9.4 firmware update: RELEASE 1 lets go of the keyboard, RELEASE 0 takes it back
    [void](Ask 'RELEASE 1'); Start-Sleep -Milliseconds 800; $rel = Ask 'STATUS'
    [void](Ask 'RELEASE 0'); $back = ''
    foreach ($i in 1..16) { Start-Sleep -Milliseconds 500; $back = Ask 'STATUS'; if ($back -match 'connected=1') { break } }
    Check 'release for a firmware update' ($rel -match 'connected=0' -and $rel -match 'released=1' -and $back -match 'connected=1' -and $back -match 'released=0') "while=$(([regex]'connected=\d').Match($rel).Value) after=$(([regex]'connected=\d').Match($back).Value)"
}
finally {
    [void](Ask 'FRONT -')
    Get-Process charmap -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item "$data\Apps.ini", "$data\Macros\_selftest.ini", "$data\Games\charmap.exe.ini", "$data\Profiles\_selftest game.ini" -ErrorAction SilentlyContinue
    if (Test-Path "$data\Apps.ini.selftest-backup") { Move-Item "$data\Apps.ini.selftest-backup" "$data\Apps.ini" -Force }
    if (-not (Get-ChildItem "$data\Games" -ErrorAction SilentlyContinue)) { Remove-Item "$data\Games" -ErrorAction SilentlyContinue }
    if (-not (Get-ChildItem "$data\Macros" -ErrorAction SilentlyContinue)) { Remove-Item "$data\Macros" -ErrorAction SilentlyContinue }
    Remove-Item "$data\Profiles\zz-selftest-look.ini", "$data\Profiles\zz-selftest-look.ini.away" -ErrorAction SilentlyContinue
    # v1.9: the bridge may hold a test file open for a moment: retry, and never move the backup INTO a left-over folder
    for ($i = 0; $i -lt 20 -and (Test-Path $slots); $i++) { Remove-Item $slots -Recurse -Force -ErrorAction SilentlyContinue; if (Test-Path $slots) { Start-Sleep -Milliseconds 150 } }
    if (Test-Path $slotsBak) {
        if (Test-Path $slots) { Get-ChildItem $slotsBak | Move-Item -Destination $slots -Force; Remove-Item $slotsBak -Recurse -Force }
        else { Move-Item $slotsBak $slots }
    }
    Copy-Item $backup $ini -Force; try { (Get-Item $ini).LastWriteTime = Get-Date } catch { }; Remove-Item $backup -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 1600
    # v1.9.3: switch the keyboard back once more at the very end (a later step may have moved it)
    if ($origProfile -ge 1) { [void](Ask "ONBOARD SWITCH $origProfile"); Start-Sleep -Milliseconds 800 }
    'restored: ' + ((Ask 'STATUS') -replace '.*(base=\S+).*(app=\S+).*', '$1 $2')
    Get-Content "$data\ClaymoreIIBridge.log" -Tail 12 | Where-Object { $_ -match 'App rule|error|Fatal|failed' }
}
