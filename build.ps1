# Builds everything into .\build (in-box .NET Framework csc + .NET 10 SDK).
#   .\build.ps1            everyday build: the app uses the installed .NET 10 Desktop Runtime (no downloads)
#   .\build.ps1 -Release   self-contained app (runtime bundled, no prerequisites for users) + release zip in .\release
#                          (the first -Release build downloads the .NET runtime packs once from nuget.org)
param([switch]$Release)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
New-Item -ItemType Directory -Force "$root\build" | Out-Null

Write-Host 'Bridge...'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /platform:x64 /target:winexe `
    /r:System.Windows.Forms.dll /out:"$root\build\ClaymoreIIBridge.exe" "$root\bridge\ClaymoreIIBridge.cs"
if ($LASTEXITCODE) { throw 'bridge build failed' }
# renders every effect without a keyboard and compares basic expectations (no device, nothing is sent)
$check = Start-Process "$root\build\ClaymoreIIBridge.exe" -ArgumentList '--selfcheck', "`"$root\build\selfcheck.txt`"" -Wait -PassThru
if ($check.ExitCode) { throw "bridge self-check failed, see $root\build\selfcheck.txt" }

$proj = "$root\app\ClaymoreIIControl\ClaymoreIIControl.csproj"
Write-Host "App$(if ($Release) { ' (self-contained)' })..."
Remove-Item "$root\build\app" -Recurse -Force -ErrorAction SilentlyContinue
if ($Release) {
    dotnet publish $proj -c Release -r win-x64 --self-contained true --source https://api.nuget.org/v3/index.json `
        -o "$root\build\app" --nologo -v q
} else {
    dotnet publish $proj -c Release -o "$root\build\app" --nologo -v q
}
if ($LASTEXITCODE) { throw 'app build failed' }
Write-Host "Built into $root\build"
if (-not $Release) { return }

# release zip: Install.cmd / Uninstall.cmd at the top, the program in files\ (same layout the installer expects)
$ver = ([xml](Get-Content $proj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$ver = $ver -replace '\.0$', ''
$name = "ClaymoreIIControl-$ver"
$stage = "$root\release\$name"
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force "$stage\files" | Out-Null
Copy-Item "$root\build\ClaymoreIIBridge.exe" "$stage\files"
Copy-Item "$root\build\app" "$stage\files\app" -Recurse
Copy-Item "$root\install\install-simple.ps1" "$stage\files"
Copy-Item "$root\LICENSE" "$stage\LICENSE.txt"
Copy-Item "$root\README.md" "$stage\README.md"
Set-Content "$stage\Install.cmd" -Encoding Ascii -Value @(
    '@echo off', 'echo Installing Claymore II Control for this user (no admin rights needed)...',
    'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0files\install-simple.ps1" -OpenApp', 'pause')
Set-Content "$stage\Uninstall.cmd" -Encoding Ascii -Value @(
    '@echo off', 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0files\install-simple.ps1" -Uninstall', 'pause')
$zip = "$root\release\$name-win-x64.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive -Path $stage -DestinationPath $zip
Write-Host ("Release: {0} ({1:N0} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
