# Builds everything into .\build (no extra tools needed: in-box .NET Framework csc + .NET 10 SDK).
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
New-Item -ItemType Directory -Force "$root\build" | Out-Null

Write-Host 'Bridge...'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /platform:x64 /target:winexe `
    /r:System.Windows.Forms.dll /out:"$root\build\ClaymoreBridge.exe" "$root\bridge\ClaymoreBridge.cs"
if ($LASTEXITCODE) { throw 'bridge build failed' }

if (Test-Path "$root\app\ClaymoreControl\ClaymoreControl.csproj") {
    Write-Host 'App...'
    # framework-dependent (uses the installed .NET 10 Desktop Runtime); no NuGet downloads needed
    Remove-Item "$root\build\app" -Recurse -Force -ErrorAction SilentlyContinue
    dotnet publish "$root\app\ClaymoreControl\ClaymoreControl.csproj" -c Release -o "$root\build\app" --nologo -v q
    if ($LASTEXITCODE) { throw 'app build failed' }
}
Write-Host "Built into $root\build"
