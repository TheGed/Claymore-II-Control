# Builds everything into .\build (in-box .NET Framework csc + .NET 10 SDK).
#   .\build.ps1            everyday build: the app uses the installed .NET 10 Desktop Runtime (no downloads)
#   .\build.ps1 -Release   self-contained app (runtime bundled, no prerequisites for users), then in .\release the
#                          installer (ClaymoreIIControl-<ver>-Setup.exe, needs Inno Setup 6.7+) and the portable zip
#                          (the first -Release build downloads the .NET runtime packs once from nuget.org)
param([switch]$Release)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
New-Item -ItemType Directory -Force "$root\build" | Out-Null

$proj = "$root\app\ClaymoreIIControl\ClaymoreIIControl.csproj"
# v1.20 (review PUB-3): one version for the app, the bridge and the Setup. The csproj <Version> is the source; the
# bridge's VERSION constant must agree, and the bridge gets its file details (product, company, version) from it.
$verFull = ([xml](Get-Content $proj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$bridgeVer = [regex]::Match((Get-Content "$root\bridge\ClaymoreIIBridge.cs" -Raw), 'const string VERSION = "([^"]+)"').Groups[1].Value
if ($bridgeVer -ne $verFull) { throw "version mismatch: csproj $verFull, bridge/ClaymoreIIBridge.cs VERSION $bridgeVer" }
# v1.24.1: v1.24 was released from a git worktree without the git-ignored Google client file, so Drive backup said
# "Not set up in this copy of the app". A release never builds without it (CI writes it from the repo secrets).
if ($Release -and -not (Test-Path "$root\app\ClaymoreIIControl\Services\DriveClient.local.cs")) {
    throw 'app\ClaymoreIIControl\Services\DriveClient.local.cs is missing (Google client, git-ignored): copy it from the main checkout before a release build'
}
Set-Content "$root\build\BridgeInfo.cs" -Encoding UTF8 -Value @(
    'using System.Reflection;',
    '[assembly: AssemblyTitle("Claymore II Control keyboard bridge")]',
    '[assembly: AssemblyProduct("Claymore II Control")]',
    '[assembly: AssemblyCompany("Claymore II Control")]',
    '[assembly: AssemblyCopyright("MIT licence")]',
    "[assembly: AssemblyVersion(`"$verFull.0`")]",
    "[assembly: AssemblyFileVersion(`"$verFull.0`")]",
    "[assembly: AssemblyInformationalVersion(`"$verFull`")]")

Write-Host 'Bridge...'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /platform:x64 /target:winexe `
    /r:System.Windows.Forms.dll /r:System.Management.dll /out:"$root\build\ClaymoreIIBridge.exe" "$root\bridge\*.cs" "$root\build\BridgeInfo.cs"
if ($LASTEXITCODE) { throw 'bridge build failed' }
# renders every effect without a keyboard and compares basic expectations (no device, nothing is sent)
$check = Start-Process "$root\build\ClaymoreIIBridge.exe" -ArgumentList '--selfcheck', "`"$root\build\selfcheck.txt`"" -Wait -PassThru
if ($check.ExitCode) { throw "bridge self-check failed, see $root\build\selfcheck.txt" }
# v1.9.15 (review D7): every control command with empty / huge / wrong arguments to a sandbox bridge; it must keep running
& "$root\tools\fuzz-bridge.ps1" -Bridge "$root\build\ClaymoreIIBridge.exe"
if ($LASTEXITCODE) { throw 'bridge command check failed' }

Write-Host "App$(if ($Release) { ' (self-contained)' })..."
Remove-Item "$root\build\app" -Recurse -Force -ErrorAction SilentlyContinue
if ($Release) {
    dotnet publish $proj -c Release -r win-x64 --self-contained true --source https://api.nuget.org/v3/index.json `
        -o "$root\build\app" --nologo -v q
} else {
    dotnet publish $proj -c Release -o "$root\build\app" --nologo -v q
}
if ($LASTEXITCODE) { throw 'app build failed' }
# v1.9.15 (review S12): the bridge next to the app, as in every install (the app no longer looks one folder up)
Copy-Item "$root\build\ClaymoreIIBridge.exe" "$root\build\app" -Force
Write-Host "Built into $root\build"
if (-not $Release) { return }

# release: the installer (Inno Setup, install\ClaymoreIIControl.iss) and the portable zip
$ver = $verFull -replace '\.0$', ''
New-Item -ItemType Directory -Force "$root\release" | Out-Null

# 1) installer: needs Inno Setup 6.7+ (per-user: winget install JRSoftware.InnoSetup --scope user)
$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
        Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found (winget install JRSoftware.InnoSetup --scope user)' }
& $iscc /Q "/DAppVer=$verFull" "/DShortVer=$ver" "$root\install\ClaymoreIIControl.iss"
if ($LASTEXITCODE) { throw 'installer build failed' }
$setup = "$root\release\ClaymoreIIControl-$ver-Setup.exe"
# v1.9.5: the app's updater only runs a Setup whose SHA-256 is in SHA256SUMS.txt (written after the zip, below)

# 2) portable zip: unzip anywhere and run; Portable.txt makes the bridge and the app keep everything in .\Data
$name = "ClaymoreIIControl-$ver-Portable"
$stage = "$root\release\$name"
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item "$root\build\ClaymoreIIBridge.exe" $stage
Copy-Item "$root\build\app\*" $stage -Recurse
Copy-Item "$root\LICENSE" "$stage\LICENSE.txt"
Copy-Item "$root\THIRD-PARTY-NOTICES.md" "$stage\THIRD-PARTY-NOTICES.txt"     # v1.20 (review PUB-10)
Set-Content "$stage\Portable.txt" -Encoding UTF8 -Value @(
    'Claymore II Control - portable copy',
    '',
    'Run ClaymoreIIControl.exe. Nothing is installed: settings, profiles, looks and macros are kept in the Data folder',
    'next to this file, so you can move or copy the whole folder. The app starts the keyboard driver',
    '(ClaymoreIIBridge.exe) when it is not running. Settings > Start with Windows makes it start at sign-in',
    '(a per-user sign-in task that points at this folder - turn it off again before you delete the folder).',
    '',
    'Delete this Portable.txt and the copy uses %LOCALAPPDATA%\ClaymoreIIControl like an installed one.',
    '',
    'Unzip it inside your own user folder (for example Documents or Downloads). In a folder such as C:\Tools or on a',
    'second drive, other Windows accounts of this PC may be able to change the files, and the macros in the Data folder',
    'run as you.')
$zip = "$root\release\$name.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive -Path $stage -DestinationPath $zip
Remove-Item $stage -Recurse -Force
# v1.9.5: checksums for the app's updater (attach SHA256SUMS.txt to every GitHub release)
$sums = "$root\release\SHA256SUMS.txt"
# v2.0.1: LF line ends, so `sha256sum -c SHA256SUMS.txt` works on Linux too (CRLF left a CR on each file name)
$lines = @($setup, $zip | ForEach-Object { "{0}  {1}" -f (Get-FileHash $_ -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path $_ -Leaf) })
[IO.File]::WriteAllText($sums, ($lines -join "`n") + "`n", [Text.Encoding]::ASCII)
foreach ($f in $setup, $zip) { Write-Host ("Release: {0} ({1:N0} MB)" -f $f, ((Get-Item $f).Length / 1MB)) }
