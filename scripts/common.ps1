$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$toolsPath = Join-Path $projectRoot '.tools'
$env:DOTNET_CLI_HOME = Join-Path $toolsPath 'dotnet-home'
$env:NUGET_PACKAGES = Join-Path $toolsPath 'nuget'
$env:NPM_CONFIG_CACHE = Join-Path $toolsPath 'npm-cache'
$env:DOTNET_NOLOGO = 'true'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = 'true'
$dotnetPath = Join-Path $toolsPath 'dotnet/dotnet.exe'
if (!(Test-Path -LiteralPath $dotnetPath)) {
    $dotnetCommand = Get-Command dotnet -ErrorAction SilentlyContinue
    if (!$dotnetCommand) { throw 'Install .NET 10 SDK or run scripts/bootstrap.ps1.' }
    $dotnetPath = $dotnetCommand.Source
}
$env:PATH = (Split-Path $dotnetPath -Parent) + [IO.Path]::PathSeparator + $env:PATH
$env:DOTNET_ROOT = Split-Path $dotnetPath -Parent
$nodePath = (Get-Command node -ErrorAction Stop).Source
$npmCli = Join-Path $toolsPath 'package/bin/npm-cli.js'

function Invoke-Npm {
    if (Test-Path -LiteralPath $npmCli) {
        & $nodePath $npmCli @args
    } else {
        & npm.cmd @args
    }
    if ($LASTEXITCODE -ne 0) { throw "npm failed ($LASTEXITCODE)." }
}

function Invoke-Dotnet {
    & $dotnetPath @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE)." }
}
