<#
.SYNOPSIS
    v1.11: the app's --fitcheck for several languages and widths, in the sandbox (never the user's keyboard or data).
.DESCRIPTION
    Copies the user's data folder (or none: -Fresh) to %TEMP%, starts a sandbox bridge with this checkout's own id and
    runs build\app\ClaymoreIIControl.exe --uitest --lang <code> --fitcheck <file> <width> for every language and width.
    Prints the lines of each result that are not "fits" (wrapping texts, SCROLL lines) and the texts that had no
    translation (--langmissing). Results: %TEMP%\ClaymoreFit-<id>\<lang>-<width>.txt.
.EXAMPLE
    pwsh -File tools\fitcheck.ps1 -Lang es -Shots      (v1.12: pictures of every page in that language)
.EXAMPLE
    pwsh -File tools\fitcheck.ps1 -Lang en,de,tr,ru -Width 1300,1360
#>
param([string[]]$Lang = @('en'), [string[]]$Width = @('1300'), [switch]$Fresh, [switch]$Shots, [switch]$Here)   # v2.0.0: -Here = on your own desktop
$ErrorActionPreference = 'Stop'
$Lang = @($Lang | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$Width = @($Width | ForEach-Object { $_ -split ',' } | Where-Object { $_ })

if (-not $Here -and -not $env:CLAYMORE_FIT_DESKTOP) {
    # v2.0.0 (owner: "I don't want to see the tests"): run again on a Windows desktop of its own, like uitest.ps1
    Add-Type @'
using System; using System.Runtime.InteropServices;
public static class FitDesk {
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
    $deskName = "ClaymoreFit-$PID"; $log = "$env:TEMP\$deskName.log"
    $desk = [FitDesk]::CreateDesktop($deskName, [IntPtr]::Zero, [IntPtr]::Zero, 0, 0x10000000, [IntPtr]::Zero)
    if ($desk -eq [IntPtr]::Zero) { throw "CreateDesktop failed ($([Runtime.InteropServices.Marshal]::GetLastWin32Error()))" }
    $si = New-Object FitDesk+SI; $si.cb = [Runtime.InteropServices.Marshal]::SizeOf($si); $si.desk = "WinSta0\$deskName"
    $pi = New-Object FitDesk+PI; $shell = (Get-Process -Id $PID).Path
    $a2 = "-Lang $($Lang -join ',') -Width $($Width -join ',')" + $(if ($Fresh) { ' -Fresh' } else { '' }) + $(if ($Shots) { ' -Shots' } else { '' })
    $cmd = "`"$shell`" -NoProfile -ExecutionPolicy Bypass -Command `"& '$PSCommandPath' $a2 *> '$log'`""
    $env:CLAYMORE_FIT_DESKTOP = '1'
    try {
        if (-not [FitDesk]::CreateProcess($shell, $cmd, [IntPtr]::Zero, [IntPtr]::Zero, $false, 0x08000000, [IntPtr]::Zero, $PSScriptRoot, [ref]$si, [ref]$pi)) {
            throw "CreateProcess failed ($([Runtime.InteropServices.Marshal]::GetLastWin32Error()))" }
        "fit check runs on a desktop of its own ($deskName): keep using the PC as usual"
        [void][FitDesk]::WaitForSingleObject($pi.hp, 1800000); $code = 1; [void][FitDesk]::GetExitCodeProcess($pi.hp, [ref]$code)
        if (Test-Path $log) { Get-Content $log }
        if ($code -ne 0) { exit 1 }
    } finally {
        Remove-Item Env:CLAYMORE_FIT_DESKTOP -ErrorAction SilentlyContinue
        if ($pi.hp -ne [IntPtr]::Zero) { [void][FitDesk]::CloseHandle($pi.hp); [void][FitDesk]::CloseHandle($pi.ht) }
        [void][FitDesk]::CloseDesktop($desk); Remove-Item $log -ErrorAction SilentlyContinue
    }
    return
}
$Root = Split-Path $PSScriptRoot -Parent
$Dir = "$Root\build\app"
$port = 5600 + (($PSScriptRoot.ToLowerInvariant().ToCharArray() | ForEach-Object { [int]$_ } | Measure-Object -Sum).Sum % 300) + 1
$out = "$env:TEMP\ClaymoreFit-$port"; $data = "$out\data"
. "$PSScriptRoot\bridge-pipe.ps1"
Remove-Item $out -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $data | Out-Null
if (-not $Fresh) {
    Copy-Item "$env:LOCALAPPDATA\ClaymoreIIControl\*" $data -Recurse -Force -Exclude '*.log', 'battery-history.csv', 'Backups', 'drive-token.bin', 'focus-log.csv'
}
$env:CLAYMORE_DATA = $data; $env:CLAYMORE_PORT = "$port"
$bridge = Start-Process "$Dir\ClaymoreIIBridge.exe" -ArgumentList '--sandbox' -PassThru
try {
    $ok = $false
    foreach ($i in 1..40) { Start-Sleep -Milliseconds 250; if (Ask-Bridge 'STATUS' -Sandbox $port -TimeoutMs 500) { $ok = $true; break } }
    if (-not $ok) { throw "the sandbox bridge (id $port) didn't answer" }
    if ($Shots) {      # v1.12: page pictures per language instead (%TEMP%\ClaymoreFit-<id>\shots-<lang>)
        foreach ($l in $Lang) { $p = Start-Process "$Dir\ClaymoreIIControl.exe" -ArgumentList '--uitest', '--lang', $l, '--shots', "$out\shots-$l" -PassThru; [void]$p.WaitForExit(180000); "$l : $out\shots-$l" }
        $Lang = @()
    }
    foreach ($l in $Lang) {
        foreach ($w in $Width) {
            $file = "$out\$l-$w.txt"; $miss = "$out\$l-missing.txt"
            $p = Start-Process "$Dir\ClaymoreIIControl.exe" -ArgumentList '--uitest', '--lang', $l, '--langmissing', $miss, '--fitcheck', $file, ($w -split 'x')[0], $(if ($w -match 'x') { ($w -split 'x')[1] } else { '0' }) -PassThru
            if (-not $p.WaitForExit(120000)) { $p.Kill(); "$l $w : timed out" ; continue }
            $lines = @(if (Test-Path $file) { Get-Content $file } else { '(no result file)' })
            $bad = @($lines | Select-Object -Skip 1 | Where-Object { $_ -notmatch "`tMAP`t" })
            $maps = @($lines | Where-Object { $_ -match "`tMAP`t" }); if ($maps.Count) { "   map sizes:"; $maps | ForEach-Object { "     $_" } }      # line 1 = window size + widest extra; then one line per wrap / SCROLL
            "== $l at $w : $($lines[0]) : $($bad.Count) problem lines"
            $bad | Select-Object -First 40 | ForEach-Object { "   $_" }
        }
        if (Test-Path "$out\$l-missing.txt") { $m = @(Get-Content "$out\$l-missing.txt"); if ($l -ne 'en' -and $m.Count) { "   $($m.Count) texts without a translation: $out\$l-missing.txt" } }
    }
}
finally {
    Stop-Process -Id $bridge.Id -Force -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300; Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue    # v2.0.6: no copy of the user's settings stays in %TEMP%
    Remove-Item Env:CLAYMORE_DATA, Env:CLAYMORE_PORT -ErrorAction SilentlyContinue
}
