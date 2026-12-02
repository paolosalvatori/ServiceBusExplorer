[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $PayloadDirectory,
    [Parameter(Mandatory)][string] $OutputDirectory,
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $Publisher,
    [Parameter(Mandatory)][ValidatePattern('^[\w.-]+/[\w.-]+$')][string] $Repository
)
$ErrorActionPreference = 'Stop'

$numericVersion = & "$PSScriptRoot/../../GetNumberVersion.ps1" -Version $Version
if ($Version -cne $numericVersion -or ($Version.Split('.') | Where-Object { [decimal]$_ -gt 65535 })) {
    throw "Expected a stable release tag with three numbers in the range 0 to 65535, got '$Version'."
}
$payload = Get-Item -LiteralPath $PayloadDirectory
foreach ($file in 'ServiceBusExplorer.exe', 'ServiceBusExplorer.exe.config') {
    Get-Item -LiteralPath (Join-Path $payload.FullName $file) | Out-Null
}
$bin = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10/bin'
$sdk = Get-ChildItem $bin -Directory -Filter '10.*' |
    Where-Object { Test-Path (Join-Path $_.FullName 'x64/MakeAppx.exe') } |
    Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$sdk) { throw 'Install the Windows 10 or 11 SDK with the x64 MSIX packaging tools.' }

$output = New-Item -ItemType Directory -Force -Path $OutputDirectory
$packageName = "ServiceBusExplorer-$Version.msix"
$packagePath = Join-Path $output.FullName $packageName
$stage = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()))
try {
    Get-ChildItem -LiteralPath $payload.FullName -Force | Copy-Item -Destination $stage.FullName -Recurse
    Copy-Item -LiteralPath "$PSScriptRoot/Assets" -Destination $stage.FullName -Recurse
    [xml]$manifest = Get-Content -Raw -LiteralPath "$PSScriptRoot/AppxManifest.xml"
    $identity = $manifest.Package.Identity
    $identity.Publisher = $Publisher
    $identity.Version = "$Version.0"
    $manifest.Save((Join-Path $stage.FullName 'AppxManifest.xml'))
    & (Join-Path $sdk.FullName 'x64/MakeAppx.exe') pack /d $stage.FullName /p $packagePath /h SHA256 /o
    if ($LASTEXITCODE) { throw "MakeAppx failed with exit code $LASTEXITCODE." }

    [xml]$feed = Get-Content -Raw -LiteralPath "$PSScriptRoot/ServiceBusExplorer.appinstaller"
    $releases = "https://github.com/$Repository/releases"
    $feed.AppInstaller.Version = $identity.Version
    $feed.AppInstaller.Uri = "$releases/latest/download/ServiceBusExplorer.appinstaller"
    $main = $feed.AppInstaller.MainPackage
    $main.Name = $identity.Name
    $main.Publisher = $identity.Publisher
    $main.Version = $identity.Version
    $main.ProcessorArchitecture = $identity.ProcessorArchitecture
    $main.Uri = "$releases/download/$Version/$packageName"
    $feed.Save((Join-Path $output.FullName 'ServiceBusExplorer.appinstaller'))
} finally {
    # Only remove the unique staging directory created by this invocation.
    if ($stage.Parent.FullName -eq (Get-Item ([IO.Path]::GetTempPath())).FullName.TrimEnd('\')) {
        Remove-Item -Recurse -Force -LiteralPath $stage.FullName
    }
}
