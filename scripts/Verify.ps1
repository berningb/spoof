$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Check-Environment.ps1')
& (Join-Path $PSScriptRoot 'Build.ps1')
& (Join-Path $PSScriptRoot 'Test.ps1')
Write-Host 'Build and automated tests completed. Manual Windows UI checks remain.'
