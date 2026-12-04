$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
Set-Location $root
$version = '1.0.0-rc.1'
$rid = 'win-x64'
$publishRoot = Join-Path $root 'artifacts\publish'
$releaseRoot = Join-Path $root 'artifacts\release'
if (Test-Path $publishRoot) { Remove-Item $publishRoot -Recurse -Force }
New-Item -ItemType Directory -Force -Path $releaseRoot | Out-Null

function Publish-Variant([string]$Name, [bool]$SelfContained) {
  $output = Join-Path $publishRoot $Name
  $flag = if ($SelfContained) { 'true' } else { 'false' }
  dotnet publish src/App/App.csproj -c Release -r $rid --self-contained $flag -p:PublishTrimmed=false -o $output
  if ($LASTEXITCODE -ne 0) { throw "Publish failed: $Name" }
  $runtimeLine = if ($SelfContained) {
    'This package includes the .NET runtime required by the win-x64 build.'
  } else {
    'This package requires the .NET 10 Windows Desktop Runtime for win-x64.'
  }
  @(
    "Hardware Identity Lab $version",
    "Windows $rid, $Name.",
    'The executable is App.exe. It is not digitally signed.',
    $runtimeLine,
    'Inventory is read-only. Synthetic profiles are used only by the in-process cooperating test client.'
  ) | Set-Content -Path (Join-Path $output 'PACKAGE.txt') -Encoding utf8
  $zip = Join-Path $releaseRoot "HardwareIdentityLab-$version-$rid-$Name.zip"
  if (Test-Path $zip) { Remove-Item $zip -Force }
  [System.IO.Compression.ZipFile]::CreateFromDirectory($output, $zip)
  $exe = Get-Item (Join-Path $output 'App.exe')
  $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($exe.FullName)
  $signature = Get-AuthenticodeSignature $exe.FullName
  [pscustomobject]@{
    Name = $Name
    Zip = $zip
    ZipBytes = (Get-Item $zip).Length
    FolderBytes = (Get-ChildItem $output -Recurse -File | Measure-Object Length -Sum).Sum
    ProductVersion = $info.ProductVersion
    Signature = $signature.Status.ToString()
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
  Write-Output ("{0} zip={1} folder={2} version={3} signature={4}" -f $_.Name, $_.ZipBytes, $_.FolderBytes, $_.ProductVersion, $_.Signature)
}
Get-Content (Join-Path $releaseRoot 'SHA256SUMS.txt')
