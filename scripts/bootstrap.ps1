# Downloads project-local tools; does not change system PATH or install system services.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$projectRoot = Split-Path $PSScriptRoot -Parent
$toolsPath = Join-Path $projectRoot '.tools'
New-Item -ItemType Directory -Force -Path $toolsPath | Out-Null
if (!(Get-Command node -ErrorAction SilentlyContinue)) { throw 'Install Node.js 24 and add it to PATH first.' }
if (!(Test-Path -LiteralPath (Join-Path $toolsPath 'dotnet/dotnet.exe'))) {
    $metadata = Invoke-RestMethod 'https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json'
    $sdk = $metadata.releases | ForEach-Object { $_.sdks } | Where-Object version -eq '10.0.402' | Select-Object -First 1
    if (!$sdk) { throw 'Pinned SDK 10.0.402 not found in official release metadata.' }
    $file = $sdk.files | Where-Object { $_.rid -eq 'win-x64' -and $_.name -like '*.zip' } | Select-Object -First 1
    $archive = Join-Path $toolsPath 'dotnet-sdk.zip'
    Invoke-WebRequest $file.url -OutFile $archive
    if ((Get-FileHash -LiteralPath $archive -Algorithm SHA512).Hash -ne $file.hash) { throw 'SDK SHA512 mismatch.' }
    Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $toolsPath 'dotnet') -Force
}
if (!(Test-Path -LiteralPath (Join-Path $toolsPath 'package/bin/npm-cli.js'))) {
    $npm = Invoke-RestMethod 'https://registry.npmjs.org/npm/12.2.0'
    $archive = Join-Path $toolsPath 'npm.tgz'
    Invoke-WebRequest $npm.dist.tarball -OutFile $archive
    $sha = [Security.Cryptography.SHA512]::Create()
    try { $integrity = 'sha512-' + [Convert]::ToBase64String($sha.ComputeHash([IO.File]::ReadAllBytes($archive))) } finally { $sha.Dispose() }
    if ($integrity -ne $npm.dist.integrity) { throw 'npm SHA512 mismatch.' }
    & tar -xzf $archive -C $toolsPath
    if ($LASTEXITCODE -ne 0) { throw 'Cannot extract npm archive.' }
}
. (Join-Path $PSScriptRoot 'common.ps1')
Push-Location $projectRoot
try {
    Invoke-Dotnet restore Coworking.sln
    Push-Location (Join-Path $projectRoot 'frontend')
    try { Invoke-Npm ci --no-audit --no-fund } finally { Pop-Location }
} finally { Pop-Location }
Write-Host 'Ready. Run ./scripts/run.ps1'
