<#
  UI test of the INSTALLED Claymore II Control app through Windows UI Automation (no mouse or keyboard input).
      powershell -ExecutionPolicy Bypass -File tools/uitest.ps1
      -Only ids     run only these checks (ids or wildcards, e.g. -Only colours,macro-*); the summary prints the line
      -From id      start at this check and run the rest
      -List         list the check ids and exit
      -Dir folder   test another copy (default: the installed one, %LOCALAPPDATA%\Programs\ClaymoreIIControl)
      -Keep         keep the test's data folder afterwards (it is always kept when a check failed)
      -Here         run on your own desktop (to watch a check); without it the test runs on a desktop of its own
  v1.9.10 (user 2026-11-25: "it must not affect my use of the PC or the keyboard, and must go on when a check fails"):
  - Your keyboard, your settings and your running app are never touched. The test starts its own bridge in the
    sandbox (--sandbox: a simulated keyboard, no HID writes, no key hook, own pipe: sandbox id 5580) and its own copy of the app
    (--uitest) on a fresh data folder in %TEMP%. Your bridge and your app keep running as they are.
  - Nothing shows on the screen or takes the front (v2.0.0): the whole run happens on a second Windows desktop that
    nobody looks at, so its windows, drop-down lists, menus and dialogs can't take your mouse or keyboard; the test
    app is also never activated, file dialogs are answered through uitest-file.txt, no sound, no notification.
  - Every check runs on its own: a failure or an error is recorded and the test goes on with the next check.
#>
param([string[]]$Only, [string]$From, [switch]$List, [string]$Dir = "$env:LOCALAPPDATA\Programs\ClaymoreIIControl", [switch]$Keep, [switch]$Here)
$ErrorActionPreference = 'Stop'
$clock = [Diagnostics.Stopwatch]::StartNew()
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$AE = [System.Windows.Automation.AutomationElement]
$TS = [System.Windows.Automation.TreeScope]
# v1.10: sandbox id + data folder per checkout (from its path), so sessions in other worktrees can run a uitest at once
$port = 5600 + (($PSScriptRoot.ToLowerInvariant().ToCharArray() | ForEach-Object { [int]$_ } | Measure-Object -Sum).Sum % 300)
$data = "$env:TEMP\ClaymoreUiTest-$port"
$exe = "$Dir\ClaymoreIIControl.exe"; $bridgeExe = "$Dir\ClaymoreIIBridge.exe"
$ini = "$data\ClaymoreIIBridge.ini"; $slots = "$data\Slots"; $looks = "$data\Profiles"

# ---- helpers --------------------------------------------------------------------------------------------------------
# v1.10 (D1): over the bridge's named pipe (tools\bridge-pipe.ps1)
. "$PSScriptRoot\bridge-pipe.ps1"
function Ask($msg) { $r = Ask-Bridge $msg -Sandbox $port -TimeoutMs 1500; if ($r) { $r } else { 'no reply' } }
# the profile being edited = the keyboard's active profile (lighting settings live in Slots\<n>.ini since v1.4)
function SlotText() { $n = ([regex]'profile=(\d+)').Match((Ask 'STATUS')).Groups[1].Value; if (-not $n -or $n -eq '-1' -or $n -eq '0') { $n = 1 }; Get-Content "$slots\$n.ini" -Raw }
# v1.10 (D2): presets / macro sets are numbered files, their names in the folder's index.ini
function NamedPath($dir, $name) { $id = $null; if (Test-Path "$dir\index.ini") { foreach ($l in Get-Content "$dir\index.ini") { if ($l -match '^\s*([^=;\[]+?)\s*=\s*(.+?)\s*$' -and $Matches[2] -eq $name) { $id = $Matches[1]; break } } }; if ($id) { "$dir\$id.ini" } else { "$dir\$name.ini" } }
function LookText() { $l = ([regex]'(?m)^look = (.+)$').Match((SlotText)).Groups[1].Value.Trim(); if ($l) { Get-Content (NamedPath $looks $l) -Raw } else { '' } }
function AppJson() { if (Test-Path "$data\app.json") { Get-Content "$data\app.json" -Raw } else { '' } }
$script:results = New-Object System.Collections.Generic.List[object]
$script:current = ''
function Check($name, $ok, $detail) {
    $script:results.Add([pscustomobject]@{ Id = $script:current; Name = $name; Ok = [bool]$ok })
    '{0,-16} {1,-44} {2}  {3}' -f $script:current, $name, $(if ($ok) { 'PASS' } else { 'FAIL' }), $detail
}
function Skip($name, $why) { '{0,-16} {1,-44} SKIP  {2}' -f $script:current, $name, $why }
# polls for a result instead of fixed waits (the app saves 250 ms after a change)
function Until([scriptblock]$cond, $max = 3000) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    do { $r = & $cond; if ($r) { return $r }; Start-Sleep -Milliseconds 100 } while ($sw.ElapsedMilliseconds -lt $max)
    $r
}
function Frame() { ((Ask 'FRAME') -split ' ')[2] }
function Visible($el) { $el -and -not $el.Current.IsOffscreen }
function Cond($prop, $val) { New-Object System.Windows.Automation.PropertyCondition($prop, $val) }
function And($a, $b) { New-Object System.Windows.Automation.AndCondition($a, $b) }
function ById($root, $id) { $root.FindFirst($TS::Descendants, (Cond $AE::AutomationIdProperty $id)) }
function ByName($root, $name) { $root.FindFirst($TS::Descendants, (Cond $AE::NameProperty $name)) }
function Must($el, $what) { if (-not $el) { throw "$what not found" }; $el }
function Pat($el, $p) { $el.GetCurrentPattern($p) }
$SEL = [System.Windows.Automation.SelectionItemPattern]::Pattern
$EXP = [System.Windows.Automation.ExpandCollapsePattern]::Pattern
$TOG = [System.Windows.Automation.TogglePattern]::Pattern
$VAL = [System.Windows.Automation.ValuePattern]::Pattern
function SelectItem($combo, $text) {
    $combo = Must $combo "list for '$text'"
    (Pat $combo $EXP).Expand(); Start-Sleep -Milliseconds 150
    $it = ByName $combo $text
    if (-not $it) {
        # a long list only makes the rows it shows; ask the list for the row and let it make it
        try {
            $ic = Pat $combo ([System.Windows.Automation.ItemContainerPattern]::Pattern)
            $it = $ic.FindItemByProperty($null, $AE::NameProperty, $text)
            if ($it) { try { (Pat $it ([System.Windows.Automation.VirtualizedItemPattern]::Pattern)).Realize() } catch { } }
        } catch { }
    }
    if (-not $it) { try { (Pat $combo $EXP).Collapse() } catch { }; throw "item '$text' not found in $($combo.Current.AutomationId)" }
    (Pat $it $SEL).Select()
    (Pat $combo $EXP).Collapse(); Start-Sleep -Milliseconds 150
}
function Click($el) { (Pat (Must $el 'button') ([System.Windows.Automation.InvokePattern]::Pattern)).Invoke(); Start-Sleep -Milliseconds 200 }
function Choose($id) { (Pat (Must (ById $win $id) $id) $SEL).Select(); Start-Sleep -Milliseconds 300 }
# opens a ⋯ button's menu and picks an item (the menu is its own (cloaked) popup window)
function MenuPick($btnId, $item) {
    Click $(if ($btnId -is [string]) { ById $win $btnId } else { $btnId }); Start-Sleep -Milliseconds 300
    $m = Until { $AE::RootElement.FindFirst($TS::Descendants, (And (Cond $AE::NameProperty $item) (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::MenuItem)))) } 2000
    if (-not $m) {   # v1.25: a menu clicked right after the page rebuilt may not open - try the button once more
        Click $(if ($btnId -is [string]) { ById $win $btnId } else { $btnId }); Start-Sleep -Milliseconds 500
        $m = Until { $AE::RootElement.FindFirst($TS::Descendants, (And (Cond $AE::NameProperty $item) (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::MenuItem)))) } 2000
    }
    if (-not $m) { $all = @($AE::RootElement.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::MenuItem))) | ForEach-Object { $_.Current.Name }); throw "menu item '$item' not found (menu items now: $($all -join ' | '))" }
    Click $m
}
function Page($contains) {
    $nav = Must (ById $win 'Nav') 'navigation'
    foreach ($i in $nav.FindAll($TS::Children, [System.Windows.Automation.Condition]::TrueCondition)) { if ($i.Current.Name -like "*$contains*") { (Pat $i $SEL).Select(); Start-Sleep -Milliseconds 250; return } }
    throw "page '$contains' not found"
}
function Tab($name) {
    $c = Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::TabItem)
    # a page is built when first shown: look again for up to 3 s
    $t = Until { $win.FindAll($TS::Descendants, $c) | Where-Object { $_.Current.Name -eq $name } | Select-Object -First 1 } 3000
    if (-not $t) { throw "tab '$name' not found" }
    (Pat $t $SEL).Select(); Start-Sleep -Milliseconds 300
}
# a window of the test app other than the main one (dialogs, the colour picker, the tour), found by its name or a button
function AppWindow([scriptblock]$match, $max = 3000) {
    Until {
        $wt = Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::Window)
        $c = @($AE::RootElement.FindAll($TS::Children, (Cond $AE::ProcessIdProperty $script:app.Id))) + @($win.FindAll($TS::Children, $wt))
        $c | Where-Object { $_ -and -not (ById $_ 'Nav') -and (& $match $_) } | Select-Object -First 1
    } $max
}
function NameDialog($title, $value) {
    $d = AppWindow { param($w) $w.Current.Name -eq $title } 6000
    if (-not $d) { throw "dialog '$title' did not open" }
    $tb = $d.FindFirst($TS::Descendants, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::Edit)))
    (Pat $tb $VAL).SetValue($value); Start-Sleep -Milliseconds 300
    Click (ByName $d 'OK'); Start-Sleep -Milliseconds 600
}
# the answer for the next file dialog (the test app opens none: it reads this file instead)
function FileAnswer($path) { Set-Content "$data\uitest-file.txt" $path }
# after a failed check: close any dialog the check left open, collapse open lists
function Calm() {
    if (-not $win) { return }
    for ($i = 0; $i -lt 3; $i++) {
        $d = AppWindow { param($w) $true } 300
        if (-not $d) { break }
        try { (Pat $d ([System.Windows.Automation.WindowPattern]::Pattern)).Close() } catch { break }
        Start-Sleep -Milliseconds 300
    }
    foreach ($cb in @($win.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::ComboBox))))) {
        try { $e = Pat $cb $EXP; if ($e.Current.ExpandCollapseState -eq 'Expanded') { $e.Collapse() } } catch { }
    }
    Remove-Item "$data\uitest-file.txt" -ErrorAction SilentlyContinue
}

function StartBridge() {
    $script:bridge = Start-Process $bridgeExe -ArgumentList '--sandbox' -PassThru
    $st = Until { $s = Ask 'STATUS'; if ($s -match 'connected=1' -and $s -match ' profile=[1-6]') { $s } } 10000
    if (-not $st) { throw "the sandbox bridge (id $port) didn't answer on its pipe (old bridge without --sandbox?)" }
}
function StartApp() {
    $script:app = Start-Process $exe -ArgumentList '--uitest' -PassThru
    $script:win = $null
    foreach ($n in 1..80) {
        Start-Sleep -Milliseconds 250; $script:app.Refresh()
        if ($script:app.HasExited) { throw "the app exited at start (code $($script:app.ExitCode))" }
        foreach ($w in $AE::RootElement.FindAll($TS::Children, (Cond $AE::ProcessIdProperty $script:app.Id))) { if (ById $w 'Nav') { $script:win = $w; break } }
        if ($script:win) { break }
    }
    if (-not $script:win) { throw 'the app window was not found' }
}

# ---- the checks (each one on its own: it goes to its page itself) -----------------------------------------------------
$tests = [ordered]@{}
$tests['pages'] = {
    foreach ($pg in 'Home', 'Profiles', 'Lighting', 'Macros & Wheel', 'Apps', 'Device', 'Settings', 'Focus') { Page $pg; $app.Refresh(); if ($app.HasExited) { throw "crashed on page $pg" } }
    Page 'Profiles'; Click (ByName $win 'Edit stored lighting…'); Click (ByName $win 'Close the editor')
    Page 'Lighting'; foreach ($t in 'Effects', 'Key Colours', 'Battery') { Tab $t }
    Page 'Macros & Wheel'; foreach ($t in 'Keys', 'Wheel') { Tab $t }
    Page 'Device'; foreach ($t in 'Overview', 'Battery', 'Layout') { Tab $t }
    Page 'Settings'; foreach ($t in 'Appearance', 'Backup', 'General') { Tab $t }
    Page 'Focus'; foreach ($t in 'Settings', 'Timer') { Tab $t }
    $app.Refresh()
    Check 'all pages + tabs open' (-not $app.HasExited -and (ById $win 'OnbInfo') -eq $null) ''
}
$tests['home-cards'] = {
    Page 'Home'
    # v1.14 (D9): the simpler Home = At a Glance (connection, battery, profile) + map; old layouts moved to HomeCardsOld once
    $gl = Until { if ((ById $win 'GlConn') -and (ById $win 'GlBat') -and (ById $win 'GlProfile')) { $true } } 3000
    $aj = AppJson
    Check 'home: at a glance card' ([bool]$gl -and $aj -match '"HomeSimple":true') "glance=$([bool]$gl)"
    $p = (ById $win 'GlProfile').Current.Name
    Check 'home: glance shows the profile' ($p -and $p -ne '—') "profile='$p'"
    # v1.24: the strip and the map are pinned; the board has a fixed height, a card is only added where it fits
    Click (ById $win 'HomeEditBtn'); MenuPick 'HomeAddBtn' 'Profiles on the Keyboard'
    Check 'home: optional card added back' ([bool](Until { (ById $win 'OnbInfo') -and (AppJson) -match '"HomeCards":"quick:S,macros:S,history:S,usage:S,focus:S,look:S,profiles:S"' } 3000)) ([regex]'"HomeCards":"[^"]*"').Match((AppJson)).Value
    Click (ById $win 'HomeResetBtn'); Click (ById $win 'HomeEditBtn')
}
$tests['effects'] = {
    Page 'Lighting'; Tab 'Effects'
    Check 'preview on the Lighting tab' ((ByName $win 'Esc') -ne $null) ''      # panels aren't in the UIA tree: look for a key label
    Choose 'SrcEffect'
    foreach ($fx in 'Fire', 'Aurora', 'Typing heatmap', 'Gradient (still)') { SelectItem (ById $win 'EffectBox') $fx }
    Check 'effect saved in the active look' ([bool](Until { (LookText) -match '(?m)^name = gradient' })) (ById $win 'ColorsLabel').Current.Name
    Check 'looks on Lighting' ((ById $win 'LookBox') -ne $null -and (ById $win 'LocksOnBox') -ne $null) ''
}
$tests['effect-list'] = {
    # v1.9.5 (user): Static is only a source; Reverse shows only for effects with a direction; every slider explains itself
    Page 'Lighting'; Tab 'Effects'; Choose 'SrcEffect'
    $combo = ById $win 'EffectBox'; (Pat $combo $EXP).Expand(); Start-Sleep -Milliseconds 300
    $noStatic = -not (ByName $combo 'Static'); $hasEq = [bool](ByName $combo 'Music: equalizer bars')
    (Pat $combo $EXP).Collapse(); Start-Sleep -Milliseconds 200
    Check 'effect list: no Static, music effects' ($noStatic -and $hasEq) "noStatic=$noStatic eq=$hasEq"
    SelectItem $combo 'Aurora'; Start-Sleep -Milliseconds 300; $revAurora = (ById $win 'EffReverse') -ne $null
    SelectItem $combo 'Music: equalizer bars'; Start-Sleep -Milliseconds 300; $revEq = (ById $win 'EffReverse') -ne $null
    $hint = (ById $win 'SpeedHint').Current.Name
    Check 'reverse only where it works' (-not $revAurora -and $revEq -and $hint -like '*bars fall*') "aurora=$revAurora eq=$revEq speed='$hint'"
    SelectItem $combo 'Gradient (still)'; Start-Sleep -Milliseconds 500
}
$tests['ripple-fold'] = {
    Page 'Lighting'; Tab 'Effects'
    $was = @('RipAuto', 'RipColor', 'RipOff') | Where-Object { (Pat (ById $win $_) $SEL).Current.IsSelected } | Select-Object -First 1
    Choose 'RipOff'; $hidden = (ById $win 'RipSpeed') -eq $null
    Choose 'RipAuto'; $shown = (ById $win 'RipSpeed') -ne $null
    if ($was) { Choose $was }
    Check 'ripple settings fold when off' ($hidden -and $shown) "hiddenWhenOff=$hidden shownWhenOn=$shown"
}
$tests['colours'] = {
    # v1.9.6: any number of colours per effect (+ / −)
    Page 'Lighting'; Tab 'Effects'; Choose 'SrcEffect'
    $chips = { @((ById $win 'ColorChips').FindAll($TS::Children, [System.Windows.Automation.Condition]::TrueCondition)).Count }
    $colsInLook = { $m = [regex]::Match((LookText), '(?m)^colors = (.*)$'); if ($m.Success) { @($m.Groups[1].Value.Trim() -split ',' | Where-Object { $_ }).Count } else { 0 } }
    $n0 = & $chips
    if ($n0 -ge 6) { Click (ById $win 'RemoveColorBtn'); $n0 = & $chips }
    Click (ById $win 'AddColorBtn'); $n1 = Until { $c = & $chips; if ($c -eq $n0 + 1) { $c } } 2500
    $saved = Until { (& $colsInLook) -eq $n0 + 1 } 6000
    Click (ById $win 'RemoveColorBtn'); $n2 = Until { $c = & $chips; if ($c -eq $n0) { $c } } 2500
    Check 'colours: add + remove a colour' ($n1 -eq $n0 + 1 -and $saved -and $n2 -eq $n0) "chips $n0 -> $n1 -> $n2, saved=$([bool]$saved) look='$(([regex]'(?m)^colors = .*$').Match((LookText)).Value)'"
}
$tests['picker'] = {
    Page 'Lighting'; Tab 'Effects'; Choose 'SrcEffect'
    Click (ById $win 'PalettesBtn'); $pw = AppWindow { param($w) ByName $w 'Cancel' }
    $rec = $pw -and (ByName $pw '★ Recommended'); $four = $pw -and (ByName $pw '4+ colours')
    if ($pw) { Click (ByName $pw 'Cancel') }
    Check 'colour picker: recommended + palettes' ($rec -and $four) "window=$([bool]$pw) recommended=$([bool]$rec) 4+tab=$([bool]$four)"
}
$tests['mode-off'] = {
    # v1.9.6 lighting mode "Off": dark, per-key colours stay
    Page 'Lighting'; Tab 'Effects'
    Choose 'SrcOff'
    $off = Until { (LookText) -match '(?m)^base = off' }; $hint = Visible (ById $win 'OffHint')
    Choose 'SrcEffect'; [void](Until { (LookText) -match '(?m)^base = effect' })
    Check 'lighting mode Off (+ hint)' ($off -and $hint) "saved=$([bool]$off) hint=$hint"
    # v2.0.6: OpenRGB sync switched off on Home brings the solid colour back
    Choose 'SrcStatic'; [void](Until { (LookText) -match '(?m)^base = static' })
    Page 'Home'
    $sw = ById $win 'HomeQuickList'; if (-not $sw) { $sw = $win }
    $tg = $sw.FindFirst($TS::Descendants, (And (Cond $AE::NameProperty 'OpenRGB sync') (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::CheckBox))))
    if ($tg) {
        (Pat $tg $TOG).Toggle()
        $on = Until { (LookText) -match '(?m)^base = follow' }
        (Pat $tg $TOG).Toggle()
        $backTo = Until { (LookText) -match '(?m)^base = static' }
        Check 'sync off brings the solid colour back' ($on -and $backTo) "on=$([bool]$on) back=$([bool]$backTo)"
    } else { Skip 'sync off brings the solid colour back' 'no OpenRGB switch on Home' }
    Page 'Lighting'; Tab 'Effects'; Choose 'SrcEffect'; [void](Until { (LookText) -match '(?m)^base = effect' })
    # v2.0.6: one colour kept from Breathing becomes two for a wave
    SelectItem (ById $win 'EffectBox') 'Breathing'; Start-Sleep -Milliseconds 500
    $lf = NamedPath $looks ([regex]'(?m)^look = (.+)$').Match((SlotText)).Groups[1].Value.Trim()
    $old = [regex]::Match((LookText), '(?m)^colors = .*$').Value.Trim()
    (Get-Content $lf) -replace '^colors = .*$', 'colors = FF0000' | Set-Content $lf -Encoding UTF8
    Choose 'SrcStatic'; [void](Until { (LookText) -match '(?m)^base = static' }); Choose 'SrcEffect'; [void](Until { (LookText) -match '(?m)^base = effect' })   # the app reads the file again
    SelectItem (ById $win 'EffectBox') 'Colour wave'
    $two = Until { (LookText) -match '(?m)^colors = [0-9A-F]{6},[0-9A-F]{6}' }
    Check 'a wave gets a second colour' $two ([regex]::Match((LookText), '(?m)^colors = .*$').Value.Trim())
    if ($old) { (Get-Content $lf) -replace '^colors = .*$', $old | Set-Content $lf -Encoding UTF8 }
}
$tests['preset-preview'] = {
    # v1.9.6: picking another preset shows it on the keyboard with a banner; Back ends it
    Page 'Lighting'; Tab 'Effects'
    $lb = ById $win 'LookBox'
    (Pat $lb $EXP).Expand(); Start-Sleep -Milliseconds 150
    $other = @($lb.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::ListItem)))) | Where-Object { -not (Pat $_ $SEL).Current.IsSelected } | Select-Object -First 1
    if (-not $other) { (Pat $lb $EXP).Collapse(); Skip 'preset preview: banner, keyboard, back' 'only one preset'; return }
    $logLen = (Get-Item "$data\ClaymoreIIBridge.log").Length
    (Pat $other $SEL).Select(); (Pat $lb $EXP).Collapse()
    $banner = Until { Visible (ById $win 'PreviewText') } 2000
    $pv = Until { $t = Get-Content "$data\ClaymoreIIBridge.log" -Raw; $t.Substring([Math]::Min($logLen, $t.Length)) -match 'Preview of preset' } 2500
    Click (ById $win 'PreviewBack')
    $gone = Until { -not (Visible (ById $win 'PreviewText')) } 2000
    $ended = Until { $t = Get-Content "$data\ClaymoreIIBridge.log" -Raw; $t.Substring([Math]::Min($logLen, $t.Length)) -match 'Preview ended' } 2500
    Check 'preset preview: banner, keyboard, back' ($banner -and $pv -and $gone -and $ended) "banner=$([bool]$banner) bridge=$([bool]$pv) back=$([bool]$gone) ended=$([bool]$ended)"
}
$tests['preset-code'] = {
    # v1.13 (F13): Copy as code → Paste code… makes the same lighting under a new name; (F11) New game preset…
    Page 'Lighting'; Tab 'Effects'
    $saved = try { Get-Clipboard -Raw } catch { $null }
    try {
        $src = LookText
        MenuPick 'LookMore' 'Copy as code'
        $code = Until { $c = Get-Clipboard -Raw; if ($c -and $c.StartsWith('CL2P1.')) { $c } } 2000
        MenuPick 'LookMore' 'Paste code…'
        $d = AppWindow { param($w) $w.Current.Name -eq 'Paste preset code' } 6000
        if ($d) { Click (ByName $d 'OK'); Start-Sleep -Milliseconds 500 }
        NameDialog 'Name the preset' 'UiTest code'
        $p = NamedPath $looks 'UiTest code'
        $made = if (Test-Path $p) { Get-Content $p -Raw } else { '' }
        $eff = { param($t) ([regex]'(?m)^name = (.+)$').Match($t).Groups[1].Value.Trim() + '|' + ([regex]'(?m)^color1 = (.+)$').Match($t).Groups[1].Value.Trim() }
        Check 'preset code: copy + paste' ($code -and $made -and (& $eff $made) -eq (& $eff $src)) "code=$([bool]$code) file=$([bool]$made) src=$(& $eff $src) new=$(& $eff $made)"
        if (Visible (ById $win 'PreviewBack')) { Click (ById $win 'PreviewBack') }
        MenuPick 'LookMore' 'New game preset…'
        $g = AppWindow { param($w) $w.Current.Name -eq 'New game preset' } 6000
        $tb = $g.FindFirst($TS::Descendants, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::Edit)))
        (Pat $tb $VAL).SetValue('UiTest game'); Click (ByName $g 'Create'); Start-Sleep -Milliseconds 600
        $gp = NamedPath $looks 'UiTest game'
        $gt = if (Test-Path $gp) { Get-Content $gp -Raw } else { '' }
        Check 'game preset: keys bright, rest dimmed' ($gt -match '(?m)^W = FF3B30' -and $gt -match '(?m)^Space = FF3B30' -and $gt -match '(?m)^brightness = 15\s*$') "file=$([bool]$gt)"
        if (Visible (ById $win 'PreviewBack')) { Click (ById $win 'PreviewBack') }
    } finally { if ($saved) { Set-Clipboard -Value $saved } }
}
$tests['battery-lights'] = {
    # v1.9.6: per profile, no "Leave as it is", my colours + presets + own steps, follow + charge
    Page 'Lighting'; Tab 'Battery'
    $ib = ById $win 'IndicatorBox'
    (Pat $ib $EXP).Expand(); Start-Sleep -Milliseconds 150
    $leave = ByName $ib 'Leave as it is'; (Pat $ib $EXP).Collapse()
    Check 'battery: per profile, no "Leave as it is"' (-not $leave -and (ById $win 'OwnBatteryBox') -eq $null -and (ById $win 'OwnBatteryNote').Current.Name -like '*per profile*') "$((ById $win 'OwnBatteryNote').Current.Name)"
    SelectItem $ib 'Battery level in my colours'
    $lv = Until { (SlotText) -match '(?m)^indicator = levels' }
    $panel = Visible (ById $win 'Bar4Btn'); $steps = Visible (ById $win 'BarStep1')
    $preset = ByName $win 'Battery colours Neon'; if ($preset) { Click $preset }
    $neon = Until { (SlotText) -match '(?m)^bar_colors = 00FFA3,00C2FF,FF00D4,FF2E2E' }
    # v1.9.10: no SetFocus (it took the front); the test app commits a step as soon as its value is set
    (Pat (ById $win 'BarStep1') $VAL).SetValue('80'); Start-Sleep -Milliseconds 150
    (Pat (ById $win 'BarStep2') $VAL).SetValue('60'); Start-Sleep -Milliseconds 150
    (Pat (ById $win 'BarStep3') $VAL).SetValue('30')
    $st = Until { (SlotText) -match '(?m)^bar_steps = 80,60,30' }
    $lbl = (ById $win 'Bar3Label').Current.Name
    Check 'battery: my colours, preset, own steps' ($lv -and $panel -and $steps -and $neon -and $st -and $lbl -eq '3 bars · 80–61%') "saved=$([bool]$lv) colours shown=$panel preset=$([bool]$neon) steps=$([bool]$st) label='$lbl'"
    SelectItem $ib 'Follows the lighting'
    $cb = ById $win 'IndicatorLevelsBox'; $cbShown = Visible $cb; $barsHidden = -not (Visible (ById $win 'Bar4Btn'))
    if ((Pat $cb $TOG).Current.ToggleState -ne 'On') { (Pat $cb $TOG).Toggle() }
    $ll = Until { (SlotText) -match '(?m)^indicator = lighting_levels' }
    Check 'battery: follow lighting + charge' ($cbShown -and $barsHidden -and $ll) "checkbox=$cbShown colours hidden=$barsHidden saved=$([bool]$ll)"
}
$tests['dongle-dim'] = {
    # v2.0.7: Lighting > Battery > Dongle Brightness: one setting for every profile (main settings, not the profile's file)
    Page 'Lighting'; Tab 'Battery'
    function MainIni() { Get-Content "$data\ClaymoreIIBridge.ini" -Raw }
    $lv = ById $win 'DongleLevel'; $offFirst = -not $lv.Current.IsEnabled
    (Pat (ById $win 'DongleDimBox') $TOG).Toggle()
    $on = Until { (MainIni) -match '(?ms)^\[dongle\][^\[]*^dim = true' }
    (Pat (ById $win 'DongleLevel') ([System.Windows.Automation.RangeValuePattern]::Pattern)).SetValue(35)
    $lvl = Until { (MainIni) -match '(?ms)^\[dongle\][^\[]*^level = 35' }
    $st = Until { (Ask 'STATUS') -match ' dongledim=100 ' }                        # the sandbox keyboard is on the cable: not dimmed
    (Pat (ById $win 'DongleDimBox') $TOG).Toggle()
    $off = Until { (MainIni) -match '(?ms)^\[dongle\][^\[]*^dim = false' }
    Check 'dongle brightness: switch, level, only on the dongle' ($offFirst -and $on -and $lvl -and $st -and $off -and (SlotText) -notmatch '\[dongle\]') "on=$([bool]$on) level=$([bool]$lvl) cable=$([bool]$st) off=$([bool]$off)"
}
$tests['new-lights'] = {
    # v1.9.18: Lighting › More Lights (evening dimming, level bar, mic light) and Layers (list + bridge LAYERS)
    Page 'Lighting'; Tab 'Extra Lights'
    function MainIni() { Get-Content "$data\ClaymoreIIBridge.ini" -Raw }
    $ev = ById $win 'EveningOnBox'
    if ((Pat $ev $TOG).Current.ToggleState -ne 'On') { (Pat $ev $TOG).Toggle() }
    $evOn = Until { (MainIni) -match '(?ms)^\[evening\][^\[]*^on = true' }
    $lb = ById $win 'LevelBarBox'; (Pat $lb $TOG).Toggle()
    $lbOff = Until { (MainIni) -match '(?ms)^\[levelbar\][^\[]*^on = false' }
    (Pat $lb $TOG).Toggle()
    SelectItem (ById $win 'MicKeyBox') 'F9'
    $mic = Until { (MainIni) -match '(?ms)^\[mic\][^\[]*^key = F9' }
    $lay = Until { (Ask 'LAYERS') -match 'on=[^ ]*\bmic\b' } 3000
    Check 'more lights: evening, level bar, mic key' ($evOn -and $lbOff -and $mic -and $lay) "evening=$([bool]$evOn) levelbar=$([bool]$lbOff) mic=$([bool]$mic) bridge=$([bool]$lay)"
    Tab 'Overview'
    $rows = Until { ByName $win 'Ripples · Open settings' } 3000      # v1.24: each layer row is one button
    $own = Until { (Ask 'LAYERS') -match 'owner=[0-9A-F]{20,}' } 4000
    Check 'layers: list + owner per light' ($rows -and $own -and (ById $win 'LayerHover')) "rows=$([bool]$rows) owner=$([bool]$own)"
    Tab 'Extra Lights'
    SelectItem (ById $win 'MicKeyBox') 'None (off)'
    if ((Pat $ev $TOG).Current.ToggleState -eq 'On') { (Pat $ev $TOG).Toggle() }
}
$tests['link'] = {
    # v1.9.6 link quality on Home (measured by the bridge: answer time + lost queries; the sandbox answers in ~3 ms)
    Page 'Home'
    $st = Until { $s = Ask 'STATUS'; if ($s -match 'link_n=([3-9]|\d\d)') { $s } } 12000; if (-not $st) { $st = Ask 'STATUS' }
    $hc = ById $win 'GlConn'      # v1.14 (D9): the Keyboard card is optional now; At a Glance shows the connection
    Check 'link quality measured' ($st -match 'link_ms=\d+' -and $hc) "home='$($hc.Current.Name)' $(([regex]'link_\w+=-?\d+').Matches($st) -join ' ')"
}
$tests['header-switch'] = {
    # v1.9.6 header profile buttons: a switch applies and sticks (user: "sometimes turned back to the old one")
    $orig = [int](([regex]' profile=(\d+)').Match((Ask 'STATUS')).Groups[1].Value)
    if ($orig -lt 1) { Skip 'header: profile switch applies + sticks' 'no profile reported'; return }
    $a = if ($orig -eq 2) { 3 } else { 2 }; $b = if ($orig -eq 4) { 5 } else { 4 }
    # the header's toggle buttons (control type Button, named "Profile n"); the Profiles page list items are ListItems
    function HeaderBtn($n) { $win.FindFirst($TS::Descendants, (And (Cond $AE::NameProperty "Profile $n") (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::Button)))) }
    function HeaderClick($n) { (Pat (Must (HeaderBtn $n) "header button $n") $TOG).Toggle(); Start-Sleep -Milliseconds 150 }
    HeaderClick $a; HeaderClick $b; HeaderClick $a
    $got = Until { (Ask 'STATUS') -match " profile=$a " } 3000
    $seen = @(); foreach ($i in 1..8) { Start-Sleep -Milliseconds 400; $seen += ([regex]' profile=(\d+)').Match((Ask 'STATUS')).Groups[1].Value }
    $hdr = (Pat (HeaderBtn $a) $TOG).Current.ToggleState
    Check 'header: profile switch applies + sticks' ($got -and @($seen | Where-Object { $_ -ne "$a" }).Count -eq 0 -and $hdr -eq 'On') "clicked $a,$b,$a -> keyboard: $($seen -join ',') header=$hdr"
    HeaderClick $orig; [void](Until { (Ask 'STATUS') -match " profile=$orig " } 3000)
}
$tests['profiles'] = {
    Page 'Profiles'
    $pb = ById $win 'ProfileBox'; (Pat $pb $EXP).Expand(); Start-Sleep -Milliseconds 300
    $items = $pb.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::ListItem)))
    (Pat $pb $EXP).Collapse()
    Check 'six profiles' ($items.Count -eq 6) "profiles=$($items.Count)"
    Check 'profile picks its look' ((ById $win 'ProfileLookBox') -ne $null) ''
}
$tests['wheel-key'] = {
    # the next-mode key can move to another key (saved in the profile)
    Page 'Macros & Wheel'; Tab 'Wheel'
    Check 'map pinned on Macros & wheel' ((ByName $win 'Esc') -ne $null) ''
    SelectItem (ById $win 'WheelCycleKeyBox') 'M2 (numpad)'
    Check 'wheel: next-mode key moves to M2' ([bool](Until { (SlotText) -match '(?m)^cycle_key = M2' })) "$((ById $win 'WheelHint').Current.Name)"
    SelectItem (ById $win 'WheelCycleKeyBox') 'M3 (numpad)'; [void](Until { (SlotText) -match '(?m)^cycle_key = M3' })
}
$tests['paint'] = {
    Page 'Lighting'; Tab 'Key Colours'
    Check 'paint controls on Lighting' ((ById $win 'PaintToggle') -ne $null -and (ById $win 'EraseToggle') -ne $null) "info=$((ById $win 'PaintInfo').Current.Name)"
    Check 'groups + coloured list on Lighting' ((ByName $win '+ New group') -ne $null -and (ByName $win 'Painted Keys') -ne $null) ''
    # paint / eraser switch off when leaving the tab (user, 2026-11-13); nothing is painted here
    (Pat (ById $win 'EraseToggle') $TOG).Toggle(); Start-Sleep -Milliseconds 300
    $on = (Pat (ById $win 'EraseToggle') $TOG).Current.ToggleState -eq 'On'
    Tab 'Effects'; Tab 'Key Colours'
    Check 'eraser off after a tab switch' ($on -and (Pat (ById $win 'EraseToggle') $TOG).Current.ToggleState -eq 'Off') "was on=$on"
}
$tests['macro-editor'] = {
    Page 'Macros & Wheel'; Tab 'Keys'
    SelectItem (ById $win 'MacroKey') 'F9'
    # v1.9.17 (U22): the editor only shows the key's colour and links to Lighting › Keys & Groups
    Check 'macro editor: colour row links to Key Colours' ((ById $win 'MacroFixed') -eq $null -and (Visible (ByName $win 'Lighting › Key Colours'))) ''
    SelectItem (ById $win 'MacroKey') 'F8'
    $chosen = (Pat (ById $win 'MacroTypeChips') ([System.Windows.Automation.SelectionPattern]::Pattern)).Current.GetSelection()
    Check 'unset key shows Default action' ($chosen.Count -eq 1 -and $chosen[0].Current.Name -like 'Default*') "shown=$($chosen[0].Current.Name)"
    SelectItem (ById $win 'MacroKey') 'Wheel'
    Check 'wheel: direction row + link to its settings' ((ById $win 'WheelEditNote') -ne $null -and (ByName $win 'Wheel settings…') -ne $null) "$((ById $win 'WheelEditNote').Current.Name)"
    Check 'macro set selector on the Keys tab' ((ById $win 'MacroSetBox') -ne $null -and (ById $win 'MacroSetMore') -ne $null) "for=$((ById $win 'MacroSetFor').Current.Name)"
    SelectItem (ById $win 'MacroKey') 'Bar1'
    $note = ById $win 'MacroLightNote'; $type = ById $win 'MacroTypeChips'
    Check 'light-only editor (Bar1)' ($note -and -not $note.Current.IsOffscreen -and (-not $type -or $type.Current.IsOffscreen) -and (Visible (ByName $win 'Lighting › Key Colours'))) ''
    SelectItem (ById $win 'MacroKey') 'M1'
    $t = ById $win 'MacroTypeChips'; $rec = $t -and -not $t.Current.IsOffscreen; $fx = Visible (ByName $win 'Lighting › Key Colours')
    Check 'numpad M1 in key list, macro editor' ($rec -and -not $fx) "editor=$([bool]$rec) colourOn=$fx"
    $chosen = (Pat $t ([System.Windows.Automation.SelectionPattern]::Pattern)).Current.GetSelection()
    Check 'M1 shows its real state' ($chosen.Count -eq 1 -and $chosen[0].Current.Name -notlike '*normally*') "shown=$($chosen[0].Current.Name)"
}
$tests['macro-recorder'] = {
    # v1.9.19 F8 text fields + F7 recorder window (no key presses here: the step list is checked with Add a wait / delete)
    Page 'Macros & Wheel'; Tab 'Keys'
    SelectItem (ById $win 'MacroKey') 'F7'
    (Pat (Must (ByName (ById $win 'MacroTypeChips') 'Type text') 'Type text chip') $SEL).Select(); Start-Sleep -Milliseconds 300
    $field = ById $win 'MacroField'
    if (Visible $field) { SelectItem $field "Today's date" }
    $v = (Pat (ById $win 'MacroValue') $VAL).Current.Value
    Check 'text macro: Insert field puts {date} in' ((Visible $field) -and $v -match '\{date\}') "value=$v"
    (Pat (Must (ByName (ById $win 'MacroTypeChips') 'Recorded macro (keypresses and pauses)') 'Recorded chip') $SEL).Select(); Start-Sleep -Milliseconds 300
    $steps = ById $win 'MacroSteps'
    Check 'recorded macro: Record or edit steps button' ((Visible $steps) -and -not (Visible (ById $win 'MacroValue'))) ''
    Click $steps
    $d = AppWindow { param($w) $w.Current.Name -eq 'Record a macro' } 5000
    $ok = $false; $delOk = $false; $refused = $false
    if ($d) {
        Click (ByName $d 'Add a wait'); Start-Sleep -Milliseconds 300
        $ok = (ByName $d 'Wait time for step 1 in milliseconds') -ne $null -and (ByName $d 'Record delays') -ne $null
        Click (ByName $d 'Delete step 1'); Start-Sleep -Milliseconds 300
        $delOk = (ByName $d 'Wait time for step 1 in milliseconds') -eq $null
        Click (ByName $d 'OK'); Start-Sleep -Milliseconds 300
        $refused = (ByName $d 'Record at least one key first.') -ne $null
        Click (ByName $d 'Cancel'); Start-Sleep -Milliseconds 400
    }
    Check 'recorder: wait added, deleted, empty macro refused' ($d -and $ok -and $delOk -and $refused) "open=$([bool]$d) add=$ok delete=$delOk refused=$refused"
}
$tests['app-rule'] = {
    Page 'Apps'
    Click (ByName $win 'Add game or app')                     # v1.24: the editor opens for a new rule
    (Pat (ById $win 'AppExe') $VAL).SetValue('SelfTest Game'); Start-Sleep -Milliseconds 300
    $name2 = ([regex]'(?m)^name = (.+)$').Match((Get-Content "$slots\2.ini" -Raw)).Groups[1].Value.Trim()
    SelectItem (ById $win 'AppProfile') "2 · $name2"
    Click (ByName $win 'Save rule')
    $apps = if (Test-Path "$data\Apps.ini") { Get-Content "$data\Apps.ini" -Raw } else { '' }
    Check 'app rule saved' ($apps -match '\[selftest game\.exe\]' -and $apps -match 'slot = 2') "msg=$((ById $win 'AppMsg').Current.Name)"
    $rows = (ById $win 'AppList').FindAll($TS::Children, [System.Windows.Automation.Condition]::TrueCondition)
    Check 'rule listed' ($rows.Count -ge 1) "rows=$($rows.Count) now=$((ById $win 'AppNow').Current.Name)"
    Click (ByName $win 'Remove rule')
    $apps = if (Test-Path "$data\Apps.ini") { Get-Content "$data\Apps.ini" -Raw } else { '' }
    Check 'app rule removed' (-not ($apps -match 'selftest')) ''
}
$tests['home-edit'] = {
    # v1.9 Home cards (user picked 2A): edit mode, move a card, reset
    Page 'Home'
    Click (ById $win 'HomeEditBtn')
    # v1.24: each card has a grip and a "Card options" menu (Move earlier / later, widths, Hide card)
    $tools = @($win.FindAll($TS::Descendants, (And (Cond $AE::NameProperty 'Card options') (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::Button)))))
    Check 'home: edit tools on the cards' ($tools.Count -ge 2 -and (ByName $win 'Done') -ne $null -and (ByName $win 'Add card…') -ne $null) "menus=$($tools.Count)"
    $before = [regex]::Match((AppJson), '"HomeCards":"([^"]*)"').Groups[1].Value
    if (-not $before) { $before = 'quick:S,macros:S,history:S,usage:S,focus:S,look:S' }      # v1.24 standard
    $c = $before -split ','; $c[0], $c[1] = $c[1], $c[0]
    MenuPick $tools[0] 'Move later'
    $aj = AppJson
    Check 'home: card order saved' ($aj -match [regex]::Escape('"HomeCards":"' + ($c -join ','))) ([regex]'"HomeCards":"[^"]*"').Match($aj).Value
    Click (ById $win 'HomeResetBtn'); Click (ById $win 'HomeEditBtn')
    $aj = AppJson
    Check 'home: reset + done' ($aj -match '"HomeCards":null' -and (ByName $win 'Edit Home') -ne $null -and (Visible (ById $win 'GlBat'))) "cards=$(([regex]'"HomeCards":[^,]*').Match($aj).Value)"
}
$tests['undo-tips'] = {
    # v1.9.17: Home tips close for good (U20); Undo for 10 s after a reset (F19)
    Page 'Home'
    $tip = ByName $win 'Close the tip Pick a colour'
    if ($tip) { Click $tip }
    Check 'home tip closes for good' ((AppJson) -match '"HomeTipsHidden":\[[^\]]*"colour"') "tip found=$([bool]$tip)"
    Click (ById $win 'HomeEditBtn'); Start-Sleep -Milliseconds 600   # v1.25: the edit tools appear after the board rebuilds
    $tools = @($win.FindAll($TS::Descendants, (And (Cond $AE::NameProperty 'Card options') (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::Button)))))
    MenuPick $tools[0] 'Move later'
    $moved = [regex]::Match((AppJson), '"HomeCards":"([^"]*)"').Groups[1].Value
    Click (ById $win 'HomeResetBtn')
    Check 'undo bar after a reset' (Visible (ById $win 'UndoBtn')) ''
    Click (ById $win 'UndoBtn')
    $aj = AppJson
    Check 'undo puts the cards back' ($moved -and $aj -match [regex]::Escape('"HomeCards":"' + $moved + '"')) "moved=$moved now=$(([regex]'"HomeCards":[^,]*').Match($aj).Value)"
    Click (ById $win 'HomeResetBtn'); Click (ById $win 'HomeEditBtn')
}
$tests['game-profile'] = {
    # v1.9 (user picked 1A): own profile for a rule, edited in the rule
    Page 'Apps'
    Click (ByName $win 'Add game or app')
    (Pat (ById $win 'AppExe') $VAL).SetValue('SelfTest Game'); Start-Sleep -Milliseconds 300
    SelectItem (ById $win 'AppProfile') 'Separate profile for this app'
    Click (ByName $win 'Save rule')
    $apps = if (Test-Path "$data\Apps.ini") { Get-Content "$data\Apps.ini" -Raw } else { '' }
    $gf = "$data\Games\selftest game.exe.ini"
    $g = if (Test-Path $gf) { Get-Content $gf -Raw } else { '' }
    $gl = ([regex]'(?m)^look = (.+)$').Match($g).Groups[1].Value.Trim()
    Check 'game profile made' ($apps -match 'own = true' -and $gl -and (Test-Path (NamedPath $looks $gl))) "look=$gl msg=$((ById $win 'AppMsg').Current.Name)"
    SelectItem (ById $win 'AppOwnWheel') 'Vertical scroll'
    Check 'game profile edited in the rule' ((Get-Content $gf -Raw) -match '(?m)^mode = scroll') ''
    # v2.0.6: Edit opens the game's preset also when Lighting was left on another tab; a used preset can't be deleted
    Page 'Lighting'; Tab 'Key Colours'
    Page 'Apps'
    Click (ByName $win 'Edit'); Start-Sleep -Milliseconds 500
    $shownLook = (Pat (ById $win 'LookBox') ([System.Windows.Automation.SelectionPattern]::Pattern)).Current.GetSelection() | ForEach-Object { $_.Current.Name }
    Check 'Edit opens the game preset' ($shownLook -eq $gl) "shown=$shownLook want=$gl"
    Page 'Apps'
    Click (ByName $win 'Remove rule')
    Check 'game profile removed with its rule' (-not (Test-Path $gf)) ''
}
$tests['macro-sets'] = {
    # v1.9.3 Duplicate and Rename through the real name dialog; v1.9.5 Reset all keys asks first
    $msets = "$data\Macros"
    Page 'Macros & Wheel'; Tab 'Keys'
    MenuPick 'MacroSetMore' 'Duplicate…'; NameDialog 'Duplicate key set' 'UiTest set'
    $dupOk = (Test-Path (NamedPath $msets 'UiTest set')) -and ((SlotText) -match '(?m)^set = UiTest set\s*$')
    MenuPick 'MacroSetMore' 'Rename…'; NameDialog 'Rename key set' 'UiTest renamed'
    $renOk = (Test-Path (NamedPath $msets 'UiTest renamed')) -and -not (Get-Content "$msets\index.ini" -Raw).Contains('= UiTest set') -and ((SlotText) -match '(?m)^set = UiTest renamed\s*$')
    Check 'macro set duplicated + renamed' ($dupOk -and $renOk) "dup=$dupOk rename=$renOk files=$((Get-ChildItem $msets -Name) -join ',')"
    $ms = Get-Content (NamedPath $msets 'UiTest renamed') -Raw
    $ms = if ($ms -match '(?m)^\[keys\]') { $ms -replace '(?m)^\[keys\]\s*$', "[keys]`r`nF13 = text:uitest" } else { $ms + "`r`n[keys]`r`nF13 = text:uitest`r`n" }
    [IO.File]::WriteAllText((NamedPath $msets 'UiTest renamed'), $ms, (New-Object Text.UTF8Encoding $true))
    MenuPick 'MacroSetMore' 'Restore default keys…'
    $btn = Until { $AE::RootElement.FindFirst($TS::Descendants, (And (Cond $AE::NameProperty 'Restore all keys') (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::Button)))) } 3000
    $asked = $btn -ne $null; if ($btn) { Click $btn; Start-Sleep -Milliseconds 400 }
    Check 'macro set: reset all keys asks, then clears' ($asked -and -not ((Get-Content (NamedPath $msets 'UiTest renamed') -Raw) -match 'F13')) "asked=$asked"
}
$tests['sync-note'] = {
    # v1.9 (user picked 4A): closest effect + note on the stored profile
    Page 'Profiles'; Click (ByName $win 'Edit stored lighting…')
    Click (ByName $win 'Match preset')
    $n = ([regex]'profile=(\d+)').Match((Ask 'STATUS')).Groups[1].Value; if (-not $n -or $n -eq '-1' -or $n -eq '0') { $n = 1 }
    $onb = Get-Content "$data\Onboard.ini" -Raw
    $sec = ([regex]"(?s)\[slot$n\](.*?)(\r?\n\[|$)").Match($onb).Groups[1].Value
    $fx = ([regex]'(?m)^effect = (.*)$').Match($sec).Groups[1].Value.Trim(); $note = ([regex]'(?m)^note = (.*)$').Match($sec).Groups[1].Value.Trim()
    $shown = ById $win 'OnbNote'
    $noteOnScreen = $shown -and -not $shown.Current.IsOffscreen -and $shown.Current.Name -ne ''
    Check 'closest effect + note' ($fx -and (($note -ne '') -eq $noteOnScreen)) "effect=$fx note=$note"
    Click (ByName $win 'Close the editor')
}
$tests['backup-restore'] = {
    # v1.9 (user picked 3B): back up, then restore only the main settings (the file dialogs are answered by the test)
    Page 'Settings'; Tab 'Backup'
    $zip = "$data\uitest-backup.zip"; Remove-Item $zip -ErrorAction SilentlyContinue
    FileAnswer $zip; Click (ByName $win 'Back up settings…')
    $made = Until { Test-Path $zip } 4000
    Check 'backup written' $made "info=$((ById $win 'BackupInfo').Current.Name)"
    FileAnswer $zip; Click (ByName $win 'Restore…')
    $pick = AppWindow { param($w) $w.Current.Name -eq 'Restore settings' } 6000
    if (-not $pick) { throw "the 'Restore settings' window did not open" }
    $boxes = @($pick.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::CheckBox))))
    foreach ($b in $boxes) { if ($b.Current.Name -notlike 'Main settings*') { (Pat $b $TOG).Toggle() } }
    Click ($pick.FindFirst($TS::Descendants, (Cond $AE::NameProperty 'Restore')))
    $info = Until { $i = (ById $win 'BackupInfo').Current.Name; if ($i -eq 'Restored: main settings.') { $i } } 4000
    if (-not $info) { $info = (ById $win 'BackupInfo').Current.Name }
    Check 'restore asks for parts, takes only those' ($boxes.Count -ge 4 -and $info -eq 'Restored: main settings.') "parts=$($boxes.Count) info=$info open=$((AppWindow { param($w) $w.Current.Name -ne $win.Current.Name } 300).Current.Name)"
    Remove-Item $zip -ErrorAction SilentlyContinue
}
$tests['restore-risky'] = {
    # v1.20 (review SEC-1 / SEC-2, DT-11): a backup's recorded macro, key combination and "run :x" are listed unticked
    # and left out; a one-key remap is restored without a question
    Page 'Settings'; Tab 'Backup'
    $ini = "$data\ClaymoreIIBridge.ini"; $keep = Get-Content $ini -Raw
    $zip = "$data\uitest-risky.zip"; Remove-Item $zip -ErrorAction SilentlyContinue
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    # written to a file first, then added: a zip entry stream is write-only (StreamWriter on it failed in PowerShell 7)
    $src = "$data\uitest-risky.ini"
    Set-Content $src ($keep + "`r`n[keys]`r`nSpace = seq:r1|+A|-A`r`nEnter = run :notepad.exe`r`nTab = key:Win+R`r`nB = key:C`r`n") -NoNewline
    $z = [IO.Compression.ZipFile]::Open($zip, 'Create')
    try { [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $src, 'ClaymoreIIBridge.ini') }
    finally { $z.Dispose(); Remove-Item $src -ErrorAction SilentlyContinue }
    try {
        FileAnswer $zip; Click (ByName $win 'Restore…')
        $pick = AppWindow { param($w) $w.Current.Name -eq 'Restore settings' } 6000
        if (-not $pick) { throw "the 'Restore settings' window did not open" }
        Click ($pick.FindFirst($TS::Descendants, (Cond $AE::NameProperty 'Restore')))
        $risk = AppWindow { param($w) $w.Current.Name -like '*Press Keys*' } 6000
        if (-not $risk) { throw "the risky-macro list did not open (info: $((ById $win 'BackupInfo').Current.Name))" }
        $boxes = @($risk.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty ([System.Windows.Automation.ControlType]::CheckBox))))
        $on = @($boxes | Where-Object { (Pat $_ $TOG).Current.ToggleState -eq 'On' })
        Click ($risk.FindFirst($TS::Descendants, (Cond $AE::NameProperty 'Restore')))
        [void](Until { (ById $win 'BackupInfo').Current.Name -like 'Restored*' } 4000)
        $after = Get-Content $ini -Raw
        # whole lines only: the file's own comments show a "seq:r1|…" example
        $gone = $after -notmatch '(?m)^Space = seq:r1' -and $after -notmatch '(?m)^Enter = run :notepad' -and $after -notmatch '(?m)^Tab = key:Win\+R'
        Check 'restore lists seq / combination / "run :x" unticked, leaves them out' ($boxes.Count -eq 3 -and $on.Count -eq 0 -and $gone -and $after -match '(?m)^B = key:C') "listed=$($boxes.Count) ticked=$($on.Count) gone=$gone items=$(($boxes | ForEach-Object { $_.Current.Name }) -join ' / ')"
    } finally { Set-Content $ini $keep -NoNewline; Remove-Item $zip -ErrorAction SilentlyContinue }
}
$tests['log-export'] = {
    # v1.9.1 "Save logs for a bug report": zip written, no key data, no program names, no user folder
    $appLog = "$data\ClaymoreIIControl.log"; $probe = 'uitest-probe: LEARN pressed A'
    Add-Content $appLog "2000-01-01 00:00:00 $probe"
    $lz = "$data\uitest-logs.zip"; Remove-Item $lz -ErrorAction SilentlyContinue
    Page 'Settings'; Tab 'General'
    FileAnswer $lz; Click (ByName $win 'Save logs for a bug report…')
    [void](Until { Test-Path $lz } 4000); Start-Sleep -Milliseconds 300
    $bad = @(); $names = @(); $appNames = @()
    if (Test-Path $lz) {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $za = [System.IO.Compression.ZipFile]::OpenRead($lz)
        try {
            $names = @($za.Entries | ForEach-Object FullName)
            $exes = @(if (Test-Path "$data\Apps.ini") { Select-String -Path "$data\Apps.ini" -Pattern '^\s*\[(.+?)\]' | ForEach-Object { $_.Matches[0].Groups[1].Value } })
            foreach ($en in $za.Entries) {
                if ($en.FullName -match 'keyboard-check|ClaymoreKeys|^Macros/') { $bad += "file:$($en.FullName)" }
                $r = New-Object System.IO.StreamReader($en.Open()); $t = $r.ReadToEnd(); $r.Dispose()
                if ($en.FullName -ne 'README.txt') { $appNames += @([regex]::Matches($t, 'app\d+\.exe') | ForEach-Object Value) }
                if ($t -match 'Fn \+ \d+:') { $bad += "fn:$($en.FullName)" }
                if ($t.Contains($probe)) { $bad += "probe:$($en.FullName)" }
                if ($t -match '(?m)^\[(keys|special|macros)\]\r?\n(?!; \(left out)') { $bad += "keys:$($en.FullName)" }
                if ($t.IndexOf($env:USERPROFILE, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $bad += "home:$($en.FullName)" }
                foreach ($m in [regex]::Matches($t, '[A-Za-z0-9_.\-]+\.exe\b')) { if ($m.Value -notmatch '^(Claymore|OpenRGB|app\d+\.exe$)') { $bad += "exe:$($m.Value)" } }
                foreach ($x in $exes) { if ($x -and $t.IndexOf($x, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $bad += "exe:$($en.FullName)" } }
            }
        } finally { $za.Dispose() }
    }
    Check 'log export: summary + logs, no keys / names / home' ((Test-Path $lz) -and ($names -contains 'README.txt') -and ($names -contains 'logs/ClaymoreIIBridge.log') -and $bad.Count -eq 0) "files=$($names -join ',') bad=$($bad -join ',')"
    $appNames = @($appNames | Sort-Object -Unique)
    $lockExes = @([regex]::Matches([regex]::Match((AppJson), '"LockApps":\[([^\]]*)\]').Groups[1].Value, '[^",]+\.exe') | ForEach-Object Value)
    $bridgeExes = @(@([regex]::Matches((Get-Content "$data\ClaymoreIIBridge.log" -Raw), '(?<=App rule -> )[^\s(]+\.exe') | ForEach-Object Value) + $lockExes | ForEach-Object { $_.ToLowerInvariant() } | Sort-Object -Unique)
    Check 'log export: one hidden name per program' ($appNames.Count -eq $bridgeExes.Count) "programs=$($bridgeExes.Count) hidden=$($appNames -join ',')"
    Remove-Item $lz -ErrorAction SilentlyContinue
}
$tests['device'] = {
    # v1.9: the light finder and the key learner are no longer in the app; the keyboard check stays
    Page 'Device'; Tab 'Layout'
    Check 'learn button gone' ((ByName $win 'Learn the numpad keys (M1–M4, wheel)…') -eq $null) ''
    Tab 'Overview'
    Check 'keyboard check button' ((ByName $win 'Keyboard check…') -ne $null) ''
}
$tests['drive'] = {
    # v1.9.4: without a Google client in this build it says so and Connect stays off (nothing goes online)
    Page 'Settings'; Tab 'Backup'
    $dc = ByName $win 'Connect Google Drive…'; $ds = ById $win 'DriveStatus'
    # v1.9.16: builds with the owner's Google client (v1.9.13+) say "Not connected." with Connect on; nothing goes online before a click
    Check 'drive: not connected, nothing online' ($dc -ne $null -and (($ds.Current.Name -like 'Not set up*' -and -not $dc.Current.IsEnabled) -or ($ds.Current.Name -eq 'Not connected.' -and $dc.Current.IsEnabled))) "status=$($ds.Current.Name)"
}
$tests['tour'] = {
    # v1.9.4: Settings opens the tour, Next walks the pages, Close ends it
    Page 'Settings'; Tab 'General'
    Click (ByName $win 'Show the app tour')
    $tw = AppWindow { param($w) $w.Current.Name -eq 'App tour' } 3000
    if ($tw) { Click (ByName $tw 'Next'); Click (ByName $tw 'Next'); Start-Sleep -Milliseconds 500 }
    $title = (ById $win 'PageTitle').Current.Name
    if ($tw) { Click (ByName $tw 'Close') }
    Check 'app tour walks the pages' ($tw -ne $null -and $title -eq 'Lighting') "tour=$([bool]$tw) page=$title"
}
$tests['focus'] = {
    # v1.9.4: the switch turns focus mode on (ready look), Start runs it (F1 in the focus colour), the switch off clears it
    Page 'Focus'; Tab 'Timer'
    # v2.0.1 (owner): the Focus mode switch in the card header shows the ready look (the ⋯ menu is gone), End timer clears it
    if ((ById $win 'FocusEndBtn').Current.IsEnabled) { Click (ById $win 'FocusEndBtn'); Start-Sleep -Milliseconds 500 }
    $fsw = ById $win 'FocusModeSwitch'; if ((Pat $fsw $TOG).Current.ToggleState -ne 'On') { (Pat $fsw $TOG).Toggle() }
    $f12r = Until { $x = (Frame).Substring(14 * 6, 6); if ($x -ne '000000' -and $x -ne 'FF1818' -and $x -ne '006FFF') { $x } } 3000; if (-not $f12r) { $f12r = (Frame).Substring(14 * 6, 6) }
    Check 'focus mode on = ready look' ($f12r -ne '000000' -and $f12r -ne 'FF1818' -and $f12r -ne '006FFF') "f12 ready=$f12r"
    $fc = [regex]::Match((AppJson), '"FocusColor":"([0-9A-Fa-f]{6})"').Groups[1].Value.ToUpper(); if (-not $fc) { $fc = 'FF1818' }
    $fb = [regex]::Match((AppJson), '"FocusBright":(\d+)').Groups[1].Value; if ($fb -and [int]$fb -lt 100) { $fc = '' }   # dimmed: compare "not black" only
    Click (ById $win 'FocusStartBtn')
    $f1 = Until { $x = (Frame).Substring(3 * 6, 6); if (($fc -and $x -eq $fc) -or (-not $fc -and $x -ne '000000' -and $x -ne $f12r)) { $x } } 3000; if (-not $f1) { $f1 = (Frame).Substring(3 * 6, 6) }
    Click (ById $win 'FocusEndBtn')
    $fr2 = Until { $x = Frame; if ($x.Substring(3 * 6, 6) -ne $f1) { $x } } 3000; if (-not $fr2) { $fr2 = Frame }
    Check 'focus timer start / mode off' ((($fc -and $f1 -eq $fc) -or (-not $fc -and $f1 -ne '000000')) -and $fr2.Substring(3 * 6, 6) -ne $f1) "focus colour=$fc f1 while running=$f1 after=$($fr2.Substring(18, 6))"
    Tab 'Settings'
    Check 'focus: timer keys listed' ((ByName $win 'Key for Start / pause') -ne $null) ''
}
$tests['indicator-gone'] = {
    Page 'Lighting'; Tab 'Battery'
    Check 'indicator finder gone' ((($win.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like 'Find the indicator*' }) -eq $null)) ''
}

if ($List) { $tests.Keys; return }
$run = @($tests.Keys)
if ($From) { $i = $run.IndexOf($From); if ($i -lt 0) { throw "no check '$From' (see -List)" }; $run = $run[$i..($run.Count - 1)] }
if ($Only) { $Only = @($Only | ForEach-Object { $_ -split ',' } | Where-Object { $_ }); $run = @($run | Where-Object { $id = $_; @($Only | Where-Object { $id -like $_ }).Count -gt 0 }) }
if (-not $run) { throw 'no check matches (see -List)' }

# ---- v2.0.0: run on a desktop of its own ------------------------------------------------------------------------------
# Owner 2026-12-06: drop-down lists popped up at the bottom-right and took the mouse and the keyboard during the run.
# Measured: the DWM cloak of UiTestMode never took (cloaked=0 on every window), WPF keeps an opened list on the screen
# (bottom-right corner, topmost, hit-testable) and opening it left no foreground window, so typing went nowhere.
# Fix: the test runs in a second Windows desktop (CreateDesktop, no admin), like a second screen nobody looks at:
# its windows, lists, menus and focus changes stay there; the user's desktop, mouse and keyboard are never touched.
# The bridge and app the test starts inherit that desktop. -Here runs on the user's desktop (to watch a check).
if (-not $Here -and -not $env:CLAYMORE_UITEST_DESKTOP) {
    Add-Type @'
using System; using System.Runtime.InteropServices;
public static class UiTestDesk {
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern IntPtr CreateDesktop(string name, IntPtr dev, IntPtr dm, int flags, uint access, IntPtr sa);
  [DllImport("user32.dll")] public static extern bool CloseDesktop(IntPtr h);
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct SI { public int cb; public string r; public string desk; public string title; public int x, y, w, h, cx, cy, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] public struct PI { public IntPtr hp, ht; public int pid, tid; }
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool CreateProcess(string app, string cmd, IntPtr pa, IntPtr ta, bool inh, uint flags, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
  [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
}
'@
    $deskName = "ClaymoreUiTest-$port"; $log = "$env:TEMP\ClaymoreUiTest-$port.log"
    Remove-Item $log -ErrorAction SilentlyContinue
    $desk = [UiTestDesk]::CreateDesktop($deskName, [IntPtr]::Zero, [IntPtr]::Zero, 0, 0x10000000, [IntPtr]::Zero)   # GENERIC_ALL
    if ($desk -eq [IntPtr]::Zero) { throw "could not make the test desktop (error $([Runtime.InteropServices.Marshal]::GetLastWin32Error())); -Here runs on yours" }
    $a = @()
    if ($Only) { $a += "-Only '$($Only -join ',')'" }
    if ($From) { $a += "-From '$From'" }
    if ($PSBoundParameters.ContainsKey('Dir')) { $a += "-Dir '$Dir'" }
    if ($Keep) { $a += '-Keep' }
    $shell = (Get-Process -Id $PID).Path
    $cmd = "`"$shell`" -NoProfile -ExecutionPolicy Bypass -Command `"& '$PSCommandPath' $($a -join ' ') *> '$log'`""
    $si = New-Object UiTestDesk+SI; $si.cb = [Runtime.InteropServices.Marshal]::SizeOf($si); $si.desk = "WinSta0\$deskName"
    $pi = New-Object UiTestDesk+PI
    $env:CLAYMORE_UITEST_DESKTOP = '1'     # the copy started below inherits it and runs the checks itself
    try {
        # CREATE_NO_WINDOW; PowerShell turns $null into "", so the program and folder are given in full
        if (-not [UiTestDesk]::CreateProcess($shell, $cmd, [IntPtr]::Zero, [IntPtr]::Zero, $false, 0x08000000, [IntPtr]::Zero, $PSScriptRoot, [ref]$si, [ref]$pi)) {
            throw "could not start the test on its desktop (error $([Runtime.InteropServices.Marshal]::GetLastWin32Error()))"
        }
        "uitest runs on its own desktop ($deskName): keep using the PC as usual"
        $shown = 0; $done = $false
        while (-not $done) {
            $done = [UiTestDesk]::WaitForSingleObject($pi.hp, 500) -eq 0
            $lines = @(try { Get-Content $log -ErrorAction Stop } catch { })
            if ($lines.Count -gt $shown) { $lines[$shown..($lines.Count - 1)]; $shown = $lines.Count }
        }
        $last = @(Get-Content $log -ErrorAction SilentlyContinue | Where-Object { $_ -like 'uitest:*' } | Select-Object -Last 1)
        $ok = $last.Count -and $last[0] -like '*all passed*'
    }
    finally {
        Remove-Item Env:CLAYMORE_UITEST_DESKTOP -ErrorAction SilentlyContinue
        if ($pi.hp -ne [IntPtr]::Zero) {
            # stopped with Ctrl+C: end the hidden run too, and what it started
            if ([UiTestDesk]::WaitForSingleObject($pi.hp, 0) -ne 0) {
                Stop-Process -Id $pi.pid -Force -ErrorAction SilentlyContinue
                Get-CimInstance Win32_Process -Filter "Name like 'ClaymoreII%'" | Where-Object { $_.CommandLine -match '--sandbox|--uitest' -and $_.ExecutablePath -like "$Dir\*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
            }
            [void][UiTestDesk]::CloseHandle($pi.hp); [void][UiTestDesk]::CloseHandle($pi.ht)
        }
        [void][UiTestDesk]::CloseDesktop($desk)
        Remove-Item $log -ErrorAction SilentlyContinue
    }
    if (-not $ok) { exit 1 }
    return
}

# ---- run ------------------------------------------------------------------------------------------------------------
$errors = @(); $failed = @()
$env:CLAYMORE_DATA = $data; $env:CLAYMORE_PORT = "$port"       # only this script and the programs it starts see these
$script:bridge = $null; $script:app = $null; $script:win = $null
try {
    Get-CimInstance Win32_Process -Filter "Name like 'ClaymoreII%'" | Where-Object { $_.CommandLine -match '--sandbox|--uitest' -and $_.ExecutablePath -like "$Dir\*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory -Force $data | Out-Null
    StartBridge
    StartApp
    '{0,-16} {1,-44} {2}  {3}' -f 'start', 'test app + sandbox bridge', 'PASS', "data=$data"
    foreach ($id in $run) {
        $script:current = $id
        $n0 = $script:results.Count
        try {
            $app.Refresh(); if ($app.HasExited) { StartApp }
            & $tests[$id]
        }
        catch {
            $errors += $id
            '{0,-16} {1,-44} {2}  {3}' -f $id, 'ERROR', 'FAIL', "$($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))"
            try { Calm } catch { }
        }
        if (@($script:results | Select-Object -Skip $n0 | Where-Object { -not $_.Ok }).Count) { $failed += $id; try { Calm } catch { } }
        $app.Refresh(); if ($app.HasExited) { $errors += "$id (the app exited)"; '{0,-16} app exited during this check: restarting it' -f $id }
    }
}
catch { $errors += 'start'; "ERROR: $($_.Exception.Message)  (line $($_.InvocationInfo.ScriptLineNumber))" }
finally {
    foreach ($p in $script:app, $script:bridge) { if ($p) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } }
    Remove-Item Env:CLAYMORE_DATA, Env:CLAYMORE_PORT -ErrorAction SilentlyContinue
    $bad = @($failed + $errors | ForEach-Object { ($_ -split ' ')[0] } | Sort-Object -Unique)
    $nf = @($script:results | Where-Object { -not $_.Ok }).Count
    if ($bad.Count -eq 0 -and -not $Keep) { Start-Sleep -Milliseconds 300; Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue }
    else { "data folder kept: $data" }
    if ($bad.Count) { "rerun the failed ones: powershell -ExecutionPolicy Bypass -File tools/uitest.ps1 -Only $($bad -join ',')" }
    "uitest: $(if ($bad.Count) { "$nf FAILED, $($errors.Count) errors" } else { 'all passed' }) ($($script:results.Count) checks in $($run.Count) groups) in $([int]$clock.Elapsed.TotalSeconds) s"
}
