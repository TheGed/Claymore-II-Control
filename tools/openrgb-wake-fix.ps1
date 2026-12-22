# OpenRGB wake fix (optional helper, not part of Claymore II Control).
# Problem: after sleep some motherboard lighting chips (seen on Gigabyte RGB Fusion 2 USB) fall back to their built-in
# rainbow and OpenRGB doesn't take them back. This asks the OpenRGB service to rescan devices (re-initialises them)
# and then re-applies a profile. Uses OpenRGB's local SDK server (127.0.0.1:6742); no admin rights.
#
#   powershell -ExecutionPolicy Bypass -File tools\openrgb-wake-fix.ps1 -Profile "PC Effects"
#   powershell -ExecutionPolicy Bypass -File tools\openrgb-wake-fix.ps1 -Install -Profile "PC Effects"   # run after every wake
#   powershell -ExecutionPolicy Bypass -File tools\openrgb-wake-fix.ps1 -Uninstall
param([string]$Profile = 'PC Effects', [int]$SettleSeconds = 3, [switch]$Install, [switch]$Uninstall)

$TaskName = 'OpenRGB wake fix'
if ($Uninstall) { Unregister-ScheduledTask -TaskName $TaskName -Confirm:$false -ErrorAction SilentlyContinue; "Removed task '$TaskName'."; return }
if ($Install) {
    # per-user task, triggered by Windows' "system resumed" event (Power-Troubleshooter, event 1); no admin
    $me   = "$env:USERDOMAIN\$env:USERNAME"
    $cls  = Get-CimClass -Namespace Root/Microsoft/Windows/TaskScheduler -ClassName MSFT_TaskEventTrigger
    $trig = New-CimInstance -CimClass $cls -ClientOnly
    $trig.Subscription = '<QueryList><Query Id="0" Path="System"><Select Path="System">*[System[Provider[@Name=''Microsoft-Windows-Power-Troubleshooter''] and EventID=1]]</Select></Query></QueryList>'
    $trig.Enabled = $true
    $act = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument "-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Profile `"$Profile`""
    Register-ScheduledTask -TaskName $TaskName -Force -Trigger $trig -Action $act `
        -Description "After waking: rescan OpenRGB devices and re-apply '$Profile'." `
        -Principal (New-ScheduledTaskPrincipal -UserId $me -LogonType Interactive -RunLevel Limited) `
        -Settings (New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 2)) | Out-Null
    "Installed task '$TaskName' (runs after every wake)."; return
}

function Send($s, [uint32]$dev, [uint32]$id, [byte[]]$data = @()) {
    $h = [byte[]]::new(16 + $data.Length)
    [Text.Encoding]::ASCII.GetBytes('ORGB').CopyTo($h, 0)
    [BitConverter]::GetBytes($dev).CopyTo($h, 4); [BitConverter]::GetBytes($id).CopyTo($h, 8)
    [BitConverter]::GetBytes([uint32]$data.Length).CopyTo($h, 12); $data.CopyTo($h, 16)
    $s.Write($h, 0, $h.Length)
}
function ReadAll($s, [int]$n) {
    $b = [byte[]]::new($n); $o = 0
    while ($o -lt $n) { $r = $s.Read($b, $o, $n - $o); if ($r -eq 0) { throw 'OpenRGB closed the connection' }; $o += $r }
    return , $b
}
function Wait($s, [uint32]$id) {
    while ($true) {
        $h = ReadAll $s 16
        $n = [BitConverter]::ToUInt32($h, 12); $b = ReadAll $s $n
        if ([BitConverter]::ToUInt32($h, 8) -eq $id) { return $b }
    }
}
function Connect {
    $c = [Net.Sockets.TcpClient]::new('127.0.0.1', 6742); $s = $c.GetStream(); $s.ReadTimeout = 10000
    Send $s 0 40 ([BitConverter]::GetBytes([uint32]6)); [void](Wait $s 40)
    Send $s 0 50 ([Text.Encoding]::ASCII.GetBytes("OpenRGB wake fix`0"))
    Send $s 0 52 ([BitConverter]::GetBytes([uint32](1 -bor 4 -bor 65536))); [void](Wait $s 53)   # RGB + profiles, local client
    return $c
}

$log = Join-Path $env:LOCALAPPDATA 'OpenRGB-wake-fix.log'
try {
    $t0 = Get-Date
    Start-Sleep $SettleSeconds
    $c = Connect; $s = $c.GetStream()
    Send $s 0 0; $before = [BitConverter]::ToUInt32((Wait $s 0), 0)                             # devices before
    Send $s 0 140                                                                              # rescan devices
    # wait until detection has finished: the device count drops during the rescan and comes back
    $deadline = (Get-Date).AddSeconds(20); $sawDrop = $false
    while ((Get-Date) -lt $deadline) {
        Start-Sleep -Milliseconds 500
        Send $s 0 0; $n = [BitConverter]::ToUInt32((Wait $s 0), 0)
        if ($n -lt $before) { $sawDrop = $true }
        if (($sawDrop -or ((Get-Date) - $t0).TotalSeconds -gt $SettleSeconds + 4) -and $n -ge $before) { break }
    }
    Start-Sleep -Milliseconds 500
    Send $s 0 152 ([Text.Encoding]::UTF8.GetBytes("$Profile`0")); Start-Sleep 1; $c.Dispose()
    Add-Content $log ("$(Get-Date -Format s) rescanned and re-applied '$Profile' in {0:0.0} s" -f ((Get-Date) - $t0).TotalSeconds)
} catch { Add-Content $log "$(Get-Date -Format s) failed: $($_.Exception.Message)" }
