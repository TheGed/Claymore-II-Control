# Battery test helper (not part of the app): asks the bridge for its STATUS every minute and appends the battery
# level, charging flag and connection to battery-log.csv in the data folder. Nothing about keys is read or written.
#   powershell -File tools\battery-log.ps1            run until stopped (Ctrl+C, or stop the powershell process)
#   powershell -File tools\battery-log.ps1 -Minutes 2 another interval
# Use: charge on the cable, unplug, use the keyboard on the dongle as usual; the CSV shows how fast the level drops.
param([double]$Minutes = 1)
$data = if ($env:CLAYMORE_DATA) { $env:CLAYMORE_DATA } else { "$env:LOCALAPPDATA\ClaymoreIIControl" }
$csv = "$data\battery-log.csv"
if (-not (Test-Path $csv)) { 'time,battery,charging,connected,usb,saving,idle,raw11,mV_guess,raw' | Set-Content $csv }
$last = ''
while ($true) {
    $row = $null; $kv = $null
    try {
        $key = (Get-Content "$data\control.key" -Raw).Trim()
        $u = New-Object System.Net.Sockets.UdpClient; $u.Client.ReceiveTimeout = 1500; $u.Connect('127.0.0.1', 5570)
        $b = [Text.Encoding]::ASCII.GetBytes("$key STATUS"); [void]$u.Send($b, $b.Length)
        $ep = New-Object System.Net.IPEndPoint([Net.IPAddress]::Any, 0)
        $r = [Text.Encoding]::ASCII.GetString($u.Receive([ref]$ep)); $u.Close()
        $kv = @{}; foreach ($p in $r.Split(' ')) { $x = $p.Split('=', 2); if ($x.Count -eq 2) { $kv[$x[0]] = $x[1] } }
        $row = "$($kv.battery),$($kv.state),$($kv.connected),$($kv.usb),$($kv.saving),$($kv.idle)"
    } catch { $row = ',,bridge-not-answering,,,' }
    # v1.9.1 research: the raw 12 01 reply has 3 bytes after the low-battery level; [12..13] little-endian looks like
    # the battery voltage in mV (UNVERIFIED). Read with the read-only research probe when it is there.
    $extra = ',,'
    if ($kv -and $kv.mv -and $kv.mv -ne '-1') { $extra = ",$($kv.mv)," }   # v1.9.2 bridge: STATUS mv= (works on the dongle too)
    $probe = "$env:USERPROFILE\ClaymoreResearch\probe\Probe.exe"
    if ($extra -eq ',,' -and (Test-Path $probe)) {
        try {
            $line = (& $probe 12 01 2>$null | Select-String '\[12 01\]' | Select-Object -First 1).Line
            $hex = ($line -split '>\s*')[1].Trim().Split(' ')
            if ($hex.Count -ge 14) { $extra = "$([Convert]::ToInt32($hex[11],16)),$([Convert]::ToInt32($hex[13]+$hex[12],16)),$($hex -join ' ')" }
        } catch { }
    }
    $row += ",$extra"
    Add-Content $csv "$(Get-Date -Format 'yyyy-MM-dd HH:mm:ss'),$row"
    Start-Sleep -Seconds ([int]($Minutes * 60))
}
