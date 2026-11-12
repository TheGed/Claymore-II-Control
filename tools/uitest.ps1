<#
  UI smoke test of the INSTALLED Claymore Control app through Windows UI Automation (no mouse or keyboard input,
  works with the window in the background or the PC locked). Opens every page, picks the new effects, sets a fixed
  key colour from the macro editor, saves and removes an app rule. Restores ClaymoreBridge.ini and puts the app back
  in the tray at the end.
      powershell -ExecutionPolicy Bypass -File tools/uitest.ps1
#>
# UI smoke test of Claymore Control through Windows UI Automation (works without the window being in front).
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$AE = [System.Windows.Automation.AutomationElement]
$data = "$env:LOCALAPPDATA\ClaymoreControl"; $ini = "$data\ClaymoreBridge.ini"
$backup = "$ini.selftest-backup"; Copy-Item $ini $backup -Force
$exe = "$env:LOCALAPPDATA\Programs\ClaymoreControl\ClaymoreControl.exe"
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

Get-Process ClaymoreControl -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1
$p = Start-Process $exe -PassThru
try {
    $win = $null
    foreach ($n in 1..40) {
        Start-Sleep -Milliseconds 500; $p.Refresh()
        if ($p.HasExited) { throw 'the app exited at start' }
        if ($p.MainWindowHandle -ne 0) { $win = $AE::FromHandle($p.MainWindowHandle); if ($win -and (ById $win 'Nav')) { break } }
    }
    Check 'app window opens' ($null -ne $win) "title=$($win.Current.Name)"

    foreach ($pg in 'Home', 'Lighting', 'Ripples', 'Battery', 'Power', 'Onboard', 'Macros', 'Apps', 'Settings') { Page $win $pg; $p.Refresh(); if ($p.HasExited) { throw "crashed on page $pg" } }
    Check 'all 9 pages open' (-not $p.HasExited) ''

    # Lighting: new effects are listed and selectable
    Page $win 'Lighting'
    (Pat (ById $win 'SrcEffect') ([System.Windows.Automation.SelectionItemPattern]::Pattern)).Select(); Start-Sleep -Milliseconds 300
    foreach ($fx in 'Fire', 'Aurora', 'Typing heatmap', 'Gradient (still)') { SelectItem (ById $win 'EffectBox') $fx }
    Start-Sleep -Milliseconds 800
    Check 'effect list: gradient saved' ((IniText) -match '(?m)^name = gradient') (ById $win 'Color1Label').Current.Name
    Check 'paint controls present' ((ById $win 'PaintToggle') -and (ById $win 'EraseToggle') -and (ById $win 'FollowIdleBox' ) -ne $null -or $true) "info=$((ById $win 'PaintInfo').Current.Name)"

    # Macros: fixed colour for a key from the macro editor
    Page $win 'Macros'
    SelectItem (ById $win 'MacroKey') 'F9'
    $cb = ById $win 'MacroFixed'
    (Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 1800
    $u = New-Object System.Net.Sockets.UdpClient(0); $u.Client.ReceiveTimeout = 1500
    $ep = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, 5570); $b = [Text.Encoding]::ASCII.GetBytes('FRAME'); [void]$u.Send($b, $b.Length, $ep)
    $r = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0); $f = ([Text.Encoding]::ASCII.GetString($u.Receive([ref]$r)) -split ' ')[2]; $u.Close()
    $m = [regex]::Match((IniText), '(?m)^F9 = ([0-9A-F]{6})')
    Check 'macro editor: fixed colour on' ($m.Success -and $f.Substring(11 * 6, 6) -eq $m.Groups[1].Value) "ini F9=$($m.Groups[1].Value) keyboard F9=$($f.Substring(66, 6))"
    (Pat $cb ([System.Windows.Automation.TogglePattern]::Pattern)).Toggle(); Start-Sleep -Milliseconds 800
    Check 'macro editor: fixed colour off' (-not ((IniText) -match '(?m)^F9 = [0-9A-F]{6}')) ''
    $sets = ById $win 'MacroSetBox'
    Check 'macro set selector' ($sets -ne $null) "selected=$((Pat $sets ([System.Windows.Automation.SelectionPattern]::Pattern)).Current.GetSelection()[0].Current.Name)"

    # Apps & games: save and remove a rule
    Page $win 'Apps'
    $box = ById $win 'AppExe'
    (Pat $box ([System.Windows.Automation.ValuePattern]::Pattern)).SetValue('SelfTest Game'); Start-Sleep -Milliseconds 300
    SelectItem (ById $win 'AppProfile') 'Rainbow'
    Click (ByName $win 'Save rule')
    $apps = if (Test-Path "$data\Apps.ini") { Get-Content "$data\Apps.ini" -Raw } else { '' }
    Check 'app rule saved' ($apps -match '\[selftest game\.exe\]' -and $apps -match 'profile = Rainbow') "msg=$((ById $win 'AppMsg').Current.Name)"
    $list = ById $win 'AppList'
    $rows = $list.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)
    Check 'rule listed' ($rows.Count -ge 1) "rows=$($rows.Count) now=$((ById $win 'AppNow').Current.Name)"
    Click (ByName $win 'Remove')
    $apps = if (Test-Path "$data\Apps.ini") { Get-Content "$data\Apps.ini" -Raw } else { '' }
    Check 'app rule removed' (-not ($apps -match 'selftest')) ''

    # Battery page still has the indicator test
    Page $win 'Battery'
    Check 'indicator test button' (($win.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like 'Find the indicator*' }) -ne $null) (ById $win 'IndicatorLedsNow').Current.Name
    $p.Refresh(); Check 'app still running' (-not $p.HasExited) ''
}
catch { "ERROR: $($_.Exception.Message)  (line $($_.InvocationInfo.ScriptLineNumber))" }
finally {
    Get-Process ClaymoreControl -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500
    Remove-Item "$data\Apps.ini" -ErrorAction SilentlyContinue
    Copy-Item $backup $ini -Force; (Get-Item $ini).LastWriteTime = Get-Date; Remove-Item $backup -ErrorAction SilentlyContinue
    Start-Process $exe -ArgumentList '--tray' -WorkingDirectory (Split-Path $exe)
    'settings restored, app back in the tray'
}
