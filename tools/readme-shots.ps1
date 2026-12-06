<#
  v2.0.0: README pictures without touching the screen. Copies your data folder (no logs) to %TEMP%, sets every preset
  in the copy to the rainbow effect, starts the sandbox bridge (simulated keyboard, no HID writes) and the app's own
  "--shots" mode (pages are rendered inside the app, not screen-captured), all on a second Windows desktop nobody
  looks at, so nothing pops up or takes the mouse / keyboard. Then copies the README pictures to docs\screenshots.
      powershell -ExecutionPolicy Bypass -File tools/readme-shots.ps1 [-Dir build] [-Keep]   (-Keep: leave every page picture in %TEMP%)
  Your own bridge and app keep running; nothing of yours is changed. (tools/screenshots.ps1 = window captures on
  your own desktop; PrintWindow gives an empty white window on a second desktop, so it can't be used there.)
#>
param([string]$Dir = "$PSScriptRoot\..\build", [string]$Effect = 'rainbow', [switch]$Keep)
$ErrorActionPreference = 'Stop'
$dir = (Resolve-Path $Dir).Path
$app = if (Test-Path "$dir\app\ClaymoreIIControl.exe") { "$dir\app\ClaymoreIIControl.exe" } else { "$dir\ClaymoreIIControl.exe" }
$out = "$env:TEMP\ClaymoreReadmeShots"; $data = "$env:TEMP\ClaymoreReadmeData-$PID"
# README file <- picture from --shots ("<theme>-<Page>-<tab>.png")
$pick = [ordered]@{ 'home.png' = 'Home'; 'lighting.png' = 'Lighting-effects'; 'lighting-overview.png' = 'Lighting-overview'
                    'macros.png' = 'Macros-keys'; 'device-battery.png' = 'Device-battery'; 'device-statistics.png' = 'Device-statistics' }

if (-not $env:CLAYMORE_SHOTS_DESKTOP) {
    # ---- outer run: start this script again on a desktop of its own and wait -----------------------------------------
    Add-Type @'
using System; using System.Runtime.InteropServices;
public static class ShotDesk {
    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern IntPtr CreateDesktop(string name, IntPtr dev, IntPtr dm, int flags, uint access, IntPtr sa);
    [DllImport("user32.dll")] public static extern bool CloseDesktop(IntPtr h);
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct SI { public int cb; public string r; public string desk; public string title; public int x, y, w, h, cx, cy, fill, flags; public short show, r2; public IntPtr r3, i, o, e; }
    [StructLayout(LayoutKind.Sequential)] public struct PI { public IntPtr hp, ht; public int pid, tid; }
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool CreateProcess(string app, string cmd, IntPtr pa, IntPtr ta, bool inh, uint flags, IntPtr env, string dir, ref SI si, out PI pi);
    [DllImport("kernel32.dll")] public static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] public static extern bool GetExitCodeProcess(IntPtr h, out uint c);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
}
'@
    $deskName = "ClaymoreShots-$PID"; $log = "$env:TEMP\$deskName.log"
    $desk = [ShotDesk]::CreateDesktop($deskName, [IntPtr]::Zero, [IntPtr]::Zero, 0, 0x10000000, [IntPtr]::Zero)
    if ($desk -eq [IntPtr]::Zero) { throw "CreateDesktop failed ($([Runtime.InteropServices.Marshal]::GetLastWin32Error()))" }
    $si = New-Object ShotDesk+SI; $si.cb = [Runtime.InteropServices.Marshal]::SizeOf($si); $si.desk = "WinSta0\$deskName"
    $pi = New-Object ShotDesk+PI; $shell = (Get-Process -Id $PID).Path
    $args2 = "-Dir '$dir' -Effect '$Effect'" + $(if ($Keep) { ' -Keep' } else { '' })
    $cmd = "`"$shell`" -NoProfile -ExecutionPolicy Bypass -Command `"& '$PSCommandPath' $args2 *> '$log'`""
    $env:CLAYMORE_SHOTS_DESKTOP = '1'
    try {
        # CREATE_NO_WINDOW; PowerShell turns $null into "", so the program and folder are given in full
        if (-not [ShotDesk]::CreateProcess($shell, $cmd, [IntPtr]::Zero, [IntPtr]::Zero, $false, 0x08000000, [IntPtr]::Zero, $PSScriptRoot, [ref]$si, [ref]$pi)) {
            throw "CreateProcess failed ($([Runtime.InteropServices.Marshal]::GetLastWin32Error()))" }
        "README pictures are taken on a desktop of their own ($deskName): keep using the PC as usual"
        [void][ShotDesk]::WaitForSingleObject($pi.hp, 300000); $code = 1; [void][ShotDesk]::GetExitCodeProcess($pi.hp, [ref]$code)
        if (Test-Path $log) { Get-Content $log }
        if ($code -ne 0) { exit 1 }
    } finally {
        Remove-Item Env:CLAYMORE_SHOTS_DESKTOP -ErrorAction SilentlyContinue
        if ($pi.hp -ne [IntPtr]::Zero) { [void][ShotDesk]::CloseHandle($pi.hp); [void][ShotDesk]::CloseHandle($pi.ht) }
        [void][ShotDesk]::CloseDesktop($desk); Remove-Item $log -ErrorAction SilentlyContinue
    }
    return
}

# ---- inner run (on the second desktop) ------------------------------------------------------------------------------
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item "$env:LOCALAPPDATA\ClaymoreIIControl" $data -Recurse
Get-ChildItem $data -Filter *.log -Recurse | Remove-Item -Force
if ($Effect) {
    foreach ($f in Get-ChildItem "$data\Profiles" -Filter 'preset-*.ini') {
        $t = [IO.File]::ReadAllText($f.FullName)
        $t = $t -replace '(?m)^base = .*$', 'base = effect' -replace '(?m)^name = (?!.*preset).*$', "name = $Effect"
        [IO.File]::WriteAllText($f.FullName, $t, (New-Object Text.UTF8Encoding($true)))
    }
}
$env:CLAYMORE_DATA = $data; $env:CLAYMORE_PORT = '5897'
$b = Start-Process "$dir\ClaymoreIIBridge.exe" -ArgumentList '--sandbox' -PassThru; Start-Sleep 3
try {
    $p = Start-Process $app -ArgumentList '--uitest', '--lang', 'en', '--shots', $out -PassThru
    if (-not $p.WaitForExit(240000)) { Stop-Process -Id $p.Id -Force; throw 'the app did not finish its pictures in 4 min' }
} finally {
    Stop-Process -Id $b.Id -Force -ErrorAction SilentlyContinue; Start-Sleep 1
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
}
$docs = "$PSScriptRoot\..\docs\screenshots"; $bad = 0
foreach ($k in $pick.Keys) {
    $src = Get-ChildItem $out -Filter "*-$($pick[$k]).png" | Select-Object -First 1
    if (-not $src) { "missing: $($pick[$k])"; $bad++; continue }
    Copy-Item $src.FullName (Join-Path $docs $k) -Force; "saved docs\screenshots\$k"
}
if ($Keep) { "every page picture: $out" } else { Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue }
if ($bad) { exit 1 }
