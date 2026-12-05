param([switch]$SkipBuild)
. (Join-Path $PSScriptRoot 'common.ps1')
Push-Location $projectRoot
try {
    if (!$SkipBuild) {
        Push-Location (Join-Path $projectRoot 'frontend')
        try { Invoke-Npm run build } finally { Pop-Location }
        $staticRoot = Join-Path $projectRoot 'backend/wwwroot'
        New-Item -ItemType Directory -Force -Path $staticRoot | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $projectRoot 'frontend/dist') | Copy-Item -Destination $staticRoot -Recurse -Force
        Invoke-Dotnet build backend/Coworking.Api.csproj -c Release --no-restore
    }
    # Local demonstration only: Development applies migrations and demo spaces.
    $env:ASPNETCORE_ENVIRONMENT = 'Development'
    Invoke-Dotnet run --project backend/Coworking.Api.csproj --no-launch-profile --no-build -c Release --urls http://127.0.0.1:5080
} finally { Pop-Location }
