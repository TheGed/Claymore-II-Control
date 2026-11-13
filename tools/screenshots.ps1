<#
  Takes README screenshots of the INSTALLED Claymore Control app: opens each page through UI Automation and
  captures the window (PrintWindow, works with the window behind others). Changes no settings.
      powershell -ExecutionPolicy Bypass -File tools/screenshots.ps1 [-Out docs\screenshots] [-Pages Home,Profiles/Wheel]  (Page/Tab picks an inner tab)
#>
param([string]$Out = "$PSScriptRoot\..\docs\screenshots",
      [string[]]$Pages = @('Home', 'Profiles/Lighting', 'Profiles/Wheel', 'Keys', 'Apps', 'Keyboard/Battery', 'Settings'))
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
$exe = "$env:LOCALAPPDATA\Programs\ClaymoreControl\ClaymoreControl.exe"
Get-Process ClaymoreControl -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 1
$p = Start-Process $exe -PassThru
try {
    $win = $null
    foreach ($n in 1..40) {
        Start-Sleep -Milliseconds 500; $p.Refresh()
        if ($p.MainWindowHandle -ne 0) { $win = $AE::FromHandle($p.MainWindowHandle); if ($win -and (ById $win 'Nav')) { break } }
    }
    if (-not $win) { throw 'app window not found' }
    $h = $p.MainWindowHandle
    [void][Shot]::ShowWindow($h, 9); Start-Sleep 2           # restored, live preview running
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
finally { Get-Process ClaymoreControl -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Process $exe -ArgumentList '--tray' }
