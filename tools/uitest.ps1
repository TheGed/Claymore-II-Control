<#
  UI smoke test of the INSTALLED Claymore II Control app through Windows UI Automation (no mouse or keyboard input,
  works with the window in the background or the PC locked). Opens every page, picks the new effects, sets a fixed
  key colour from the macro editor, saves and removes an app rule. Restores ClaymoreIIBridge.ini and puts the app back
  in the tray at the end.
      powershell -ExecutionPolicy Bypass -File tools/uitest.ps1
  v1.9.5: by default the app opens off-screen, without a taskbar button and without taking the front, so you can keep
  using the PC (a drop-down list may flash at the screen edge for a moment). -Visible shows the window as before.
#>
param([switch]$Visible)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$AE = [System.Windows.Automation.AutomationElement]
$data = "$env:LOCALAPPDATA\ClaymoreIIControl"; $ini = "$data\ClaymoreIIBridge.ini"
$backup = "$ini.selftest-backup"; Copy-Item $ini $backup -Force
$slots = "$data\Slots"; $slotsBak = "$data\Slots.uitest-backup"
if (Test-Path $slots) { Remove-Item $slotsBak -Recurse -Force -ErrorAction SilentlyContinue; Copy-Item $slots $slotsBak -Recurse }
$looks = "$data\Profiles"; $looksBak = "$data\Profiles.uitest-backup"     # v1.6 looks (all lighting)
if (Test-Path $looks) { Remove-Item $looksBak -Recurse -Force -ErrorAction SilentlyContinue; Copy-Item $looks $looksBak -Recurse }
# v1.9: the new checks touch these too (app rules, Home layout, stored keyboard profiles, groups); put back at the end
$keep = @(@('Apps.ini', 'app.json', 'Onboard.ini', 'Groups.ini') | ForEach-Object { $f = "$data\$_"; if (Test-Path $f) { Copy-Item $f "$f.uitest-backup" -Force; $f } })
function Ask($msg) {
    $u = New-Object System.Net.Sockets.UdpClient(0); $u.Client.ReceiveTimeout = 1500
    $ep = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, 5570)
    $b = [Text.Encoding]::ASCII.GetBytes((Get-Content "$data\control.key" -Raw).Trim() + " " + $msg); [void]$u.Send($b, $b.Length, $ep)
    $r = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
    try { [Text.Encoding]::ASCII.GetString($u.Receive([ref]$r)) } catch { 'no reply' } finally { $u.Close() }
}
# the profile being edited = the keyboard's active profile (lighting settings live in Slots\<n>.ini since v1.4)
function SlotText() { $n = ([regex]'profile=(\d+)').Match((Ask 'STATUS')).Groups[1].Value; if (-not $n -or $n -eq '-1' -or $n -eq '0') { $n = 1 }; Get-Content "$slots\$n.ini" -Raw }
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
    if (-not $it) {
        # v1.9.5: a long list off the screen only makes the rows it shows; ask the list for the row and let it make it
        try {
            $ic = Pat $combo ([System.Windows.Automation.ItemContainerPattern]::Pattern)
            $it = $ic.FindItemByProperty($null, $AE::NameProperty, $text)
            if ($it) { try { (Pat $it ([System.Windows.Automation.VirtualizedItemPattern]::Pattern)).Realize() } catch { } }
        } catch { }
    }
    if (-not $it) { throw "item '$text' not found in $($combo.Current.AutomationId)" }
    (Pat $it ([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select()
    (Pat $combo ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Collapse(); Start-Sleep -Milliseconds 300
}
function Click($el) { (Pat $el ([System.Windows.Automation.InvokePattern]::Pattern)).Invoke(); Start-Sleep -Milliseconds 400 }
# v1.9.5: opens a ⋯ button's menu and picks an item (the menu is its own popup window under the desktop)
function MenuPick($win, $btnId, $item) {
    Click (ById $win $btnId); Start-Sleep -Milliseconds 300
    $m = $AE::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $item)),
        (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::MenuItem)))))
    if (-not $m) { throw "menu item '$item' not found" }
    Click $m
}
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
$p = if ($Visible) { Start-Process $exe -PassThru } else { Start-Process $exe -ArgumentList '--offscreen' -PassThru }
try {
    $win = $null
    foreach ($n in 1..40) {
        Start-Sleep -Milliseconds 500; $p.Refresh()
        if ($p.HasExited) { throw 'the app exited at start' }
        # v1.9.5: found through UI Automation by process (an off-screen window without a taskbar button has no MainWindowHandle)
        $win = $null
        foreach ($w in $AE::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $p.Id)))) { if (ById $w 'Nav') { $win = $w; break } }
        if ($win) { break }
    }
    Check 'app window opens' ($null -ne $win) "title=$($win.Current.Name)"

    foreach ($pg in 'Home', 'Profiles', 'Lighting', 'Macros & wheel', 'Apps', 'Device', 'Settings') { Page $win $pg; $p.Refresh(); if ($p.HasExited) { throw "crashed on page $pg" } }
    Page $win 'Profiles'; Click (ByName $win 'Edit onboard profiles'); Click (ByName $win 'Close the editor')
    Page $win 'Lighting'; foreach ($t in 'Presets', 'Keys & groups', 'Battery lights') { Tab $win $t }
    Page $win 'Macros & wheel'; foreach ($t in 'Keys', 'Wheel') { Tab $win $t }
    Page $win 'Device'; foreach ($t in 'Overview', 'Battery', 'Layout & checks') { Tab $win $t }
    Page $win 'Settings'; foreach ($t in 'Appearance', 'General') { Tab $win $t }
    $p.Refresh()
    Check 'all 7 pages + tabs open' (-not $p.HasExited -and (ById $win 'OnbInfo') -eq $null) ''
    Page $win 'Home'
    Check 'home: keyboard profiles card' ((ById $win 'OnbInfo') -ne $null -and (ById $win 'CtlAppHome') -ne $null) "$((ById $win 'OnbInfo').Current.Name)"

    # Lighting > Looks: new effects are listed and selectable
    Page $win 'Lighting'; Tab $win 'Presets'
    Check 'preview on the Lighting tab' ((ByName $win 'Esc') -ne $null) ''      # panels aren't in the UIA tree: look for a key label
    (Pat (ById $win 'SrcEffect') ([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select(); Start-Sleep -Milliseconds 300
    foreach ($fx in 'Fire', 'Aurora', 'Typing heatmap', 'Gradient (still)') { SelectItem (ById $win 'EffectBox') $fx }
    Start-Sleep -Milliseconds 800
    Check 'effect saved in the active look' ((LookText) -match '(?m)^name = gradient') (ById $win 'Color1Label').Current.Name
    Check 'looks on Lighting' ((ById $win 'LookBox') -ne $null -and (ById $win 'LocksOnBox') -ne $null) ''
    # v1.9.5 (user): Static is only a source; Reverse shows only for effects with a direction; every slider explains itself
    $sel = [System.Windows.Automation.SelectionItemPattern]::Pattern
    $combo = ById $win 'EffectBox'; (Pat $combo ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Expand(); Start-Sleep -Milliseconds 300
    $noStatic = -not (ByName $combo 'Static'); $hasEq = [bool](ByName $combo 'Music: equalizer bars')
    (Pat $combo ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Collapse(); Start-Sleep -Milliseconds 200
    Check 'effect list: no Static, music effects' ($noStatic -and $hasEq) "noStatic=$noStatic eq=$hasEq"
    SelectItem $combo 'Aurora'; Start-Sleep -Milliseconds 300; $revAurora = (ById $win 'EffReverse') -ne $null
    SelectItem $combo 'Music: equalizer bars'; Start-Sleep -Milliseconds 300; $revEq = (ById $win 'EffReverse') -ne $null
    $hint = (ById $win 'SpeedHint').Current.Name
    Check 'reverse only where it works' (-not $revAurora -and $revEq -and $hint -like '*bars fall*') "aurora=$revAurora eq=$revEq speed='$hint'"
    SelectItem $combo 'Gradient (still)'; Start-Sleep -Milliseconds 800
    # ripple settings fold away while ripples are off (restored afterwards)
    $ripWas = @('RipAuto', 'RipColor', 'RipOff') | Where-Object { (Pat (ById $win $_) $sel).Current.IsSelected } | Select-Object -First 1
    (Pat (ById $win 'RipOff') $sel).Select(); Start-Sleep -Milliseconds 300; $hidden = (ById $win 'RipSpeed') -eq $null
    (Pat (ById $win 'RipAuto') $sel).Select(); Start-Sleep -Milliseconds 300; $shown = (ById $win 'RipSpeed') -ne $null
    if ($ripWas) { (Pat (ById $win $ripWas) $sel).Select(); Start-Sleep -Milliseconds 300 }
    Check 'ripple settings fold when off' ($hidden -and $shown) "hiddenWhenOff=$hidden shownWhenOn=$shown"
    Page $win 'Profiles'
    $pb = ById $win 'ProfileBox'; (Pat $pb ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Expand(); Start-Sleep -Milliseconds 300
    $items = $pb.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
    (Pat $pb ([System.Windows.Automation.ExpandCollapsePattern]::Pattern)).Collapse()
    Check 'six profiles' ($items.Count -eq 6) "profiles=$($items.Count)"
    Check 'profile picks its look' ((ById $win 'ProfileLookBox') -ne $null) ''

    # Keys > Wheel: next-mode key can move to another key (saved in the profile)
    Page $win 'Macros & wheel'; Tab $win 'Wheel'
    Check 'map pinned on Macros & wheel' ((ByName $win 'Esc') -ne $null) ''
    SelectItem (ById $win 'WheelCycleKeyBox') 'M2 (numpad)'; Start-Sleep -Milliseconds 800
    Check 'wheel: next-mode key moves to M2' ((SlotText) -match '(?m)^cycle_key = M2') "$((ById $win 'WheelHint').Current.Name)"
    SelectItem (ById $win 'WheelCycleKeyBox') 'M3 (numpad)'; Start-Sleep -Milliseconds 500

    # Lighting > Fixed keys (paint) and Keys > Keys (macro editor): fixed colour for a key
    Page $win 'Lighting'; Tab $win 'Keys & groups'
    Check 'paint controls on Lighting' ((ById $win 'PaintToggle') -ne $null -and (ById $win 'EraseToggle') -ne $null) "info=$((ById $win 'PaintInfo').Current.Name)"
    Check 'groups + coloured list on Lighting' ((ByName $win '+ New group') -ne $null -and (ByName $win 'Coloured now') -ne $null) 'v1.9.5: Groups moved from Keys'
    # paint / eraser switch off when leaving the Fixed keys tab (user, 2026-11-13); nothing is painted here
    $tg = [System.Windows.Automation.TogglePattern]::Pattern
    (Pat (ById $win 'EraseToggle') $tg).Toggle(); Start-Sleep -Milliseconds 300
    $on = (Pat (ById $win 'EraseToggle') $tg).Current.ToggleState -eq 'On'
    Tab $win 'Presets'; Tab $win 'Keys & groups'
    Check 'eraser off after a tab switch' ($on -and (Pat (ById $win 'EraseToggle') $tg).Current.ToggleState -eq 'Off') "was on=$on"
    Page $win 'Macros & wheel'; Tab $win 'Keys'
    SelectItem (ById $win 'MacroKey') 'F9'
    $cb = ById $win 'MacroFixed'
    # the user's own look may already give F9 a fixed colour (e.g. an F-keys group): start from "off" (restored at the end)
    if ((Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Current.ToggleState -eq 'On') { (Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 800 }
    (Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 1800
    $u = New-Object System.Net.Sockets.UdpClient(0); $u.Client.ReceiveTimeout = 1500
    $ep = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, 5570); $b = [Text.Encoding]::ASCII.GetBytes((Get-Content "$data\control.key" -Raw).Trim() + " FRAME"); [void]$u.Send($b, $b.Length, $ep)
    $r = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0); $f = ([Text.Encoding]::ASCII.GetString($u.Receive([ref]$r)) -split ' ')[2]; $u.Close()
    $m = [regex]::Match((LookText), '(?m)^F9 = ([0-9A-F]{6})')
    Check 'macro editor: fixed colour on' ($m.Success -and $f.Substring(11 * 6, 6) -eq $m.Groups[1].Value) "ini F9=$($m.Groups[1].Value) keyboard F9=$($f.Substring(66, 6))"
    (Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 800
    Check 'macro editor: fixed colour off' (-not ((LookText) -match '(?m)^F9 = [0-9A-F]{6}')) ''
    SelectItem (ById $win 'MacroKey') 'F8'
    $mt = ById $win 'MacroTypeChips'; $sel = (Pat $mt ([System.Windows.Automation.SelectionPattern]::Pattern)).Current.GetSelection()
    Check 'unset key shows Default action' ($sel.Count -eq 1 -and $sel[0].Current.Name -like 'Default*') "shown=$($sel[0].Current.Name)"
    SelectItem (ById $win 'MacroKey') 'Wheel'
    Check 'wheel: direction row + link to its settings' ((ById $win 'WheelEditNote') -ne $null -and (ByName $win 'Wheel settings…') -ne $null) "$((ById $win 'WheelEditNote').Current.Name)"
    $sets = ById $win 'MacroSetBox'
    Check 'macro set selector on the Keys tab (v1.9.5)' ($sets -ne $null -and (ById $win 'MacroSetMore') -ne $null) "for=$((ById $win 'MacroSetFor').Current.Name)"
    SelectItem (ById $win 'MacroKey') 'Bar1'
    $note = ById $win 'MacroLightNote'; $type = ById $win 'MacroTypeChips'
    Check 'light-only editor (Bar1)' ($note -and -not $note.Current.IsOffscreen -and (-not $type -or $type.Current.IsOffscreen) -and (ById $win 'MacroFixed').Current.IsEnabled) ''
    SelectItem (ById $win 'MacroKey') 'M1'
    $t = ById $win 'MacroTypeChips'; $rec = $t -and -not $t.Current.IsOffscreen; $pick = ById $win 'MacroValue'; $fx = (ById $win 'MacroFixed').Current.IsEnabled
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

    # ---- v1.9 Home cards (user picked 2A): edit mode, move a card, reset
    Page $win 'Home'
    Click (ByName $win 'Edit Home')
    $tools = @($win.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, '↓')),
        (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button))))))
    Check 'home: edit tools on the cards' ($tools.Count -ge 3 -and (ByName $win 'Done') -ne $null -and (ByName $win '+ Add card') -ne $null) "down arrows=$($tools.Count)"
    # v1.9.3: works with any saved layout: the second card moves one place down
    $before = [regex]::Match((Get-Content "$data\app.json" -Raw), '"HomeCards":"([^"]*)"').Groups[1].Value
    if (-not $before) { $before = 'map:L,status:L,battery:S,look:S,quick:S,control:M,profiles:S' }
    $c = $before -split ','; $c[0], $c[1] = $c[1], $c[0]
    Click $tools[0]
    $aj = Get-Content "$data\app.json" -Raw
    Check 'home: card order saved' ($aj -match [regex]::Escape('"HomeCards":"' + ($c -join ','))) ([regex]'"HomeCards":"[^"]*"').Match($aj).Value
    Click (ByName $win 'Reset'); Click (ByName $win 'Done')
    $aj = Get-Content "$data\app.json" -Raw
    Check 'home: reset + done' ($aj -match '"HomeCards":null' -and (ByName $win 'Edit Home') -ne $null -and (ByName $win 'Quick switches') -ne $null) ''

    # ---- v1.9 game profile (user picked 1A): own profile for a rule, edited in the rule
    Page $win 'Apps'
    $box = ById $win 'AppExe'
    (Pat $box ([System.Windows.Automation.ValuePattern]::Pattern)).SetValue('SelfTest Game'); Start-Sleep -Milliseconds 300
    SelectItem (ById $win 'AppProfile') 'Own profile for this program'
    Click (ByName $win 'Save rule')
    $apps = if (Test-Path "$data\Apps.ini") { Get-Content "$data\Apps.ini" -Raw } else { '' }
    $gf = "$data\Games\selftest game.exe.ini"
    $g = if (Test-Path $gf) { Get-Content $gf -Raw } else { '' }
    $gl = ([regex]'(?m)^look = (.+)$').Match($g).Groups[1].Value.Trim()
    Check 'game profile made' ($apps -match 'own = true' -and $gl -and (Test-Path "$looks\$gl.ini")) "look=$gl msg=$((ById $win 'AppMsg').Current.Name)"
    SelectItem (ById $win 'AppOwnWheel') 'Scroll'
    $g = Get-Content $gf -Raw
    Check 'game profile edited in the rule' ($g -match '(?m)^mode = scroll') ''
    Click (ByName $win 'Remove')
    Check 'game profile removed with its rule' (-not (Test-Path $gf)) ''

    # ---- v1.9.3 macro sets: Duplicate and Rename (user), through the real name dialog
    function NameDialog($title, $value) {
        $d = $null
        foreach ($i in 1..20) {
            Start-Sleep -Milliseconds 300
            $d = $AE::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.AndCondition(
                (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $title)),
                (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $p.Id)))))
            if (-not $d) { $d = ByName $win $title }
            if ($d) { break }
        }
        if (-not $d) { throw "dialog '$title' did not open" }
        $tb = $d.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
        (Pat $tb ([System.Windows.Automation.ValuePattern]::Pattern)).SetValue($value); Start-Sleep -Milliseconds 300
        Click ($d.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, 'OK'))))
        Start-Sleep -Milliseconds 600
    }
    $msets = "$data\Macros"
    Page $win 'Macros & wheel'; Tab $win 'Keys'
    MenuPick $win 'MacroSetMore' 'Duplicate…'; NameDialog 'Duplicate macro set' 'UiTest set'
    $dupOk = (Test-Path "$msets\UiTest set.ini") -and ((SlotText) -match '(?m)^set = UiTest set\s*$')
    MenuPick $win 'MacroSetMore' 'Rename…'; NameDialog 'Rename macro set' 'UiTest renamed'
    $renOk = (Test-Path "$msets\UiTest renamed.ini") -and -not (Test-Path "$msets\UiTest set.ini") -and ((SlotText) -match '(?m)^set = UiTest renamed\s*$')
    Check 'macro set duplicated + renamed' ($dupOk -and $renOk) "dup=$dupOk rename=$renOk files=$((Get-ChildItem $msets -Name) -join ',') set=$(([regex]'(?m)^set = (.*)$').Match((SlotText)).Groups[1].Value)"
    # v1.9.5: ⋯ › Reset all keys… asks first, then empties the set's [keys]
    Add-Content "$msets\UiTest renamed.ini" "`r`n[keys]`r`nF13 = text:uitest`r`n"
    MenuPick $win 'MacroSetMore' 'Reset all keys…'; Start-Sleep -Milliseconds 500
    $btn = $AE::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, 'Reset all keys')),
        (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)))))
    $asked = $btn -ne $null; if ($btn) { Click $btn; Start-Sleep -Milliseconds 400 }
    Check 'macro set: reset all keys asks, then clears' ($asked -and -not ((Get-Content "$msets\UiTest renamed.ini" -Raw) -match 'F13')) "asked=$asked"
    Remove-Item "$msets\UiTest set.ini", "$msets\UiTest renamed.ini" -ErrorAction SilentlyContinue
    if (-not (Get-ChildItem $msets -ErrorAction SilentlyContinue)) { Remove-Item $msets -ErrorAction SilentlyContinue }

    # ---- v1.9 sync note (user picked 4A): closest effect + note on the stored profile
    Page $win 'Profiles'; Click (ByName $win 'Edit onboard profiles')
    Click (ByName $win 'Match preset')
    $n = ([regex]'profile=(\d+)').Match((Ask 'STATUS')).Groups[1].Value; if (-not $n -or $n -eq '-1' -or $n -eq '0') { $n = 1 }
    $onb = Get-Content "$data\Onboard.ini" -Raw
    $sec = ([regex]"(?s)\[slot$n\](.*?)(\r?\n\[|$)").Match($onb).Groups[1].Value
    $fx = ([regex]'(?m)^effect = (.*)$').Match($sec).Groups[1].Value.Trim(); $note = ([regex]'(?m)^note = (.*)$').Match($sec).Groups[1].Value.Trim()
    $shown = ById $win 'OnbNote'
    $noteOnScreen = $shown -and -not $shown.Current.IsOffscreen -and $shown.Current.Name -ne ''
    Check 'closest effect + note' ($fx -and (($note -ne '') -eq $noteOnScreen)) "effect=$fx note=$note"

    # ---- v1.9 restore with parts (user picked 3B): back up, then restore only the main settings
    Page $win 'Settings'
    $zip = "$env:TEMP\claymore-uitest-backup.zip"; Remove-Item $zip -ErrorAction SilentlyContinue
    function FileDialog() {
        foreach ($i in 1..20) {
            Start-Sleep -Milliseconds 300
            $d = $AE::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.AndCondition(
                (New-Object System.Windows.Automation.PropertyCondition($AE::ClassNameProperty, '#32770')),
                (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $p.Id)))))
            if (-not $d) { $d = $win.FindFirst([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ClassNameProperty, '#32770'))) }   # owned: under the app window
            if ($d) { return $d }
        }
        throw 'file dialog did not open'
    }
    # the file name box of the Windows file dialog is a native control: fill it and press Save / Open with window
    # messages (no real keyboard or mouse input)
    Add-Type -Namespace W -Name Dlg -MemberDefinition @'
[DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, EnumProc f, IntPtr l);
delegate bool EnumProc(IntPtr h, IntPtr l);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
[DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
[DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
[DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
static string Cls(IntPtr h) { var sb = new System.Text.StringBuilder(64); GetClassName(h, sb, 64); return sb.ToString(); }
public static bool Fill(IntPtr dlg, string path)
{
    IntPtr edit = IntPtr.Zero, ok = IntPtr.Zero;
    EnumChildWindows(dlg, (h, l) =>
    {
        string c = Cls(h);
        if (c == "Edit" && edit == IntPtr.Zero)
            for (IntPtr a = h; a != IntPtr.Zero && a != dlg; a = GetParent(a)) { int id = GetDlgCtrlID(a); if (id == 1001 || id == 1148) { edit = h; break; } }
        if (c == "Button" && GetDlgCtrlID(h) == 1) ok = h;
        return true;
    }, IntPtr.Zero);
    if (edit == IntPtr.Zero || ok == IntPtr.Zero) return false;
    SendMessage(edit, 0x000C, IntPtr.Zero, path);          // WM_SETTEXT
    PostMessage(ok, 0x00F5, IntPtr.Zero, IntPtr.Zero);     // BM_CLICK
    return true;
}
'@
    function FillDialog($d, $path) {
        if (-not [W.Dlg]::Fill([IntPtr]$d.Current.NativeWindowHandle, $path)) { throw 'file name box not found' }
        Start-Sleep -Milliseconds 1200
    }
    Click (ByName $win 'Back up settings…'); FillDialog (FileDialog) $zip
    Check 'backup written' (Test-Path $zip) "info=$((ById $win 'BackupInfo').Current.Name)"
    $before = @(Get-ChildItem "$data\Backups\auto-*.zip" -ErrorAction SilentlyContinue | ForEach-Object Name)
    Click (ByName $win 'Restore…'); FillDialog (FileDialog) $zip
    $pick = $null
    foreach ($i in 1..20) {
        Start-Sleep -Milliseconds 300
        $pick = $AE::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.AndCondition(
            (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, 'Restore settings')),
            (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $p.Id)))))
        if (-not $pick) { $pick = ByName $win 'Restore settings' }
        if ($pick) { break }
    }
    $boxes = @($pick.FindAll([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::CheckBox))))
    foreach ($b in $boxes) { if ($b.Current.Name -notlike 'Main settings*') { (Pat $b ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle() } }
    Click ($pick.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, 'Restore'))))
    Start-Sleep -Milliseconds 800
    $info = (ById $win 'BackupInfo').Current.Name
    Check 'restore asks for parts, takes only those' ($boxes.Count -ge 4 -and $info -eq 'Restored: main settings.') "parts=$($boxes.Count) info=$info"
    Remove-Item $zip -ErrorAction SilentlyContinue
    Get-ChildItem "$data\Backups\auto-*.zip" -ErrorAction SilentlyContinue | Where-Object { $before -notcontains $_.Name } | Remove-Item

    # ---- v1.9.1 "Save logs for a bug report": zip written, no key data, no program names, no user folder
    $appLog = "$data\ClaymoreIIControl.log"; $probe = 'uitest-probe: LEARN pressed A'
    Add-Content $appLog "2000-01-01 00:00:00 $probe"
    $lz = "$env:TEMP\claymore-uitest-logs.zip"; Remove-Item $lz -ErrorAction SilentlyContinue
    Click (ByName $win 'Save logs for a bug report…'); FillDialog (FileDialog) $lz
    foreach ($i in 1..10) { if (Test-Path $lz) { break }; Start-Sleep -Milliseconds 300 }
    $bad = @(); $names = @()
    if (Test-Path $lz) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $za = [System.IO.Compression.ZipFile]::OpenRead($lz)
        try {
            $names = @($za.Entries | ForEach-Object FullName)
            $exes = @(if (Test-Path "$data\Apps.ini") { Select-String -Path "$data\Apps.ini" -Pattern '^\s*\[(.+?)\]' | ForEach-Object { $_.Matches[0].Groups[1].Value } })
            foreach ($en in $za.Entries) {
                if ($en.FullName -match 'keyboard-check|ClaymoreKeys|^Macros/') { $bad += "file:$($en.FullName)" }
                $r = New-Object System.IO.StreamReader($en.Open()); $t = $r.ReadToEnd(); $r.Dispose()
                if ($t -match 'Fn \+ \d+:') { $bad += "fn:$($en.FullName)" }
                if ($t.Contains($probe)) { $bad += "probe:$($en.FullName)" }
                if ($t -match '(?m)^\[(keys|special|macros)\]\r?\n(?!; \(left out)') { $bad += "keys:$($en.FullName)" }
                if ($t.IndexOf($env:USERPROFILE, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $bad += "home:$($en.FullName)" }
                foreach ($m in [regex]::Matches($t, '[A-Za-z0-9_.\-]+\.exe\b')) { if ($m.Value -notmatch '^(Claymore|OpenRGB|app\d+\.exe$)') { $bad += "exe:$($m.Value)" } }
                foreach ($x in $exes) { if ($x -and $t.IndexOf($x, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $bad += "exe:$($en.FullName)" } }
            }
        } finally { $za.Dispose() }
    }
    Check 'log export: zip with summary + logs, no keys / names / user folder' ((Test-Path $lz) -and ($names -contains 'README.txt') -and ($names -contains 'logs/ClaymoreIIBridge.log') -and $bad.Count -eq 0) "files=$($names -join ',') bad=$($bad -join ',')"
    $appNames = @(if (Test-Path $lz) { $za = [System.IO.Compression.ZipFile]::OpenRead($lz); try { foreach ($en in $za.Entries | Where-Object FullName -ne 'README.txt') { $r = New-Object System.IO.StreamReader($en.Open()); [regex]::Matches($r.ReadToEnd(), 'app\d+\.exe') | ForEach-Object Value; $r.Dispose() } } finally { $za.Dispose() } }) | Sort-Object -Unique
    $bridgeExes = @([regex]::Matches((Get-Content "$data\ClaymoreIIBridge.log" -Raw), '(?<=App rule -> )[^\s(]+\.exe') | ForEach-Object Value | Sort-Object -Unique)
    Check 'log export: one hidden name per program' ($appNames.Count -eq $bridgeExes.Count) "programs=$($bridgeExes.Count) hidden=$($appNames -join ',')"
    if ($env:CLAYMORE_KEEP_LOGZIP) { Copy-Item $lz $env:CLAYMORE_KEEP_LOGZIP -Force }
    Remove-Item $lz -ErrorAction SilentlyContinue
    try { $kept = @(Get-Content $appLog | Where-Object { $_ -notlike "*$probe*" }); Set-Content $appLog $kept } catch { }

    # v1.9: the light finder and the key learner are no longer in the app; the keyboard check stays
    Page $win 'Device'; Tab $win 'Layout & checks'
    Check 'learn button gone' ((ByName $win 'Learn the numpad keys (M1–M4, wheel)…') -eq $null) ''
    Tab $win 'Overview'   # v1.9.4: the keyboard check sits under Battery on Overview
    Check 'keyboard check button' ((ByName $win 'Keyboard check…') -ne $null) ''
    # v1.9.4 Google Drive backup: without a Google client in this build it says so and Connect stays off (nothing goes online)
    Page $win 'Settings'; Tab $win 'General'
    $dc = ByName $win 'Connect Google Drive…'; $ds = ById $win 'DriveStatus'
    Check 'drive: not set up, connect off' ($dc -ne $null -and -not $dc.Current.IsEnabled -and $ds.Current.Name -like 'Not available*') "status=$($ds.Current.Name)"
    # v1.9.4 app tour: Settings › More opens it, Next walks the pages, Close ends it
    Page $win 'Settings'; Tab $win 'General'
    Click (ByName $win 'Show the app tour'); Start-Sleep -Milliseconds 1500
    $tw = [System.Windows.Automation.AutomationElement]::RootElement.FindFirst([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'App tour')))
    if (-not $tw) { $tw = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, 'App tour'))) }   # an owned window may sit under the main window
    if ($tw) { Click (ByName $tw 'Next'); Click (ByName $tw 'Next'); Start-Sleep -Milliseconds 500 }
    $title = (ById $win 'PageTitle').Current.Name
    if ($tw) { Click (ByName $tw 'Close') }
    Check 'app tour walks the pages' ($tw -ne $null -and $title -eq 'Lighting') "tour=$([bool]$tw) page=$title"
    # v1.9.4 focus mode: the switch turns it on (ready = all F keys faint), Start runs it (F1 red), the switch off clears it
    Page $win 'Focus'
    $sw = ById $win 'FocusModeSwitch'
    (Pat $sw ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 1800
    $fr0 = ((Ask 'FRAME') -split ' ')[2]; $f12r = $fr0.Substring(14 * 6, 6)
    Check 'focus mode on = ready look' ($f12r -ne '000000' -and $f12r -ne 'FF1818' -and $f12r -ne '006FFF') "f12 ready=$f12r"
    Click (ById $win 'FocusStartBtn'); Start-Sleep -Milliseconds 1800
    $fr = ((Ask 'FRAME') -split ' ')[2]; $f1 = $fr.Substring(3 * 6, 6)
    (Pat $sw ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 1800
    $fr2 = ((Ask 'FRAME') -split ' ')[2]
    Check 'focus timer start / mode off' ($f1 -eq 'FF1818' -and $fr2.Substring(3 * 6, 6) -ne 'FF1818') "f1 while running=$f1 after=$($fr2.Substring(18, 6))"
    $kg = ByName $win 'Key for Start / pause'
    Check 'focus: timer keys listed' ($kg -ne $null) ''
    Page $win 'Lighting'; Tab $win 'Battery lights'
    Check 'indicator finder gone' ((($win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like 'Find the indicator*' }) -eq $null)) ''
    $p.Refresh(); Check 'app still running' (-not $p.HasExited) ''
}
catch { "ERROR: $($_.Exception.Message)  (line $($_.InvocationInfo.ScriptLineNumber))" }
finally {
    Get-Process ClaymoreIIControl -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500
    Remove-Item "$data\Apps.ini" -ErrorAction SilentlyContinue
    # v1.9: the bridge may be reading a file for a moment: retry the time stamp, never stop the clean-up over it
    function Touch($f) { for ($i = 0; $i -lt 20; $i++) { try { (Get-Item $f).LastWriteTime = Get-Date; return } catch { Start-Sleep -Milliseconds 150 } } }
    foreach ($f in $keep) { if (Test-Path "$f.uitest-backup") { Move-Item "$f.uitest-backup" $f -Force; Touch $f } }
    Remove-Item "$data\Games\selftest game.exe.ini" -ErrorAction SilentlyContinue
    if (-not (Get-ChildItem "$data\Games" -ErrorAction SilentlyContinue)) { Remove-Item "$data\Games" -ErrorAction SilentlyContinue }
    Copy-Item $backup $ini -Force; Touch $ini; Remove-Item $backup -ErrorAction SilentlyContinue
    # no profiles before the test: the app recreates them from the restored settings. v1.9: retry while the bridge holds a
    # file, and never move a backup INTO a left-over folder
    function PutBack($dir, $bak) {
        for ($i = 0; $i -lt 20 -and (Test-Path $dir); $i++) { Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue; if (Test-Path $dir) { Start-Sleep -Milliseconds 150 } }
        if (Test-Path $bak) {
            if (Test-Path $dir) { Get-ChildItem $bak | Move-Item -Destination $dir -Force; Remove-Item $bak -Recurse -Force } else { Move-Item $bak $dir }
            Get-ChildItem $dir | % { try { $_.LastWriteTime = Get-Date } catch { } }
        }
    }
    PutBack $slots $slotsBak
    if (Test-Path $looksBak) { PutBack $looks $looksBak }
    Start-Process $exe -ArgumentList '--tray' -WorkingDirectory (Split-Path $exe)
    'settings restored, app back in the tray'
}


