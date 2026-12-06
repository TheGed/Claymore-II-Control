<#
  Takes README screenshots of the INSTALLED Claymore II Control app: opens each page through UI Automation and
  captures the window (PrintWindow, works with the window behind others). Changes no settings.
      powershell -ExecutionPolicy Bypass -File tools/screenshots.ps1 [-Out docs\screenshots] [-Pages Home,Profiles/Wheel]  (Page/Tab picks an inner tab)
  v1.24 -Sandbox: for README pictures while the keyboard sleeps. Copies your data folder (no logs) to %TEMP%, runs the
  sandbox bridge (simulated keyboard, no HID writes) + a test copy of the app (English) on that copy. Your own bridge
  and app keep running and nothing of yours is changed.
#>
param([string]$Out = "$PSScriptRoot\..\docs\screenshots",
      [string[]]$Pages = @('Home', 'Profiles', 'Lighting', 'Keys', 'Apps', 'Device', 'Settings'),
      [switch]$Sandbox,
      [string]$Effect = '',     # -Sandbox only: every preset in the copy shows this effect (e.g. rainbow, for README pictures)
      [string]$Style = '',      # -Sandbox only: keyboard style in the copy (3d | neon | glass | ink | minimal)
      [string]$Theme = '',      # -Sandbox only: window theme in the copy (windows | paper | mono | …)
      [string]$Dir = "$env:LOCALAPPDATA\Programs\ClaymoreIIControl")   # v2.0.0: another build, e.g. .\build
$ErrorActionPreference = 'Stop'
$Pages = $Pages -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ }    # "-Pages a,b" arrives as one string with -File
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class Shot {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int size);
    public struct RECT { public int L, T, R, B; }
}
'@
$AE = [System.Windows.Automation.AutomationElement]
function ById($root, $id) { $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::AutomationIdProperty, $id))) }
function Page($win, $contains) {
    $items = (ById $win 'Nav').FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.Condition]::TrueCondition)
    foreach ($i in $items) { if ($i.Current.Name -like "*$contains*") { $i.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 900; return $true } }
    $false
}
function Capture($h, $file) {
    $r = New-Object Shot+RECT; [void][Shot]::GetWindowRect($h, [ref]$r)
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp); $hdc = $g.GetHdc()
    [void][Shot]::PrintWindow($h, $hdc, 2); $g.ReleaseHdc($hdc); $g.Dispose()
    # crop the invisible resize border: DWM's visible frame vs. the window rectangle
    $f = New-Object Shot+RECT
    if ([Shot]::DwmGetWindowAttribute($h, 9, [ref]$f, 16) -eq 0) {
        $crop = New-Object System.Drawing.Rectangle ($f.L - $r.L), ($f.T - $r.T), ($f.R - $f.L), ($f.B - $f.T)
        $c = $bmp.Clone($crop, $bmp.PixelFormat); $bmp.Dispose(); $bmp = $c
    }
    $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}

New-Item -ItemType Directory -Force $Out | Out-Null
$dir = (Resolve-Path $Dir).Path; $exe = "$dir\ClaymoreIIControl.exe"
if (-not (Test-Path $exe)) { $exe = "$dir\app\ClaymoreIIControl.exe" }    # build.ps1 puts the app in build\app
if ($Sandbox) {
    $data = "$env:TEMP\ClaymoreShots-$PID"    # own folder per run: a left-over copy made Copy-Item nest the new one inside it
    Copy-Item "$env:LOCALAPPDATA\ClaymoreIIControl" $data -Recurse
    Get-ChildItem $data -Filter *.log -Recurse | Remove-Item -Force
    $aj = Join-Path $data "app.json"
    if (($Style -or $Theme) -and (Test-Path $aj)) {
        $t = [IO.File]::ReadAllText($aj)
        if ($Style) { $t = $t -replace '"KeyStyle":"[^"]*"', ('"KeyStyle":"' + $Style + '"') }
        if ($Theme) { $t = $t -replace '"Theme":"[^"]*"', ('"Theme":"' + $Theme + '"') }
        [IO.File]::WriteAllText($aj, $t)
    }
    if ($Effect) {
        foreach ($f in Get-ChildItem "$data\Profiles" -Filter 'preset-*.ini') {
            $t = [IO.File]::ReadAllText($f.FullName)
            $t = $t -replace '(?m)^base = .*$', 'base = effect' -replace '(?m)^name = (?!.*preset).*$', "name = $Effect"
            [IO.File]::WriteAllText($f.FullName, $t, (New-Object Text.UTF8Encoding($true)))
        }
    }
    $env:CLAYMORE_DATA = $data; $env:CLAYMORE_PORT = '5899'
    $b = Start-Process "$dir\ClaymoreIIBridge.exe" -ArgumentList '--sandbox' -PassThru; Start-Sleep 3
    $p = Start-Process $exe -ArgumentList '--uitest' -PassThru
} else {
    Get-Process ClaymoreIIControl -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1
    $p = Start-Process $exe -PassThru
}
try {
    $win = $null
    foreach ($n in 1..40) {
        Start-Sleep -Milliseconds 500; $p.Refresh()
        foreach ($w in $AE::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $p.Id)))) { if (ById $w 'Nav') { $win = $w; break } }
        if ($win) { break }
    }
    if (-not $win) { throw 'app window not found' }
    $h = [IntPtr]$win.Current.NativeWindowHandle
    if (-not $Sandbox) { [void][Shot]::ShowWindow($h, 9) }; Start-Sleep 4           # restored, live preview running
    foreach ($pg in $Pages) {
        $name, $tab = $pg -split '/', 2
        if (-not (Page $win $name)) { "page '$name' not found"; continue }
        if ($tab) {
            $ti = $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, (New-Object System.Windows.Automation.AndCondition(
                (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::TabItem)),
                (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $tab)))))
            if (-not $ti) { "tab '$tab' not found"; continue }
            $ti.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 900
        }
        $file = Join-Path $Out (($pg.ToLower() -replace '[^a-z0-9]+', '-') + '.png'); Capture $h $file; "saved $file"
    }
}
finally {
    if ($Sandbox) { Stop-Process -Id $p.Id, $b.Id -Force -ErrorAction SilentlyContinue; Remove-Item Env:CLAYMORE_DATA, Env:CLAYMORE_PORT; Start-Sleep 1; Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue }
    else { Get-Process ClaymoreIIControl -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Process $exe -ArgumentList '--tray' }
}
