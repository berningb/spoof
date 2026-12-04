$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try { dotnet test tests/Core.Tests/Core.Tests.csproj -c Release; if ($LASTEXITCODE -ne 0) { throw 'Tests failed' } } finally { Pop-Location }
