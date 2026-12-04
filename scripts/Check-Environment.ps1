$ErrorActionPreference = 'Stop'
[System.Environment]::OSVersion.VersionString
[System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture
foreach ($tool in @('dotnet','git')) {
  if (Get-Command $tool -ErrorAction SilentlyContinue) {
    if ($tool -eq 'dotnet') { dotnet --list-sdks } else { git --version }
  } else { Write-Warning "$tool not installed" }
}
