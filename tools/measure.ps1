<#
  v1.9.10 performance numbers (for the clean-up: measure before and after). Nothing on the screen, your keyboard and
  settings untouched: it uses the sandbox bridge + a --uitest copy of the app on a temp data folder, and only reads the
  CPU / memory of your own running bridge and tray app.
      powershell -ExecutionPolicy Bypass -File tools/measure.ps1 [-Dir folder] [-Seconds 20]
#>
param([string]$Dir = "$env:LOCALAPPDATA\Programs\ClaymoreIIControl", [int]$Seconds = 20)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$AE = [System.Windows.Automation.AutomationElement]
$exe = "$Dir\ClaymoreIIControl.exe"; $bridgeExe = "$Dir\ClaymoreIIBridge.exe"
if (-not (Test-Path $bridgeExe)) { $bridgeExe = "$Dir\..\ClaymoreIIBridge.exe" }
$data = "$env:TEMP\ClaymoreMeasure"; $port = 5581
function Cpu($p, $s) { $p.Refresh(); $a = $p.TotalProcessorTime; Start-Sleep $s; $p.Refresh(); '{0:0.00} %' -f (($p.TotalProcessorTime - $a).TotalMilliseconds / ($s * 10) / [Environment]::ProcessorCount) }
function MB($p) { $p.Refresh(); '{0:0.0} MB ws / {1:0.0} MB private' -f ($p.WorkingSet64 / 1MB), ($p.PrivateMemorySize64 / 1MB) }
function Ask($msg) {
    $u = New-Object System.Net.Sockets.UdpClient(0); $u.Client.ReceiveTimeout = 1500
    $b = [Text.Encoding]::ASCII.GetBytes((Get-Content "$data\control.key" -Raw).Trim() + " " + $msg)
    [void]$u.Send($b, $b.Length, (New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Loopback, $port)))
    $r = New-Object System.Net.IPEndPoint([System.Net.IPAddress]::Any, 0)
    try { [Text.Encoding]::ASCII.GetString($u.Receive([ref]$r)) } catch { 'no reply' } finally { $u.Close() }
}
"cores: $([Environment]::ProcessorCount)"
# your own running copies (read only)
$rb = Get-Process ClaymoreIIBridge -ErrorAction SilentlyContinue | Where-Object { (Get-CimInstance Win32_Process -Filter "ProcessId=$($_.Id)").CommandLine -notmatch 'sandbox' } | Select-Object -First 1
if ($rb) { "your bridge:      cpu $(Cpu $rb $Seconds)  $(MB $rb)  (with your current lighting)" }
$ra = Get-Process ClaymoreIIControl -ErrorAction SilentlyContinue | Where-Object { (Get-CimInstance Win32_Process -Filter "ProcessId=$($_.Id)").CommandLine -match '--tray' } | Select-Object -First 1
if ($ra) { "your app (tray):  cpu $(Cpu $ra 5)  $(MB $ra)" }

Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue; New-Item -ItemType Directory $data -Force | Out-Null
$env:CLAYMORE_DATA = $data; $env:CLAYMORE_PORT = "$port"
$b = $null; $a = $null
try {
    $b = Start-Process $bridgeExe -ArgumentList '--sandbox' -PassThru
    foreach ($i in 1..50) { Start-Sleep -Milliseconds 200; if ((Test-Path "$data\control.key") -and (Ask 'STATUS') -match 'connected=1') { break } }
    function Look($fx) {
        $t = "[keyboard]`r`nbase = $(if ($fx -eq 'static') { 'static' } else { 'effect' })`r`n[effect]`r`nname = $fx`r`nfps = 30`r`n"
        for ($i = 0; $i -lt 30; $i++) { try { [IO.File]::WriteAllText("$data\ClaymoreIIBridge.ini", $t); break } catch { Start-Sleep -Milliseconds 100 } }
        Start-Sleep 2
    }
    foreach ($fx in 'static', 'wave', 'fire') { Look $fx; "sandbox bridge, $($fx.PadRight(6)): cpu $(Cpu $b $Seconds)  $(MB $b)" }
    Look 'static' 
    # app start: until the window is there and the first status arrived
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $a = Start-Process $exe -ArgumentList '--uitest' -PassThru
    $win = $null
    while (-not $win -and $sw.ElapsedMilliseconds -lt 20000) {
        Start-Sleep -Milliseconds 50
        foreach ($w in $AE::RootElement.FindAll('Children', (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $a.Id)))) { $win = $w }
    }
    "app start (window there): $($sw.ElapsedMilliseconds) ms"
    Start-Sleep 12
    "app, window open on Home, still lighting:  cpu $(Cpu $a 10)  $(MB $a)"
    Look 'wave'
    "app, window open on Home, moving lighting: cpu $(Cpu $a 10)  $(MB $a)"
}
finally {
    foreach ($p in $a, $b) { if ($p) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue } }
    Remove-Item Env:CLAYMORE_DATA, Env:CLAYMORE_PORT -ErrorAction SilentlyContinue
    Start-Sleep -Milliseconds 300; Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
}
