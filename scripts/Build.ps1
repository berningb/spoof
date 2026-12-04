$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
  dotnet build HardwareIdentityLab.sln -c Release
  if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
} finally { Pop-Location }
