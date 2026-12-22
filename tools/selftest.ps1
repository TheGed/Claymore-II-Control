<#
  Self-test of an INSTALLED Claymore II Control bridge (run after build.ps1 and install/install-simple.ps1).
  Talks to the running bridge over its named pipe (v1.10) and checks: version, every built-in effect, colour lists, lights off,
  fixed key colours (over an effect, in OpenRGB mode, over the battery gauge, on the indicator bars), battery bars
  (off / follow the lighting + charge / my colours with own steps, per profile), profiles 1/2 (switches the keyboard's
  active profile and back, and that a switch sticks), looks + preset preview, learn/pause commands, app rules and the
  indicator finder. It rewrites ClaymoreIIBridge.ini per test (the keyboard flashes) and restores it at the end.
  Needs the keyboard connected. It runs in the background - no window is opened or brought to the front (app rules
  are tested with the bridge's FRONT command) and no sound is played - so it also works on a locked PC.
  v1.9.6: no fixed waits after a settings change - it waits for the bridge's "Settings loaded" line (much faster).
      powershell -ExecutionPolicy Bypass -File tools/selftest.ps1
      -Sound       also plays a Windows sound to see the music effects react (you will hear it)
      -Foreground  tests app rules with a real Character Map window in front (takes the front for a few seconds)
      -Only ids    run only these check groups (ids or wildcards); the summary prints the line for the failed ones
      -From id     start at this group and run the rest;  -List  lists the group ids
  v1.9.10: every group runs on its own: a failure or an error is recorded and the test goes on with the next group.
  It still runs on the real keyboard (user decision 2026-11-25); tools/uitest.ps1 uses the sandbox bridge instead.
#>
param([switch]$Sound, [switch]$Foreground, [string[]]$Only, [string]$From, [switch]$List)
$ErrorActionPreference = 'Stop'
$clock = [Diagnostics.Stopwatch]::StartNew()
$data = "$env:LOCALAPPDATA\ClaymoreIIControl"
$ini = "$data\ClaymoreIIBridge.ini"; $log = "$data\ClaymoreIIBridge.log"
$backup = "$ini.selftest-backup"
$slots = "$data\Slots"; $slotsBak = "$data\Slots.selftest-backup"
# v2.0.6 (review): backups still here = the last run was cut off before it put the real settings back. They are the real
# ones and the live files are test files, so they go back first; a new run never overwrites or deletes them.
if (-not $List) {
if (Test-Path $slotsBak) {
    'the last selftest was cut off: putting your profiles back first'
    if (Test-Path $slots) { Remove-Item $slots -Recurse -Force }
    Move-Item $slotsBak $slots
}
if (Test-Path "$data\Apps.ini.selftest-backup") { Move-Item "$data\Apps.ini.selftest-backup" "$data\Apps.ini" -Force }
if (Test-Path $backup) { 'the last selftest was cut off: putting your settings back first'; Move-Item $backup $ini -Force }
Copy-Item $ini $backup -Force
if (Test-Path "$data\Apps.ini") { Copy-Item "$data\Apps.ini" "$data\Apps.ini.selftest-backup" -Force }   # v1.9: the user's app rules come back at the end
# profile files (v1.4) would lay their lighting over the test settings: move them aside, put them back at the end
if (Test-Path $slots) { Move-Item $slots $slotsBak }
}
# v1.10 (D1): over the bridge's named pipe (tools\bridge-pipe.ps1)
. "$PSScriptRoot\bridge-pipe.ps1"
function Ask($msg) { $r = Ask-Bridge $msg -TimeoutMs 1500; if ($r) { $r } else { 'no reply' } }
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
function Lit($hex) { $c = 0; for ($i = 0; $i + 5 -lt $hex.Length; $i += 6) { if ($hex.Substring($i, 6) -ne '000000') { $c++ } }; $c }
# ---- v1.9.6: wait for the bridge instead of fixed sleeps --------------------------------------------------------------
# A settings change is picked up by the bridge's file watcher at once; it then logs "Settings loaded". Mark the log's
# length before the change, wait for that line after it, then give the next frame a moment to be drawn.
function LogMark() { try { (Get-Item $log).Length } catch { 0 } }
function WaitLoaded($mark, $max = 2500) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while ($sw.ElapsedMilliseconds -lt $max) {
        try {
            $fs = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite,Delete')
            try {
                if ($fs.Length -lt $mark) { $mark = 0 }                       # the log was started anew
                [void]$fs.Seek($mark, 'Begin'); $t = (New-Object IO.StreamReader($fs)).ReadToEnd()
            } finally { $fs.Dispose() }
            if ($t -match 'Settings loaded') { Start-Sleep -Milliseconds 120; return $true }
        } catch { }
        Start-Sleep -Milliseconds 60
    }
    $false
}
# polls until $cond (a scriptblock) is true or $max ms pass; returns the last result
function Until([scriptblock]$cond, $max = 3000) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    do { $r = & $cond; if ($r) { return $r }; Start-Sleep -Milliseconds 100 } while ($sw.ElapsedMilliseconds -lt $max)
    $r
}
# write a test file; the bridge may be reading it at this moment, so retry instead of failing the run (v1.9)
function Put($path, $text) {
    $m = LogMark
    for ($i = 0; $i -lt 30; $i++) { try { [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding $true)); [void](WaitLoaded $m); return } catch { Start-Sleep -Milliseconds 100 } }
    throw "couldn't write $path"
}
function SetIni($text) {
    $m = LogMark
    for ($i = 0; $i -lt 20; $i++) { try { [IO.File]::WriteAllText($ini, $text + "`r`n[debug]`r`ndesk_tests = true`r`n"); break } catch { Start-Sleep -Milliseconds 100 } }   # v1.9.15: FRONT needs [debug] desk_tests
    [void](WaitLoaded $m)
}
function Bars($f) { 108..111 | ForEach-Object { Key $f $_ } }
function LitBars($f) { @(Bars $f | Where-Object { $_ -ne '000000' }).Count }
$script:fails = 0; $script:current = ''; $script:failedIds = @()
function Check($name, $ok, $detail) { if (-not $ok) { $script:fails++; $script:failedIds += $script:current }; '{0,-14} {1,-36} {2}  {3}' -f $script:current, $name, $(if ($ok) { 'PASS' } else { 'FAIL' }), $detail }
function Skip($name, $why) { '{0,-14} {1,-36} SKIP  {2}' -f $script:current, $name, $why }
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
# ---- the check groups (v1.9.10: each runs on its own; a group sets the settings it needs itself) ----------------------
$tests = [ordered]@{}
$tests['status'] = {
    # the version the bridge source says (so this check doesn't need editing every release)
    $want = [regex]::Match((Get-Content "$PSScriptRoot\..\bridge\ClaymoreIIBridge.cs" -Raw), 'const string VERSION = "([^"]+)"').Groups[1].Value
    # v1.9.3: right after the bridge (re)starts the keyboard hasn't reported its active profile yet (profile=0, worst on
    # the dongle). Wait for it; without it the test can't switch back at the end.
    $st = Until { $s = "$(Ask 'STATUS')"; if ($s -match 'connected=1' -and $s -match ' profile=[1-6]') { $s } } 10000
    if (-not $st) { $st = "$(Ask 'STATUS')" }
    Check "status / version $want" ($st -match "version=$([regex]::Escape($want))(\s|$)" -and $st -match 'connected=1') ($st -replace '^STATUS ', '').PadRight(60).Substring(0, 60)
    # v1.9.5 (D5): nobat=1 only with the cable in and the battery disconnected; then no level / charging is reported
    $nb = ([regex]'nobat=(\d)').Match($st).Groups[1].Value; $bt = [int](([regex]'battery=(-?\d+)').Match($st).Groups[1].Value)
    Check 'no-battery flag consistent' ($nb -eq '0' -or ($nb -eq '1' -and $bt -eq -1 -and $st -match 'usb=wired')) "nobat=$nb battery=$bt"
}
$tests['effects'] = {
    # ---- effects: every one lights up; the moving ones move (v1.9.6: all 16, breathe2 is now "breathing" with 2 colours)
    foreach ($fx in 'gradient', 'aurora', 'fire', 'heatmap', 'wave', 'breathing', 'cycle', 'rainbow', 'visor', 'spot', 'starry', 'rain') {
        SetIni ($base + "name = $fx`n"); Start-Sleep -Milliseconds 150   # v1.10: one drawn frame after the reload
        $a = Frame; Start-Sleep -Milliseconds 250; $b = Frame
        $lit = ($a -replace '0', '').Length -gt 0
        $moves = $a -ne $b
        $expectMove = $fx -notin 'gradient', 'heatmap'
        # the typing heatmap only stays still while nobody types: check that it lights, not whether it moves
        Check "effect $fx" ($lit -and ($fx -eq 'heatmap' -or $moves -eq $expectMove)) "lit=$lit moves=$moves esc=$(Key $a 2) last=$(Key $a 107)$(if ($moves -ne $expectMove) { ' changed=' + ((0..($a.Length / 6 - 1) | Where-Object { $a.Substring($_ * 6, 6) -ne $b.Substring($_ * 6, 6) } | Select-Object -First 8) -join ',') })"
    }
}
$tests['colour-lists'] = {
    # gradient ends: left key = colour 1, right side = colour 2 (numpad side decides which key is where)
    SetIni ($base + "name = gradient`n"); $g = Frame
    Check 'gradient blends two colours' ((Key $g 2) -ne (Key $g 15)) "esc=$(Key $g 2) pause=$(Key $g 15)"
    # v1.9.6 colour lists: a 3-colour gradient shows a red, a green and a blue part
    SetIni ($base + "name = gradient`ncolors = FF0000,00FF00,0000FF`n"); $g = Frame
    $dom = @{ r = 0; g = 0; b = 0 }
    for ($i = 2; $i -lt 108; $i++) { $k = Key $g $i; if ($k -eq '000000') { continue }; $r = [Convert]::ToInt32($k.Substring(0, 2), 16); $gg = [Convert]::ToInt32($k.Substring(2, 2), 16); $bb = [Convert]::ToInt32($k.Substring(4, 2), 16)
        if ($r -gt $gg + 60 -and $r -gt $bb + 60) { $dom.r++ } elseif ($gg -gt $r + 60 -and $gg -gt $bb + 60) { $dom.g++ } elseif ($bb -gt $r + 60 -and $bb -gt $gg + 60) { $dom.b++ } }
    Check 'colour list: 3-colour gradient' ($dom.r -gt 0 -and $dom.g -gt 0 -and $dom.b -gt 0) "red=$($dom.r) green=$($dom.g) blue=$($dom.b) keys"
    # 6 colours on a moving effect, and "all colours" off on Rainbow (it then runs through the list only)
    SetIni ($base + "name = wave`ncolors = FF0000,FFFF00,00FF00,00FFFF,0000FF,FF00FF`n"); $a = Frame; Start-Sleep -Milliseconds 250; $b = Frame
    Check 'colour list: 6 colours on wave' ((Lit $a) -gt 50 -and $a -ne $b) "lit=$(Lit $a) moves=$($a -ne $b)"
    SetIni ($base + "name = rainbow`ncolors = FF0000,0000FF`nall_colours = false`n"); $a = Frame
    $green = 0; for ($i = 2; $i -lt 108; $i++) { $k = Key $a $i; if ([Convert]::ToInt32($k.Substring(2, 2), 16) -gt 200 -and [Convert]::ToInt32($k.Substring(0, 2), 16) -lt 60) { $green++ } }
    Check 'rainbow with my colours only' ($green -eq 0 -and (Lit $a) -gt 50) "pure-green keys=$green (none expected)"
}
$tests['lights-off'] = {
    # ---- v1.9.6 lights off: black, but per-key colours stay
    SetIni (($base -replace 'base = effect', 'base = off') + "name = wave`n[fixed]`nEsc = 00FF00`n"); $f = Frame
    Check 'lights off keeps per-key colours' ((Key $f 2) -eq '00FF00' -and (Key $f 20) -eq '000000' -and (Lit $f) -le 6) "esc=$(Key $f 2) lit=$(Lit $f)"
}
$tests['fixed-keys'] = {
    # ---- fixed keys: over an effect, over a static colour and over OpenRGB mode
    SetIni ($base + "name = fire`n[fixed]`nEsc = 00FF00`nSpace = 0000FF`nLogoLeft = FFFFFF`n")
    $f = Frame; Check 'fixed keys over an effect' ((Key $f 2) -eq '00FF00' -and (Key $f 0) -eq 'FFFFFF') "esc=$(Key $f 2) logo=$(Key $f 0)"
    SetIni (($base -replace 'base = effect', 'base = follow') + "name = fire`n[fixed]`nEsc = 00FF00`n")
    $f = Frame; Check 'fixed key in OpenRGB mode' ((Key $f 2) -eq '00FF00') "esc=$(Key $f 2) f1=$(Key $f 3) sync=$((Ask 'STATUS') -match 'sync=1')"
    SetIni (($base -replace 'gauge = off', 'gauge = always') + "name = static`n[fixed]`nF1 = 123456`n")
    $f = Frame; Check 'fixed key beats battery gauge' ((Key $f 3) -eq '123456') "f1=$(Key $f 3) f2=$(Key $f 4)"
    # battery-indicator bars can be painted (Bar1..Bar4 = lights 108..111)
    SetIni ($base + "name = static`n[fixed]`nBar1 = 112233`nBar4 = 445566`n")
    $f = Frame; Check 'fixed colour on indicator bars' ((Key $f 108) -eq '112233' -and (Key $f 111) -eq '445566') "bar1=$(Key $f 108) bar4=$(Key $f 111)"
}
$tests['battery-bars'] = {
    # ---- v1.9.6 battery bars: off, follow the lighting + charge, my colours with my own steps
    function Expect($b, $s) { if ($b -gt $s[0]) { 4 } elseif ($b -gt $s[1]) { 3 } elseif ($b -gt $s[2]) { 2 } else { 1 } }
    $bs = $base -replace 'base = effect', 'base = static' -replace 'base_color = 0040FF', 'base_color = 2050A0'
    SetIni (($bs -replace 'indicator = lighting', 'indicator = off') + "name = static`n"); $f = Frame
    Check 'battery bars off' ((LitBars $f) -eq 0 -and (Key $f 20) -eq '2050A0') "bars=$((Bars $f) -join ' ')"
    $bt = [int](([regex]'battery=(-?\d+)').Match((Ask 'STATUS')).Groups[1].Value)
    if ($bt -lt 0) { Skip 'bars follow lighting + charge' 'no battery level reported'; Skip 'bars in my colours, own steps' 'no battery level reported' }
    else {
        SetIni (($bs -replace 'indicator = lighting', 'indicator = lighting_levels') + "name = static`n"); $f = Frame
        $want = Expect $bt @(75, 50, 25)
        Check 'bars follow lighting + charge' ((LitBars $f) -eq $want -and (Key $f 108) -eq '2050A0') "battery=$bt% lit=$(LitBars $f) want=$want bars=$((Bars $f) -join ' ')"
        $steps = @(([Math]::Min(98, $bt + 1)), ([Math]::Max(2, $bt - 30)), 1)              # charge just under step 1: 3 bars
        if ($steps[1] -ge $steps[0]) { $steps[1] = $steps[0] - 1 }; if ($steps[2] -ge $steps[1]) { $steps[2] = [Math]::Max(1, $steps[1] - 1) }
        SetIni (($bs -replace 'indicator = lighting', "indicator = levels`r`nbar_steps = $($steps -join ',')`r`nbar_colors = 111111,222222,333333,444444") + "name = static`n"); $f = Frame
        $want = Expect $bt $steps; $col = @('111111', '222222', '333333', '444444')[4 - $want]
        Check 'bars in my colours, own steps' ((LitBars $f) -eq $want -and (Key $f 108) -eq $col) "battery=$bt% steps=$($steps -join ',') lit=$(LitBars $f) want=$want colour=$(Key $f 108)"
    }
}
$tests['music'] = {
    # ---- v1.9.4 sound meter / v1.9.5 music effects: draw, report audio=1, never show up as a microphone user
    SetIni ($base + "name = audio`n"); $st = Until { $s = Ask 'STATUS'; if ($s -match ' audio=1') { $s } } 1500; $f = Frame
    if (-not $st) { $st = Ask 'STATUS' }
    $mic = Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\NonPackaged' -EA SilentlyContinue | Where-Object { $_.PSChildName -match 'Claymore' }
    Check 'sound meter effect' ($st -match ' audio=1' -and (Key $f 2) -ne '000000' -and -not $mic) "$(([regex]' audio=\d').Match($st).Value.Trim()) esc=$(Key $f 2) micEntry=$([bool]$mic)"
    if ($Sound) { $loud = PlayFrame 900; '{0,-36} {1}  {2}' -f 'sound meter reacts to sound', 'INFO', "frame changed while a sound played: $($loud -ne $f)" }
    foreach ($fx in 'eq', 'bass') {
        SetIni ($base + "name = $fx`n"); $st = Until { $s = Ask 'STATUS'; if ($s -match ' audio=1') { $s } } 1500
        if (-not $st) { $st = Ask 'STATUS' }
        Check "music effect $fx" ($st -match ' audio=1' -and -not $mic) "$(([regex]' audio=\d').Match($st).Value.Trim())"
        $quiet = Frame
        if ($Sound) { $loud = PlayFrame 1200; '{0,-36} {1}  {2}' -f "$fx reacts to sound", 'INFO', "frame changed while a sound played: $($loud -ne $quiet)" }
    }
    SetIni ($base + "name = static`n")
    Check 'music capture released' ([bool](Until { (Ask 'STATUS') -match ' audio=0' } 4000)) ''
}
$tests['focus'] = {
    # ---- v1.9.4 focus timer: F1..F12 show the time left (600 of 1500 s = 5 keys red, the rest black); FLASH lights Esc
    [void](Ask 'FOCUS focus 600 1500 0'); Start-Sleep -Milliseconds 200; $f = Frame
    Check 'focus timer on the F-row' ((Key $f 3) -eq 'FF1818' -and (Key $f 7) -eq 'FF1818' -and (Key $f 8) -eq '000000' -and (Key $f 14) -eq '000000') "f1=$(Key $f 3) f5=$(Key $f 7) f6=$(Key $f 8) f12=$(Key $f 14)"
    [void](Ask 'FOCUS focus 600 1500 1'); Start-Sleep -Milliseconds 200; $f = Frame      # paused: dim (breathing 20-55 %)
    Check 'focus paused is dim' ((Key $f 3) -ne 'FF1818' -and (Key $f 3) -ne '000000' -and (Key $f 8) -eq '000000') "f1=$(Key $f 3) f6=$(Key $f 8)"
    [void](Ask 'FOCUS break 300 300 2 112233'); Start-Sleep -Milliseconds 200; $f = Frame  # ready, own colour: all 12 faint
    Check 'focus ready look + own colour' ((Key $f 14) -ne '000000' -and (Key $f 14) -ne '112233' -and (Key $f 3) -ne '000000') "f1=$(Key $f 3) f12=$(Key $f 14)"
    $r = Ask 'FOCUS OFF'; Start-Sleep -Milliseconds 200; $f = Frame
    Check 'focus timer off again' ($r -match 'toggles=\d+' -and (Key $f 8) -ne '000000') "reply=$r f6=$(Key $f 8)"
    [void](Ask 'FLASH esc 00FF00'); Start-Sleep -Milliseconds 100; $f = Frame
    Check 'flash a light (Esc)' ((Key $f 2) -eq '00FF00') "esc=$(Key $f 2)"
    [void](Until { (Key (Frame) 2) -eq 'FFC800' } 3500)        # the flash blinks: wait until it is over
    # v1.9.5 used-up F keys: a colour, or "none" = the lighting shows through (static effect FFC800 here)
    [void](Ask 'FOCUS focus 600 1500 0 FF1818 0000FF'); Start-Sleep -Milliseconds 200; $f = Frame
    $spentColour = Key $f 8
    [void](Ask 'FOCUS focus 600 1500 0 FF1818 none'); Start-Sleep -Milliseconds 200; $f = Frame
    Check 'focus used-up keys: colour / lighting' ($spentColour -eq '0000FF' -and (Key $f 8) -eq 'FFC800' -and (Key $f 3) -eq 'FF1818') "colour=$spentColour lighting=$(Key $f 8)"
    [void](Ask 'FOCUS OFF')
    # v1.9.8: focus mode on (F-row off: FOCUS AWAKE) = the keyboard never sleeps (code FF), back after FOCUS OFF
    $n0 = @(Get-Content $log).Count
    [void](Ask 'FOCUS AWAKE')
    $on = [bool](Until { @(Get-Content $log | Select-Object -Skip $n0) -match 'sleep=never \(focus mode\)' } 3000)
    $n0 = @(Get-Content $log).Count
    [void](Ask 'FOCUS OFF')
    $off = [bool](Until { @(Get-Content $log | Select-Object -Skip $n0) -match 'Keyboard settings applied: sleep=(?!never \(focus)' } 3000)
    Check 'focus mode: keyboard never sleeps' ($on -and $off -and (Key (Frame) 8) -ne '000000') "on=$on off=$off"
}
$tests['brightness'] = {
    # v1.9.5 brightness: [effect] brightness also dims a static colour; per-key colours have their own brightness
    $dim = ($base -replace 'base = effect', 'base = static' -replace 'brightness = 100', 'brightness = 50' -replace 'base_color = 0040FF', "base_color = 0040FF`r`nfixed_brightness = 50") + "name = static`n[fixed]`nEsc = FF0000`n"
    SetIni $dim; $f = Frame
    Check 'brightness: static colour + per-key' ((Key $f 8) -eq '00207F' -and (Key $f 2) -eq '7F0000') "f6=$(Key $f 8) esc=$(Key $f 2)"
    SetIni ($base + "name = static`n")
}
$tests['profiles'] = {
    # ---- profiles: Slots\<n>.ini follows the keyboard's active profile. These switch the keyboard's own profile, so
    # they need it awake (asleep on the dongle it reports profile=0).
    $kbAwake = (Ask 'STATUS') -match ' profile=[1-6]'
    if (-not $kbAwake) {
        foreach ($t in 'profile 1 / 2 lighting', 'profile switch sticks', 'battery lights per profile', 'profile uses its look', 'preset preview', 'look back after going missing', 'wheel mode per profile') { Skip $t 'keyboard asleep (no profile reported); press a key and run again' }
    }
    if ($kbAwake) {
    New-Item -ItemType Directory -Force $slots | Out-Null
    Put "$slots\1.ini" "[profile]`nname = T1`n[keyboard]`nbase = static`nbase_color = 0A0B0C`n[macros]`nset = Default`n"
    Put "$slots\2.ini" "[profile]`nname = T2`n[keyboard]`nbase = static`nbase_color = 0D0E0F`n[macros]`nset = Default`n"
    [void](Ask 'ONBOARD SWITCH 1'); $f1 = Until { $f = Frame; if ((Key $f 20) -eq '0A0B0C') { $f } } 3000; if (-not $f1) { $f1 = Frame }
    [void](Ask 'ONBOARD SWITCH 2'); $f2 = Until { $f = Frame; if ((Key $f 20) -eq '0D0E0F') { $f } } 3000; if (-not $f2) { $f2 = Frame }
    Check 'profile 1 / 2 lighting' ((Key $f1 20) -eq '0A0B0C' -and (Key $f2 20) -eq '0D0E0F') "p1=$(Key $f1 20) p2=$(Key $f2 20)"
    # v1.9.6 (user: "sometimes turns back to the old one"): right after a switch the bridge reports the new profile and
    # keeps it - 3 quick switches, the last one wins and stays for 3 s
    foreach ($n in 1, 3, 1) { [void](Ask "ONBOARD SWITCH $n"); Start-Sleep -Milliseconds 120 }   # 3 different profiles: the keyboard drops one sent while it loads
    $seen = @(); foreach ($i in 1..10) { $seen += ([regex]' profile=(\d+)').Match((Ask 'STATUS')).Groups[1].Value; Start-Sleep -Milliseconds 300 }
    Check 'profile switch sticks' (@($seen | Where-Object { $_ -ne '1' }).Count -eq 0) "reported: $($seen -join ',')"
    [void](Ask 'ONBOARD SWITCH 2'); [void](Until { (Ask 'STATUS') -match ' profile=2' } 3000)
    # v1.9.6: battery lights are per profile (the profile's file beats the main settings)
    Put "$slots\2.ini" "[profile]`nname = T2`n[keyboard]`nbase = static`nbase_color = 0D0E0F`n[macros]`nset = Default`n[battery]`nindicator = off`n"
    $f = Frame; Check 'battery lights per profile' ((LitBars $f) -eq 0 -and (Key $f 20) -eq '0D0E0F') "bars=$((Bars $f) -join ' ') (main says: follow the lighting)"

    # v1.6 looks: a profile names its look (Profiles\<name>.ini = lighting + its own fixed keys)
    $lookFile = "$data\Profiles\zz-selftest-look.ini"; New-Item -ItemType Directory -Force "$data\Profiles" | Out-Null
    $pvFile = "$data\Profiles\zz-selftest-preview.ini"
    [IO.File]::WriteAllText($lookFile, "[keyboard]`nbase = static`nbase_color = 112244`n[fixed]`nF1 = 00AA00`n[locks]`non = false`n")
    [IO.File]::WriteAllText($pvFile, "[keyboard]`nbase = static`nbase_color = 5A1E00`n[locks]`non = false`n")
    Put "$slots\2.ini" "[profile]`nname = T2`nlook = zz-selftest-look`n[keyboard]`nbase = static`nbase_color = 0D0E0F`n[macros]`nset = Default`n"
    $f = Frame
    Check 'profile uses its look' ((Key $f 20) -eq '112244' -and (Key $f 3) -eq '00AA00') "key=$(Key $f 20) f1=$(Key $f 3)"
    # v1.9.6 preset preview: PREVIEW shows another look at once, "PREVIEW -" goes back to the profile's
    [void](Ask 'PREVIEW zz-selftest-preview'); $fp = Until { $x = Frame; if ((Key $x 20) -eq '5A1E00') { $x } } 2500; if (-not $fp) { $fp = Frame }
    [void](Ask 'PREVIEW -'); $fb = Until { $x = Frame; if ((Key $x 20) -eq '112244') { $x } } 2500; if (-not $fb) { $fb = Frame }
    Check 'preset preview + back' ((Key $fp 20) -eq '5A1E00' -and (Key $fb 20) -eq '112244') "preview=$(Key $fp 20) back=$(Key $fb 20)"
    # the look file goes missing for a moment (backup restore): the profile's own lighting meanwhile, and the look's
    # changes are picked up again once it is back (v1.7 bug: the bridge ignored the look until another file changed)
    $m = LogMark; Move-Item $lookFile "$lookFile.away"; [void](WaitLoaded $m); $fGone = Frame
    $m = LogMark; Move-Item "$lookFile.away" $lookFile; [void](WaitLoaded $m)
    Put $lookFile "[keyboard]`nbase = static`nbase_color = 112244`n[fixed]`nF1 = 00AA00`nEsc = 7A1F33`n[locks]`non = false`n"
    $f = Frame
    Check 'look back after going missing' ((Key $fGone 20) -eq '0D0E0F' -and (Key $f 2) -eq '7A1F33') "gone=$(Key $fGone 20) esc=$(Key $f 2)"
    Put "$slots\2.ini" "[profile]`nname = T2`n[keyboard]`nbase = static`nbase_color = 0D0E0F`n[macros]`nset = Default`n[wheel]`nmode = scroll`n"
    Remove-Item $lookFile, $pvFile -ErrorAction SilentlyContinue
    $kw = Ask 'KEYS'; Check 'wheel mode per profile' ($kw -match 'wheel=scroll') ([regex]'wheel=\S+').Match($kw).Value
    if ($origProfile -ge 1) { [void](Ask "ONBOARD SWITCH $origProfile") }
    }
}
$tests['learn-pause'] = {
    # learn mode and macro pause answer
    $l1 = Ask 'LEARN ON'; $l2 = Ask 'LEARN GET'; $l3 = Ask 'LEARN OFF'; $p1 = Ask 'PAUSE 1'; $p0 = Ask 'PAUSE 0'
    Check 'learn mode + pause commands' ($l1 -eq 'LEARN ok' -and $l2 -match '^LEARN n=0' -and $l3 -eq 'LEARN ok' -and $p1 -eq 'PAUSE ok' -and $p0 -eq 'PAUSE ok') "$l2"
}
$tests['onboard-mode'] = {
    # onboard-memory mode: the bridge hands the lighting back and stops drawing; switching back resumes the frames
    SetIni (($base -replace 'base = effect', "base = effect`ncontrol = onboard") + "name = static`n")
    $st = Ask 'STATUS'; $k = Ask 'KEYS'
    Check 'onboard memory mode' ($st -match 'control=onboard' -and $k -match 'control=onboard' -and $k -match 'fn=\d+,\d+,\d+,\d+,\d+,\d+') ($k -replace '^KEYS ', '')
    SetIni ($base + "name = static`n[fixed]`nEsc = 040506`n")
    $f = Until { $x = Frame; if ((Key $x 2) -eq '040506') { $x } } 2000; if (-not $f) { $f = Frame }
    Check 'back to app control' ((Ask 'STATUS') -match 'control=app' -and (Key $f 2) -eq '040506') "esc=$(Key $f 2)"
    for ($i = 0; $i -lt 20 -and (Test-Path $slots); $i++) { Remove-Item $slots -Recurse -Force -ErrorAction SilentlyContinue; if (Test-Path $slots) { Start-Sleep -Milliseconds 150 } }
}
$tests['follow-idle'] = {
    # OpenRGB idle fallback can't be forced while OpenRGB is sending; check the setting parses and holds
    SetIni (($base -replace 'base = effect', "base = follow`nfollow_idle = effect") + "name = static`n")
    $f = Frame; Check 'follow_idle=effect while synced' ((Ask 'STATUS') -match 'base=follow') "esc=$(Key $f 2) (OpenRGB colour while it sends)"
}
$tests['app-rule'] = {
    # app rule: lighting profile + macro set while charmap.exe is in front
    New-Item -ItemType Directory -Force "$data\Macros" | Out-Null
    [IO.File]::WriteAllText("$data\Macros\_selftest.ini", "[keys]`n")
    [IO.File]::WriteAllText("$data\Profiles\_selftest warm.ini", "[keyboard]`nbase = static`nbase_color = FFD8A8`n")
    [IO.File]::WriteAllText("$data\Apps.ini", "[charmap.exe]`nprofile = _selftest warm`nmacros = _selftest`n")   # a rule as v1.3 wrote it
    SetIni ($base + "name = static`n")
    $before = Frame
    # no window is started or brought to the front - the bridge is told to pretend charmap.exe is in front
    # (-Foreground runs the old way with a real charmap window, which takes the front for a few seconds)
    if ($Foreground) { $p = StartFront } else { $p = $null; [void](Ask 'FRONT charmap.exe'); $frontIsCharmap = 'pretended' }
    $st = Until { $s = Ask 'STATUS'; if ($s -match 'app=charmap\.exe') { $s } } 4000; if (-not $st) { $st = Ask 'STATUS' }
    $during = Until { $x = Frame; if ((Key $x 20) -eq 'FFD8A8') { $x } } 2000; if (-not $during) { $during = Frame }
    Check 'app rule switches on' ($st -match 'app=charmap\.exe' -and (Key $during 20) -eq 'FFD8A8') "app=$(([regex]'app=(\S+)').Match($st).Groups[1].Value) key=$(Key $during 20) before=$(Key $before 20) charmapInFront=$frontIsCharmap"
    EndFront $p
    $st = Until { $s = Ask 'STATUS'; if ($s -match 'app=-') { $s } } 7000; if (-not $st) { $st = Ask 'STATUS' }
    $after = Until { $x = Frame; if ((Key $x 20) -eq (Key $before 20)) { $x } } 2000; if (-not $after) { $after = Frame }
    Check 'app rule switches back' ($st -match 'app=-' -and (Key $after 20) -eq (Key $before 20)) "app=$(([regex]'app=(\S+)').Match($st).Groups[1].Value) key=$(Key $after 20)"
}
$tests['game-profile'] = {
    SetIni ($base + "name = static`n"); $before = Frame      # v1.9.10: on its own (it used the app-rule group's frame)
    # v1.9 game profile: a rule with its own profile (Games\<exe>.ini naming a look), app only
    New-Item -ItemType Directory -Force "$data\Games" | Out-Null
    [IO.File]::WriteAllText("$data\Profiles\_selftest game.ini", "[keyboard]`nbase = static`nbase_color = 123ABC`n")
    [IO.File]::WriteAllText("$data\Games\charmap.exe.ini", "[profile]`nname = Charmap`nlook = _selftest game`n")
    Put "$data\Apps.ini" "[charmap.exe]`nslot = 0`nown = true`n"
    if ($Foreground) { $p = StartFront } else { $p = $null; [void](Ask 'FRONT charmap.exe') }
    $st = Until { $s = Ask 'STATUS'; if ($s -match 'app=charmap\.exe') { $s } } 4000; if (-not $st) { $st = Ask 'STATUS' }
    $during = Until { $x = Frame; if ((Key $x 20) -eq '123ABC') { $x } } 2000; if (-not $during) { $during = Frame }
    Check 'game profile switches on' ($st -match 'app=charmap\.exe' -and (Key $during 20) -eq '123ABC') "app=$(([regex]'app=(\S+)').Match($st).Groups[1].Value) key=$(Key $during 20)"
    EndFront $p
    $st = Until { $s = Ask 'STATUS'; if ($s -match 'app=-') { $s } } 7000; if (-not $st) { $st = Ask 'STATUS' }
    $after = Until { $x = Frame; if ((Key $x 20) -eq (Key $before 20)) { $x } } 2000; if (-not $after) { $after = Frame }
    Check 'game profile switches back' ($st -match 'app=-' -and (Key $after 20) -eq (Key $before 20)) "key=$(Key $after 20)"
}
$tests['indicator-finder'] = {
    # indicator finder still answers
    $r = Ask 'IND ROUND 0'; [void](Ask 'IND OFF'); Check 'indicator finder' ($r -match '^IND ids=') $r
}
$tests['release'] = {
    # v1.9.4 firmware update: RELEASE 1 lets go of the keyboard, RELEASE 0 takes it back
    [void](Ask 'RELEASE 1'); $rel = Until { $s = Ask 'STATUS'; if ($s -match 'connected=0') { $s } } 2000; if (-not $rel) { $rel = Ask 'STATUS' }
    [void](Ask 'RELEASE 0')
    $back = Until { $s = Ask 'STATUS'; if ($s -match 'connected=1') { $s } } 8000; if (-not $back) { $back = Ask 'STATUS' }
    Check 'release for a firmware update' ($rel -match 'connected=0' -and $rel -match 'released=1' -and $back -match 'connected=1' -and $back -match 'released=0') "while=$(([regex]'connected=\d').Match($rel).Value) after=$(([regex]'connected=\d').Match($back).Value)"
}

if ($List) { $tests.Keys; return }      # nothing was moved aside (see the top), so nothing to put back
$run = @($tests.Keys)
if ($From) { $i = $run.IndexOf($From); if ($i -ge 0) { $run = $run[$i..($run.Count - 1)] } }
if ($Only) { $Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ }); $run = @($run | Where-Object { $id = $_; @($Only | Where-Object { $id -like $_ }).Count -gt 0 }) }
try {
    # the keyboard's profile before the test (switched back at the end); right after the bridge (re)starts it isn't
    # reported yet (profile=0, worst on the dongle): wait for it
    $st0 = Until { $s = "$(Ask 'STATUS')"; if ($s -match 'connected=1' -and $s -match ' profile=[1-6]') { $s } } 10000
    if (-not $st0) { $st0 = "$(Ask 'STATUS')" }
    $origProfile = [int](([regex]' profile=(\d+)').Match($st0).Groups[1].Value)
    if ($origProfile -lt 1) { $origProfile = [int](([regex]'(?m)^\s*active\s*=\s*(\d)').Match((Get-Content $ini -Raw)).Groups[1].Value) }
    foreach ($id in $run) {
        $script:current = $id
        try { & $tests[$id] }
        catch { $script:fails++; $script:failedIds += $id; '{0,-14} {1,-36} FAIL  {2}' -f $id, 'ERROR', "$($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))"; try { [void](Ask 'FRONT -'); [void](Ask 'PREVIEW -'); [void](Ask 'FOCUS OFF') } catch { } }
    }
}
catch { $script:fails++; "ERROR: $($_.Exception.Message)  (line $($_.InvocationInfo.ScriptLineNumber))" }
finally {
    [void](Ask 'FRONT -'); [void](Ask 'PREVIEW -'); [void](Ask 'FOCUS OFF')
    Get-Process charmap -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item "$data\Apps.ini", "$data\Macros\_selftest.ini", "$data\Games\charmap.exe.ini", "$data\Profiles\_selftest game.ini", "$data\Profiles\_selftest warm.ini" -ErrorAction SilentlyContinue
    if (Test-Path "$data\Apps.ini.selftest-backup") { Move-Item "$data\Apps.ini.selftest-backup" "$data\Apps.ini" -Force }
    if (-not (Get-ChildItem "$data\Games" -ErrorAction SilentlyContinue)) { Remove-Item "$data\Games" -ErrorAction SilentlyContinue }
    if (-not (Get-ChildItem "$data\Macros" -ErrorAction SilentlyContinue)) { Remove-Item "$data\Macros" -ErrorAction SilentlyContinue }
    Remove-Item "$data\Profiles\zz-selftest-look.ini", "$data\Profiles\zz-selftest-look.ini.away", "$data\Profiles\zz-selftest-preview.ini" -ErrorAction SilentlyContinue
    # v1.9: the bridge may hold a test file open for a moment: retry, and never move the backup INTO a left-over folder
    for ($i = 0; $i -lt 20 -and (Test-Path $slots); $i++) { Remove-Item $slots -Recurse -Force -ErrorAction SilentlyContinue; if (Test-Path $slots) { Start-Sleep -Milliseconds 150 } }
    if (Test-Path $slotsBak) {
        if (Test-Path $slots) { Get-ChildItem $slotsBak | Move-Item -Destination $slots -Force; Remove-Item $slotsBak -Recurse -Force }
        else { Move-Item $slotsBak $slots }
    }
    $m = LogMark
    Copy-Item $backup $ini -Force; try { (Get-Item $ini).LastWriteTime = Get-Date } catch { }; Remove-Item $backup -ErrorAction SilentlyContinue
    [void](WaitLoaded $m)
    # v1.9.3: switch the keyboard back once more at the very end (a later step may have moved it)
    if ($origProfile -ge 1) { [void](Ask "ONBOARD SWITCH $origProfile"); [void](Until { (Ask 'STATUS') -match " profile=$origProfile" } 2000) }
    'restored: ' + ((Ask 'STATUS') -replace '.*(base=\S+).*(app=\S+).*', '$1 $2')
    Get-Content $log -Tail 12 | Where-Object { $_ -match 'App rule|error|Fatal|failed' }
    $bad = @($script:failedIds | Sort-Object -Unique)
    if ($bad.Count) { "rerun the failed ones: powershell -ExecutionPolicy Bypass -File tools/selftest.ps1 -Only $($bad -join ',')" }
    "selftest: $(if ($script:fails) { "$($script:fails) FAILED" } else { 'all passed' }) ($($run.Count) groups) in $([int]$clock.Elapsed.TotalSeconds) s"
}
