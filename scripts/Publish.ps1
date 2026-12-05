$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
Set-Location $root
[xml]$buildProps = Get-Content (Join-Path $root 'Directory.Build.props')
$version = [string]$buildProps.Project.PropertyGroup.Version
if ([string]::IsNullOrWhiteSpace($version)) { throw 'Directory.Build.props does not set Version.' }
$rid = 'win-x64'
$publishRoot = Join-Path $root 'artifacts\publish'
$releaseRoot = Join-Path $root 'artifacts\release'
if (Test-Path $publishRoot) { Remove-Item $publishRoot -Recurse -Force }
New-Item -ItemType Directory -Force -Path $releaseRoot | Out-Null

function Publish-Variant([string]$Name, [bool]$SelfContained) {
  $output = Join-Path $publishRoot $Name
  $flag = if ($SelfContained) { 'true' } else { 'false' }
  dotnet publish src/App/App.csproj -c Release -r $rid --self-contained $flag -p:PublishTrimmed=false -p:DebugType=none -p:DebugSymbols=false -o $output
  if ($LASTEXITCODE -ne 0) { throw "Publish failed: $Name" }
  dotnet publish src/TestClient/TestClient.csproj -c Release -r $rid --self-contained $flag -p:PublishTrimmed=false -p:DebugType=none -p:DebugSymbols=false -o $output
  if ($LASTEXITCODE -ne 0) { throw "Test client publish failed: $Name" }
  $runtimeLine = if ($SelfContained) {
    'This package includes the .NET runtime required by the win-x64 build.'
  } else {
    'This package requires the .NET 10 Windows Desktop Runtime for win-x64.'
  }
  Copy-Item (Join-Path $root 'docs\USER-GUIDE.md') (Join-Path $output 'USER-GUIDE.md')
  Copy-Item (Join-Path $root 'docs\THIRD-PARTY-NOTICES.md') (Join-Path $output 'THIRD-PARTY-NOTICES.md')
  if ($SelfContained) {
    Copy-Item 'C:\Program Files\dotnet\LICENSE.txt' (Join-Path $output 'dotnet-library-license.txt')
    $desktopLicense = Get-ChildItem 'C:\Program Files\dotnet\sdk' -Recurse -Filter 'LICENSE.TXT' |
      Where-Object { $_.Directory.Name -eq 'Microsoft.NET.Sdk.WindowsDesktop' } |
      Select-Object -First 1
    if (-not $desktopLicense) { throw 'Windows Desktop SDK license was not found.' }
    Copy-Item $desktopLicense.FullName (Join-Path $output 'windowsdesktop-license.txt')
  }
  @(
    "Hardware Identity Lab $version",
    "Windows $rid, $Name.",
    'The window executable is App.exe. The cooperating console executable is HardwareIdentityLab.TestClient.exe. Neither file is digitally signed. Windows SmartScreen does not treat these files as signed or as a known publisher.',
    $runtimeLine,
    'Normal operation does not require administrator privileges. Unzip the package into a folder the user can write, then start App.exe.',
    'The application serves a synthetic profile only to a cooperating client after the operator starts the local endpoint. It does not intercept arbitrary Windows hardware queries and it does not modify system identifiers.',
    'Read USER-GUIDE.md for installation, inventory, profiles, the endpoint, the test client, exit codes, troubleshooting, and removal. Read THIRD-PARTY-NOTICES.md for dependency licenses. No project license is selected.',
    'The SHA-256 checksum of this zip is the matching line in SHA256SUMS.txt, which is written next to the zip and is not inside it.'
  ) | Set-Content -Path (Join-Path $output 'PACKAGE.txt') -Encoding utf8
  $zip = Join-Path $releaseRoot "HardwareIdentityLab-$version-$rid-$Name.zip"
  if (Test-Path $zip) { Remove-Item $zip -Force }
  [System.IO.Compression.ZipFile]::CreateFromDirectory($output, $zip)
  $exe = Get-Item (Join-Path $output 'App.exe')
  $client = Get-Item (Join-Path $output 'HardwareIdentityLab.TestClient.exe')
  $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe.FullName)
  $clientInfo = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($client.FullName)
  if ($info.ProductVersion -ne $version -or $clientInfo.ProductVersion -ne $version) {
    throw "Product version mismatch. App=$($info.ProductVersion) TestClient=$($clientInfo.ProductVersion) expected=$version"
  }
  if ($info.FileVersion -ne $clientInfo.FileVersion) {
    throw "File version mismatch. App=$($info.FileVersion) TestClient=$($clientInfo.FileVersion)"
  }
  $signature = Get-AuthenticodeSignature $exe.FullName
  $clientSignature = Get-AuthenticodeSignature $client.FullName
  [pscustomobject]@{
    Name = $Name
    Zip = $zip
    ZipBytes = (Get-Item $zip).Length
    FolderBytes = (Get-ChildItem $output -Recurse -File | Measure-Object Length -Sum).Sum
    ProductVersion = $info.ProductVersion
    FileVersion = $info.FileVersion
    ClientProductVersion = $clientInfo.ProductVersion
    Signature = $signature.Status.ToString()
    ClientSignature = $clientSignature.Status.ToString()
  }
}

$results = @(
  (Publish-Variant 'framework-dependent' $false),
  (Publish-Variant 'self-contained' $true)
)
$lines = foreach ($result in $results) {
  $hash = (Get-FileHash -Algorithm SHA256 $result.Zip).Hash.ToLowerInvariant()
  '{0}  {1}' -f $hash, (Split-Path $result.Zip -Leaf)
}
Set-Content -Path (Join-Path $releaseRoot 'SHA256SUMS.txt') -Value $lines -Encoding ascii
$results | ForEach-Object {
  Write-Output ("{0} zip={1} folder={2} product={3} file={4} clientProduct={5} signature={6} clientSignature={7}" -f $_.Name, $_.ZipBytes, $_.FolderBytes, $_.ProductVersion, $_.FileVersion, $_.ClientProductVersion, $_.Signature, $_.ClientSignature)
}
Get-Content (Join-Path $releaseRoot 'SHA256SUMS.txt')
