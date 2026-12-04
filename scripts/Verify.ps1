$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Check-Environment.ps1')
& (Join-Path $PSScriptRoot 'Build.ps1')
Push-Location (Join-Path $PSScriptRoot '..')
try {
  foreach ($project in @('tests/Core.Tests/Core.Tests.csproj', 'tests/Inventory.Tests/Inventory.Tests.csproj', 'tests/App.Tests/App.Tests.csproj')) {
    dotnet test $project -c Release
    if ($LASTEXITCODE -ne 0) { throw "Tests failed: $project" }
  }
} finally { Pop-Location }
Write-Host 'Build and automated tests completed. Manual Windows UI checks remain.'
