# v1.10 (D1): talk to the bridge over its named pipe (this Windows user only). Dot-source it:
#   . "$PSScriptRoot\bridge-pipe.ps1"
#   Ask-Bridge 'STATUS'                    # the user's own bridge
#   Ask-Bridge 'STATUS' -Sandbox 5580      # a --sandbox bridge started with CLAYMORE_PORT=5580
# One connection per request (like the old UDP port): the pushed "EVENT ..." lines are skipped, the first other line
# is the reply. Returns '' when the bridge isn't running or doesn't answer in time.

function Get-BridgePipeName([string]$Sandbox = '') {
    $sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    if ($Sandbox) { "ClaymoreIIControl-$sid-sandbox-$Sandbox" } else { "ClaymoreIIControl-$sid" }
}

function Ask-Bridge([string]$Msg, [string]$Sandbox = '', [int]$TimeoutMs = 3000) {
    $p = New-Object System.IO.Pipes.NamedPipeClientStream('.', (Get-BridgePipeName $Sandbox), [System.IO.Pipes.PipeDirection]::InOut)
    try {
        $p.Connect([Math]::Min($TimeoutMs, 1500))
        $enc = New-Object System.Text.UTF8Encoding($false)
        $w = New-Object System.IO.StreamWriter($p, $enc); $w.NewLine = "`n"; $w.AutoFlush = $true
        $r = New-Object System.IO.StreamReader($p, $enc)
        $w.WriteLine(($Msg -replace "[`r`n]", ' '))
        $until = [DateTime]::UtcNow.AddMilliseconds($TimeoutMs)
        while ([DateTime]::UtcNow -lt $until) {
            $t = $r.ReadLineAsync()
            if (-not $t.Wait([Math]::Max(1, ($until - [DateTime]::UtcNow).TotalMilliseconds))) { return '' }
            $line = $t.Result
            if ($null -eq $line) { return '' }
            if (-not $line.StartsWith('EVENT ')) { return $line }
        }
        ''
    } catch { '' } finally { $p.Dispose() }
}
