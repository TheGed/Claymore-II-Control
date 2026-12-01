<#
  v1.9.15 (review D7): sends every control command to a SANDBOX bridge (simulated keyboard, own data folder, own
  port; never the user's keyboard, settings or port) with empty, huge and wrong arguments, and fails when the bridge
  stops. Called by build.ps1 after the bridge self-check; can also be run alone: .\tools\fuzz-bridge.ps1 [-Bridge path]
  Exit code 0 = the bridge survived everything.
#>
param([string]$Bridge = "$PSScriptRoot\..\build\ClaymoreIIBridge.exe")
$ErrorActionPreference = 'Stop'
$data = Join-Path $env:TEMP "ClaymoreFuzz-$PID"; $port = 5581
New-Item -ItemType Directory -Force $data | Out-Null
$oldData = $env:CLAYMORE_DATA; $oldPort = $env:CLAYMORE_PORT
$env:CLAYMORE_DATA = $data; $env:CLAYMORE_PORT = "$port"
$p = $null
function Ask($msg) {
    $u = New-Object System.Net.Sockets.UdpClient(0); $u.Client.ReceiveTimeout = 700
    $ep = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, $port)
    $k = try { (Get-Content "$data\control.key" -Raw).Trim() } catch { '' }
    $b = [Text.Encoding]::ASCII.GetBytes($k + " " + $msg)
    try { [void]$u.Send($b, $b.Length, $ep) } catch { $u.Close(); return 'send failed' }
    $r = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
    try { [Text.Encoding]::ASCII.GetString($u.Receive([ref]$r)) } catch { 'no reply' } finally { $u.Close() }
}
try {
    $p = Start-Process $Bridge -ArgumentList '--sandbox' -PassThru
    for ($i = 0; $i -lt 50 -and -not (Test-Path "$data\control.key"); $i++) { Start-Sleep -Milliseconds 100 }
    $st = ''; for ($i = 0; $i -lt 30 -and $st -notlike 'STATUS*'; $i++) { $st = Ask 'STATUS' }
    if ($st -notlike 'STATUS*') { throw "the sandbox bridge didn't answer on port $port" }

    $long = 'x' * 900
    $bad = @('', 'x', '-1', '0', '999999999999', 'NaN', 'Infinity', '-Infinity', '1e308', '-1e308', '..\..\x', '\\host\share\x', 'a b c d e f g h i j', $long)
    $cmds = 'STATUS', 'FRAME', 'KEYS', 'LEARN ON', 'LEARN GET', 'LEARN OFF', 'LEARN', 'PAUSE', 'PAUSE 1', 'PAUSE 0', 'RELEASE', 'RELEASE 0',
            'FOCUS', 'FOCUS POLL', 'FOCUS SHOW', 'FOCUS OFF', 'FOCUS AWAKE', 'FLASH', 'FLASH OFF',
            'NOTIFY', 'NOTIFY SHOW', 'NOTIFY SHOW pulse', 'NOTIFY SHOW pulse FF0000 00FF00', 'NOTIFY REMIND', 'NOTIFY REMIND pulse FF0000 00FF00', 'NOTIFY REMIND OFF', 'NOTIFY OFF',
            'ONBOARD', 'ONBOARD SYNC', 'ONBOARD SWITCH', 'ONBOARD SHOW', 'IND', 'IND ROUND', 'IND SHOW', 'IND OFF', 'LAYERS',
            'HW', 'HW SET', 'HW CLEAR', 'PAIR', 'PAIR GET', 'PAIR START', 'PAIR CLEAR', 'PAIR UNPAIR',
            'PREVIEW', 'FRONT', 'POWERRAW', 'KBSLEEP', 'APP EXIT', 'UNKNOWN'
    $n = 0
    foreach ($c in $cmds) {
        foreach ($a in $bad) {
            [void](Ask ("$c $a").Trim()); $n++
            # number-taking commands: the bad value in every position
            if ($c -like 'NOTIFY SHOW*' -or $c -like 'NOTIFY REMIND*' -or $c -like 'FOCUS*' -or $c -like 'FLASH*') { [void](Ask "$c FF0000 00FF00 $a $a $a $a"); $n++ }
        }
        if ($p.HasExited) { throw "the bridge stopped after '$c' (exit code $($p.ExitCode)); see $data\ClaymoreIIBridge.log" }
    }
    [void](Ask 'NOTIFY SHOW pulse FF0000 00FF00 NaN NaN NaN'); [void](Ask 'NOTIFY REMIND pulse FF0000 00FF00 NaN NaN')
    Start-Sleep -Milliseconds 500
    if ($p.HasExited) { throw "the bridge stopped (exit code $($p.ExitCode)); see $data\ClaymoreIIBridge.log" }
    if ((Ask 'STATUS') -notlike 'STATUS*') { throw "the bridge stopped answering; see $data\ClaymoreIIBridge.log" }
    $errors = @(Select-String -Path "$data\ClaymoreIIBridge.log" -Pattern 'Control command failed' -ErrorAction SilentlyContinue).Count
    Write-Host "Bridge command check: $n bad requests, the bridge kept running ($errors caught errors)."
    $ok = $true
}
catch { Write-Host "Bridge command check FAILED: $($_.Exception.Message)"; $ok = $false }
finally {
    if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue; Start-Sleep -Milliseconds 300 }
    $env:CLAYMORE_DATA = $oldData; $env:CLAYMORE_PORT = $oldPort
    if ($ok) { Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue }
}
if (-not $ok) { exit 1 }
exit 0
