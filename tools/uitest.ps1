<#
  UI smoke test of the INSTALLED Claymore II Control app through Windows UI Automation (no mouse or keyboard input,
  works with the window in the background or the PC locked). Opens every page, picks the new effects, sets a fixed
  key colour from the macro editor, saves and removes an app rule. Restores ClaymoreIIBridge.ini and puts the app back
  in the tray at the end.
      powershell -ExecutionPolicy Bypass -File tools/uitest.ps1
#>
# UI smoke test of Claymore II Control through Windows UI Automation (works without the window being in front).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$AE = [System.Windows.Automation.AutomationElement]
$data = "$env:LOCALAPPDATA\ClaymoreIIControl"; $ini = "$data\ClaymoreIIBridge.ini"
$backup = "$ini.selftest-backup"; Copy-Item $ini $backup -Force
$slots = "$data\Slots"; $slotsBak = "$data\Slots.uitest-backup"
if (Test-Path $slots) { Remove-Item $slotsBak -Recurse -Force -ErrorAction SilentlyContinue; Copy-Item $slots $slotsBak -Recurse }
$looks = "$data\Profiles"; $looksBak = "$data\Profiles.uitest-backup"     # v1.6 looks (all lighting)
if (Test-Path $looks) { Remove-Item $looksBak -Recurse -Force -ErrorAction SilentlyContinue; Copy-Item $looks $looksBak -Recurse }
function Ask($msg) {
    $u = New-Object System.Net.Sockets.UdpClient(0); $u.Client.ReceiveTimeout = 1500
    $ep = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, 5570)
    $b = [Text.Encoding]::ASCII.GetBytes($msg); [void]$u.Send($b, $b.Length, $ep)
    $r = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
    try { [Text.Encoding]::ASCII.GetString($u.Receive([ref]$r)) } catch { 'no reply' } finally { $u.Close() }
}
# the profile being edited = the keyboard's active profile (lighting settings live in Slots\<n>.ini since v1.4)
function SlotText() { $n = ([regex]'profile=(\d+)').Match((Ask 'STATUS')).Groups[1].Value; if (-not $n -or $n -eq '-1') { $n = 1 }; Get-Content "$slots\$n.ini" -Raw }
$exe = "$env:LOCALAPPDATA\Programs\ClaymoreIIControl\ClaymoreIIControl.exe"
function Check($name, $ok, $detail) { '{0,-40} {1}  {2}' -f $name, $(if ($ok) { 'PASS' } else { 'FAIL' }), $detail }
function ById($root, $id) {
    $c = New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id)
    $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}
function ByName($root, $name) {
    $c = New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $name)
    $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $c)
}
function Pat($el, $p) { $el.GetCurrentPattern($p) }
function SelectItem($combo, $text) {
    (Pat $combo ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Expand(); Start-Sleep -Milliseconds 300
    $it = ByName $combo $text
    if (-not $it) { throw "item '$text' not found in $($combo.Current.AutomationId)" }
    (Pat $it ([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
    (Pat $combo ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Collapse(); Start-Sleep -Milliseconds 300
}
function Click($el) { (Pat $el ([System.Windows.Automation.InvokePattern]::Pattern)).Invoke(); Start-Sleep -Milliseconds 400 }
function Page($win, $contains) {
    $nav = ById $win 'Nav'
    $items = $nav.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($i in $items) { if ($i.Current.Name -like "*$contains*") { (Pat $i ([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select(); Start-Sleep -Milliseconds 500; return } }
    throw "page '$contains' not found"
}
function IniText() { Get-Content $ini -Raw }
# the active profile's look file (v1.6: lighting and fixed keys live there)
function LookText() { $l = ([regex]'(?m)^look = (.+)$').Match((SlotText)).Groups[1].Value.Trim(); if ($l) { Get-Content "$looks\$l.ini" -Raw } else { '' } }
function Tab($win, $name) {
    $c = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::TabItem)
    foreach ($t in $win.FindAll([System.Windows.Automation.TreeScope]::Descendants, $c)) {
        if ($t.Current.Name -eq $name) { (Pat $t ([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select(); Start-Sleep -Milliseconds 600; return }
    }
    throw "tab '$name' not found"
}

Get-Process ClaymoreIIControl -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1
$p = Start-Process $exe -PassThru
try {
    $win = $null
    foreach ($n in 1..40) {
        Start-Sleep -Milliseconds 500; $p.Refresh()
        if ($p.HasExited) { throw 'the app exited at start' }
        if ($p.MainWindowHandle -ne 0) { $win = $AE::FromHandle($p.MainWindowHandle); if ($win -and (ById $win 'Nav')) { break } }
    }
    Check 'app window opens' ($null -ne $win) "title=$($win.Current.Name)"

    foreach ($pg in 'Home', 'Profiles', 'Lighting', 'Keys', 'Apps', 'Device', 'Settings') { Page $win $pg; $p.Refresh(); if ($p.HasExited) { throw "crashed on page $pg" } }
    Page $win 'Profiles'; foreach ($t in 'Profiles', 'Stored on keyboard') { Tab $win $t }
    Page $win 'Lighting'; foreach ($t in 'Looks', 'Fixed keys', 'Battery lights') { Tab $win $t }
    Page $win 'Keys'; foreach ($t in 'Keys', 'Groups', 'Macro sets', 'Wheel') { Tab $win $t }
    Page $win 'Device'; foreach ($t in 'Battery', 'Power', 'Layout & checks') { Tab $win $t }
    $p.Refresh()
    Check 'all 7 pages + tabs open' (-not $p.HasExited -and (ById $win 'OnbInfo') -eq $null) ''
    Page $win 'Home'
    Check 'home: keyboard profiles card' ((ById $win 'OnbInfo') -ne $null -and (ById $win 'CtlAppHome') -ne $null) "$((ById $win 'OnbInfo').Current.Name)"

    # Lighting > Looks: new effects are listed and selectable
    Page $win 'Lighting'; Tab $win 'Looks'
    Check 'preview on the Lighting tab' ((ByName $win 'Esc') -ne $null) ''      # panels aren't in the UIA tree: look for a key label
    (Pat (ById $win 'SrcEffect') ([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select(); Start-Sleep -Milliseconds 300
    foreach ($fx in 'Fire', 'Aurora', 'Typing heatmap', 'Gradient (still)') { SelectItem (ById $win 'EffectBox') $fx }
    Start-Sleep -Milliseconds 800
    Check 'effect saved in the active look' ((LookText) -match '(?m)^name = gradient') (ById $win 'Color1Label').Current.Name
    Check 'looks on Lighting' ((ById $win 'LookBox') -ne $null -and (ById $win 'LocksOnBox') -ne $null) ''
    Page $win 'Profiles'; Tab $win 'Profiles'
    $pb = ById $win 'ProfileBox'; (Pat $pb ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Expand(); Start-Sleep -Milliseconds 300
    $items = $pb.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
    (Pat $pb ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Collapse()
    Check 'six profiles' ($items.Count -eq 6) "profiles=$($items.Count)"
    Check 'profile picks its look' ((ById $win 'ProfileLookBox') -ne $null) ''

    # Keys > Wheel: next-mode key can move to another key (saved in the profile)
    Page $win 'Keys'; Tab $win 'Wheel'
    Check 'map pinned on Keys & macros' ((ByName $win 'Esc') -ne $null) ''
    SelectItem (ById $win 'WheelCycleKeyBox') 'M2 (numpad)'; Start-Sleep -Milliseconds 800
    Check 'wheel: next-mode key moves to M2' ((SlotText) -match '(?m)^cycle_key = M2') "$((ById $win 'WheelHint').Current.Name)"
    SelectItem (ById $win 'WheelCycleKeyBox') 'M3 (numpad)'; Start-Sleep -Milliseconds 500

    # Lighting > Fixed keys (paint) and Keys > Keys (macro editor): fixed colour for a key
    Page $win 'Lighting'; Tab $win 'Fixed keys'
    Check 'paint controls on Lighting' ((ById $win 'PaintToggle') -ne $null -and (ById $win 'EraseToggle') -ne $null) "info=$((ById $win 'PaintInfo').Current.Name)"
    # paint / eraser switch off when leaving the Fixed keys tab (user, 2026-11-13); nothing is painted here
    $tg = [System.Windows.Automation.TogglePattern]::Pattern
    (Pat (ById $win 'EraseToggle') $tg).Toggle(); Start-Sleep -Milliseconds 300
    $on = (Pat (ById $win 'EraseToggle') $tg).Current.ToggleState -eq 'On'
    Tab $win 'Looks'; Tab $win 'Fixed keys'
    Check 'eraser off after a tab switch' ($on -and (Pat (ById $win 'EraseToggle') $tg).Current.ToggleState -eq 'Off') "was on=$on"
    Page $win 'Keys'; Tab $win 'Keys'
    SelectItem (ById $win 'MacroKey') 'F9'
    $cb = ById $win 'MacroFixed'
    # the user's own look may already give F9 a fixed colour (e.g. an F-keys group): start from "off" (restored at the end)
    if ((Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Current.ToggleState -eq 'On') { (Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 800 }
    (Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 1800
    $u = New-Object System.Net.Sockets.UdpClient(0); $u.Client.ReceiveTimeout = 1500
    $ep = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, 5570); $b = [Text.Encoding]::ASCII.GetBytes('FRAME'); [void]$u.Send($b, $b.Length, $ep)
    $r = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0); $f = ([Text.Encoding]::ASCII.GetString($u.Receive([ref]$r)) -split ' ')[2]; $u.Close()
    $m = [regex]::Match((LookText), '(?m)^F9 = ([0-9A-F]{6})')
    Check 'macro editor: fixed colour on' ($m.Success -and $f.Substring(11 * 6, 6) -eq $m.Groups[1].Value) "ini F9=$($m.Groups[1].Value) keyboard F9=$($f.Substring(66, 6))"
    (Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 800
    Check 'macro editor: fixed colour off' (-not ((LookText) -match '(?m)^F9 = [0-9A-F]{6}')) ''
    SelectItem (ById $win 'MacroKey') 'F8'
    $mt = ById $win 'MacroType'; $sel = (Pat $mt ([System.Windows.Automation.SelectionPattern]::Pattern)).Current.GetSelection()
    Check 'unset key shows Default action' ($sel.Count -eq 1 -and $sel[0].Current.Name -like 'Default*') "shown=$($sel[0].Current.Name)"
    SelectItem (ById $win 'MacroKey') 'Wheel'
    Check 'wheel: direction row + link to its settings' ((ById $win 'WheelEditNote') -ne $null -and (ByName $win 'Wheel settings…') -ne $null) "$((ById $win 'WheelEditNote').Current.Name)"
    Tab $win 'Macro sets'
    $sets = ById $win 'MacroSetBox'
    Check 'macro set selector' ($sets -ne $null) "for=$((ById $win 'MacroSetFor').Current.Name)"
    Tab $win 'Keys'
    SelectItem (ById $win 'MacroKey') 'Bar1'
    $note = ById $win 'MacroLightNote'; $type = ById $win 'MacroType'
    Check 'light-only editor (Bar1)' ($note -and -not $note.Current.IsOffscreen -and (-not $type -or $type.Current.IsOffscreen) -and (ById $win 'MacroFixed').Current.IsEnabled) ''
    SelectItem (ById $win 'MacroKey') 'M1'
    $t = ById $win 'MacroType'; $rec = $t -and -not $t.Current.IsOffscreen; $pick = ById $win 'MacroValue'; $fx = (ById $win 'MacroFixed').Current.IsEnabled
    Check 'numpad M1 in key list, macro editor' ($rec -and -not $fx) "editor=$([bool]$rec) value box=$([bool]$pick) colourOn=$fx (value box only for actions that need one)"
    $sel = (Pat $t ([System.Windows.Automation.SelectionPattern]::Pattern)).Current.GetSelection()
    Check 'M1 shows its real state (not "does what it normally does")' ($sel.Count -eq 1 -and $sel[0].Current.Name -notlike '*normally*') "shown=$($sel[0].Current.Name)"

    # Apps & games: save and remove a rule
    Page $win 'Apps'
    $box = ById $win 'AppExe'
    (Pat $box ([System.Windows.Automation.ValuePattern]::Pattern)).SetValue('SelfTest Game'); Start-Sleep -Milliseconds 300
    $name2 = ([regex]'(?m)^name = (.+)$').Match((Get-Content "$slots\2.ini" -Raw)).Groups[1].Value.Trim()
    SelectItem (ById $win 'AppProfile') "2 · $name2"
    Click (ByName $win 'Save rule')
    $apps = if (Test-Path "$data\Apps.ini") { Get-Content "$data\Apps.ini" -Raw } else { '' }
    Check 'app rule saved' ($apps -match '\[selftest game\.exe\]' -and $apps -match 'slot = 2') "msg=$((ById $win 'AppMsg').Current.Name)"
    $list = ById $win 'AppList'
    $rows = $list.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)
    Check 'rule listed' ($rows.Count -ge 1) "rows=$($rows.Count) now=$((ById $win 'AppNow').Current.Name)"
    Click (ByName $win 'Remove')
    $apps = if (Test-Path "$data\Apps.ini") { Get-Content "$data\Apps.ini" -Raw } else { '' }
    Check 'app rule removed' (-not ($apps -match 'selftest')) ''

    # Keyboard: battery indicator test, learn button
    Page $win 'Device'; Tab $win 'Layout & checks'
    Check 'learn button' ((ByName $win 'Learn the numpad keys (M1–M4, wheel)…') -ne $null) "$((ById $win 'SpecialInfo').Current.Name)"
    Page $win 'Lighting'; Tab $win 'Battery lights'
    Check 'indicator test button' (($win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like 'Find the indicator*' }) -ne $null) (ById $win 'IndicatorLedsNow').Current.Name
    $p.Refresh(); Check 'app still running' (-not $p.HasExited) ''
}
catch { "ERROR: $($_.Exception.Message)  (line $($_.InvocationInfo.ScriptLineNumber))" }
finally {
    Get-Process ClaymoreIIControl -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500
    Remove-Item "$data\Apps.ini" -ErrorAction SilentlyContinue
    Copy-Item $backup $ini -Force; (Get-Item $ini).LastWriteTime = Get-Date; Remove-Item $backup -ErrorAction SilentlyContinue
    Remove-Item $slots -Recurse -Force -ErrorAction SilentlyContinue    # no profiles before the test: the app recreates them from the restored settings
    if (Test-Path $slotsBak) { Move-Item $slotsBak $slots; Get-ChildItem $slots | % { try { $_.LastWriteTime = Get-Date } catch { } } }
    if (Test-Path $looksBak) { Remove-Item $looks -Recurse -Force -ErrorAction SilentlyContinue; Move-Item $looksBak $looks; Get-ChildItem $looks | % { try { $_.LastWriteTime = Get-Date } catch { } } }
    Start-Process $exe -ArgumentList '--tray' -WorkingDirectory (Split-Path $exe)
    'settings restored, app back in the tray'
}


