param([string]$Destination = "$PSScriptRoot/../runtime/python")
$ErrorActionPreference = 'Stop'
$runtimeRoot = [IO.Path]::GetFullPath($Destination)
New-Item -ItemType Directory -Force -Path $runtimeRoot | Out-Null
$zipPath = Join-Path $runtimeRoot 'python.zip'
if (-not (Test-Path (Join-Path $runtimeRoot 'python.exe'))) {
    Invoke-WebRequest 'https://www.python.org/ftp/python/3.13.14/python-3.13.14-embed-amd64.zip' -OutFile $zipPath
    Expand-Archive -LiteralPath $zipPath -DestinationPath $runtimeRoot -Force
    $signature = Get-AuthenticodeSignature (Join-Path $runtimeRoot 'python.exe')
    if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notlike '*Python Software Foundation*') { throw 'Python signature verification failed' }
    Remove-Item -LiteralPath $zipPath
}
# A cross-platform wheel install into the embedded interpreter; no machine-wide Python changes.
python -m pip install --disable-pip-version-check --only-binary=:all: --python-version 3.13 --implementation cp --abi cp313 --platform win_amd64 --target "$runtimeRoot/Lib/site-packages" ctranslate2==4.8.2 sentencepiece==0.2.1 numpy==2.3.5 PyYAML==6.0.3 sacremoses==0.1.1 subword-nmt==0.3.8
if ($LASTEXITCODE -ne 0) { throw 'Runtime dependency installation failed' }
Copy-Item "$PSScriptRoot/../runtime/python313._pth" (Join-Path $runtimeRoot 'python313._pth') -Force
& (Join-Path $runtimeRoot 'python.exe') -c 'import ctranslate2, sentencepiece; print("Local translation runtime ready")'
if ($LASTEXITCODE -ne 0) { throw 'Runtime import failed' }
