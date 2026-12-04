$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
  foreach ($project in @('tests/Core.Tests/Core.Tests.csproj', 'tests/Inventory.Tests/Inventory.Tests.csproj', 'tests/App.Tests/App.Tests.csproj')) {
    dotnet test $project -c Release
    if ($LASTEXITCODE -ne 0) { throw "Tests failed: $project" }
  }
} finally { Pop-Location }
