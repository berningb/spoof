$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try { dotnet build src/App/App.csproj -c Release; if ($LASTEXITCODE -ne 0) { throw 'Build failed' } } finally { Pop-Location }
