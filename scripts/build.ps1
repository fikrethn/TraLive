param([switch]$Installer)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $projectRoot
$dotnet = if (Test-Path '.tools/dotnet/dotnet.exe') { Join-Path $projectRoot '.tools/dotnet/dotnet.exe' } else { 'dotnet' }
if (!(Test-Path 'runtime/python/Lib/site-packages/ctranslate2')) { & "$PSScriptRoot/prepare-runtime.ps1" }
& $dotnet test TraLive.slnx -c Release
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
& $dotnet publish src/TraLive/TraLive.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false -p:DebugType=None -o artifacts/TraLive-win-x64
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
Copy-Item README.md artifacts/TraLive-win-x64/README.md -Force
if ($Installer) {
    $compiler = if (Test-Path '.tools/inno/ISCC.exe') { '.tools/inno/ISCC.exe' } else { (Get-Command ISCC.exe -ErrorAction Stop).Source }
    & $compiler installer/TraLive.iss
    if ($LASTEXITCODE -ne 0) { throw 'Installer build failed' }
}
