[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $PayloadDirectory,
    [Parameter(Mandatory)][string] $OutputDirectory,
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $Commit,
    [Parameter(Mandatory)][ValidateSet('net472', 'net11.0-windows')][string] $Target
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ReleaseAsset.ps1"
$asset = Get-ReleaseAsset -Version $Version -Commit $Commit -Target $Target
$payload = Get-Item -LiteralPath $PayloadDirectory
$exe = Get-Item -LiteralPath (Join-Path $payload.FullName 'ServiceBusExplorer.exe')
if ([version]$exe.VersionInfo.FileVersion -ne [version]$asset.FileVersion -and $exe.VersionInfo.FileVersion -ne "$($asset.FileVersion).0") {
    throw "Unexpected executable file version $($exe.VersionInfo.FileVersion)."
}
if ($Target -eq 'net472') {
    Get-Item -LiteralPath (Join-Path $payload.FullName 'ServiceBusExplorer.exe.config') | Out-Null
    if (Test-Path (Join-Path $payload.FullName 'ServiceBusExplorer.runtimeconfig.json')) { throw 'Mixed Framework and pilot payload.' }
} else {
    Get-Item -LiteralPath (Join-Path $payload.FullName 'ServiceBusExplorer.dll.config') | Out-Null
    Get-Item -LiteralPath (Join-Path $payload.FullName 'ServiceBusExplorer.runtimeconfig.json') | Out-Null
    if (Test-Path (Join-Path $payload.FullName 'coreclr.dll')) { throw 'Expected a framework-dependent pilot.' }
}
$destination = New-Item -ItemType Directory -Force -Path $OutputDirectory
$zip = Join-Path $destination.FullName $asset.FileName
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($payload.FullName, $zip)
(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash | Set-Content -Encoding ascii -LiteralPath "$zip.sha256"
Get-Item -LiteralPath $zip
