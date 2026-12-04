$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Check-Environment.ps1')
& (Join-Path $PSScriptRoot 'Build.ps1')
Push-Location (Join-Path $PSScriptRoot '..')
try {
  dotnet test HardwareIdentityLab.sln -c Release --no-build
  if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
} finally { Pop-Location }
Write-Host 'Build and automated tests completed. Manual Windows UI checks remain.'
