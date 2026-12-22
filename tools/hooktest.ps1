# v2.0.6: the key hook (bridge/Bridge.Hook.cs) with made-up key events; the sandbox bridge never runs it. No hook is
# installed and no keyboard is touched; the only keys really sent are F23 and F24. Windows PowerShell 5.1:
#   powershell -ExecutionPolicy Bypass -File tools\hooktest.ps1 <full path of build\ClaymoreIIBridge.exe>
param($exe)
$ErrorActionPreference='Stop'
$a=[Reflection.Assembly]::LoadFrom($exe); $T=$a.GetType('ClaymoreIIBridge'); $F=[Reflection.BindingFlags]'Static,NonPublic,Public,Instance'
function M($n){ $T.GetMethod($n,$F) }; function G($n){ $T.GetField($n,$F).GetValue($null) }; function S($n,$v){ $T.GetField($n,$F).SetValue($null,$v) }
$log="$env:TEMP\claymore-hooktest.log"; Remove-Item $log -EA 0; S 'logPath' $log
$ST=$a.GetType('ClaymoreIIBridge+Settings')
function NewCfg($keys,$hold,$hw){ $c=[Activator]::CreateInstance($ST,$true); $ST.GetField('MacrosEnabled',$F).SetValue($c,$true); $ST.GetField('RippleMode',$F).SetValue($c,'off'); $ST.GetField('Effect',$F).SetValue($c,'wave')
  foreach($k in $keys.Keys){ $ST.GetField('Keys',$F).GetValue($c)[$k]=$keys[$k] }; foreach($k in $hold.Keys){ $ST.GetField('Hold',$F).GetValue($c)[$k]=$hold[$k] }; foreach($k in $hw.Keys){ $ST.GetField('HwSlots',$F).GetValue($c)[$k]=[int]$hw[$k] }
  $ST.GetMethod('BuildSpecial',$F).Invoke($c,@()) | Out-Null; S 'cfg' $c; $c }
$p=[Runtime.InteropServices.Marshal]::AllocHGlobal(24); $h=M 'KeyHookBody'
function K($vk,$sc,$msg,$fl=0){ [Runtime.InteropServices.Marshal]::WriteInt32($p,0,$vk);[Runtime.InteropServices.Marshal]::WriteInt32($p,4,$sc);[Runtime.InteropServices.Marshal]::WriteInt32($p,8,$fl);[Runtime.InteropServices.Marshal]::WriteInt64($p,16,0)
  if (([IntPtr]$h.Invoke($null,@(0,[IntPtr]$msg,$p))) -eq [IntPtr]1) {'E'} else {'-'} }
$bad=0; function T($n,$got,$want){ $ok=$got -eq $want; if(-not $ok){$script:bad++}; "{0,-5}{1,-62} {2}" -f $(if($ok){'ok'}else{'BAD'}),$n,$got }
$D=0x100;$U=0x101
$W=0x57,0x11
[void](NewCfg @{} @{} @{})
T 'plain key: down, repeat, up pass' ((K @W $D)+(K @W $D)+(K @W $U)) '---'
[void](NewCfg @{W='disabled'} @{} @{})
T 'disabled key: down, repeat, up eaten' ((K @W $D)+(K @W $D)+(K @W $U)) 'EEE'
[void](NewCfg @{} @{} @{}); $x=K @W $D; [void](NewCfg @{W='disabled'} @{} @{})
T 'held, then disabled: repeat eaten, up passes' ($x+(K @W $D)+(K @W $U)) '-E-'
$x=K @W $D; [void](NewCfg @{} @{} @{})
T 'disabled press, then normal: up without down eaten' ($x+(K @W $U)) 'EE'
$c=NewCfg @{W='key:F24'} @{} @{}
$x=K @W $D; $n=(G 'sentDown').Count; $y=K @W $U
T 'remap to F24: eaten, held, let go' "$x$y $n $((G 'sentDown').Count)" 'EE 1 0'
[void](NewCfg @{W='combo'} @{} @{}); S 'macrosPausedUntil' ([DateTime]::UtcNow.AddSeconds(5)); $x=K @W $D; S 'macrosPausedUntil' ([DateTime]::MinValue)
T 'pressed while recording: up passes afterwards' ($x+(K @W $U)) '--'
$c=NewCfg @{} @{W='key:F23'} @{}; $ST.GetField('HoldMs',$F).SetValue($c,100)
$x=K @W $D; Start-Sleep -m 250; $r=K @W $D; $o=(K 0x43 0x2E $D)+(K 0x43 0x2E $U); $y=K @W $U
T 'hold F23: key eaten, C passes meanwhile' "$x$r$o$y $((G 'thHeld').Count)" 'EE--E 0'
$x=K @W $D; $o=(K 0x86 0x2E $D)
T 'other key decides the hold: its press resent, its up passes' ("$x$o"+(K 0x86 0x2E $U)+(K @W $U)) 'EE-E'
[void](NewCfg @{W='hw:key:F24'} @{} @{W=1}); S 'activeProfile' 1; $x=(K @W $D)+(K @W $U); S 'activeProfile' 2; $y=(K @W $D)+(K @W $U); S 'activeProfile' ([int]-1); $z=(K @W $D)+(K @W $U)
T 'hw: passes in its profile, runs in another, unknown passes' "$x $y $z" '-- EE --'
$c=NewCfg @{} @{} @{}; $ST.GetField('BlockAltTab',$F).SetValue($c,$true)
T 'Alt+Tab blocked: down, repeat eaten, up eaten' ((K 9 0xF 0x104 0x20)+(K 9 0xF 0x104 0x20)+(K 9 0xF 0x101)) 'EEE'
$x=K 9 0xF $D; T 'Tab held before Alt: up passes' ($x+(K 9 0xF 0x104 0x20)+(K 9 0xF $U)) '-E-'
[void](NewCfg @{} @{} @{}); $x=K 0xA1 0x36 $D 1
$sc=@(G 'held')[0]; T 'Right Shift is on the key table' "$sc $((M 'KeyIndex').Invoke($null,@([int]$sc)) -ge 0)" '54 True'; [void](K 0xA1 0x36 $U 1)
# stuck-key guard: lost up of F24
$F24=0x87,0x76
(M 'KeyStateReport').Invoke($null,@(1)); $x=K @F24 $D; Start-Sleep -m 80; (M 'KeyStateReport').Invoke($null,@(0)); Start-Sleep -m 350
T 'guard lets the key go' (G 'held').Count 0
$sw=[Diagnostics.Stopwatch]::StartNew(); $r=''; Start-Sleep -m 60; 1..10|%{ $r+=K @F24 $D; Start-Sleep -m 33 }; $sw.Stop()
T 'driver repeats after it are swallowed' $r 'EEEEEEEEEE'
$sw=[Diagnostics.Stopwatch]::StartNew(); [void](K @F24 $D); T 'a later repeat does not wait (<8 ms)' ($sw.ElapsedMilliseconds -lt 8) $true
T 'other keys pass meanwhile' ((K 0x43 0x2E $D)+(K 0x43 0x2E $U)) '--'
$x=K @F24 $U; (M 'KeyStateReport').Invoke($null,@(1)); T 'after its up a new press works' ((K @F24 $D)+(K @F24 $U)) '--'
"log:"; Get-Content $log -EA 0; "failed: $bad"; Remove-Item $log -EA 0
if ($bad) { exit 1 }
