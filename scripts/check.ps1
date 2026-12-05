. (Join-Path $PSScriptRoot 'common.ps1')
Push-Location $projectRoot
try {
    Invoke-Dotnet test Coworking.sln --no-restore
    Push-Location (Join-Path $projectRoot 'frontend')
    try { Invoke-Npm run build } finally { Pop-Location }
} finally { Pop-Location }
