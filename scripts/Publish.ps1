$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try { dotnet publish src/App/App.csproj -c Release -r win-x64 --self-contained false -o artifacts/app; if ($LASTEXITCODE -ne 0) { throw 'Publish failed' } } finally { Pop-Location }
