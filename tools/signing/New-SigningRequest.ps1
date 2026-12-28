# Collects the files that SignPath signs and returns their product version.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $PayloadDirectory,
    [Parameter(Mandatory)][string] $OutputDirectory,
    [Parameter(Mandatory)][string] $InstallerDirectory,
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $Repository,
    # Subject of the signing certificate. Leave it empty to skip the Windows installer.
    [string] $MsixPublisher
)
$ErrorActionPreference = 'Stop'

if (Test-Path -LiteralPath $OutputDirectory) { throw "'$OutputDirectory' already exists." }

# Only files built from this repository. The names must match .signpath/artifact-configurations/default.xml.
$exe = Get-Item -LiteralPath (Join-Path $PayloadDirectory 'ServiceBusExplorer.exe')
$libraries = @(Get-ChildItem -LiteralPath $PayloadDirectory -File -Filter 'ServiceBusExplorer.*.dll')
if (!$libraries) { throw "No Service Bus Explorer libraries found in '$PayloadDirectory'." }
$productVersion = $exe.VersionInfo.ProductVersion
foreach ($file in @($exe) + $libraries) {
    $info = $file.VersionInfo
    if ($info.ProductName -cne 'Service Bus Explorer' -or $info.FileVersion -cne $Version -or $info.ProductVersion -cne $productVersion) {
        throw "$($file.Name) has product '$($info.ProductName)', file version '$($info.FileVersion)' and product version '$($info.ProductVersion)'. Expected 'Service Bus Explorer', '$Version' and '$productVersion'."
    }
}

$app = New-Item -ItemType Directory -Path (Join-Path $OutputDirectory 'app')
@($exe) + $libraries | Copy-Item -Destination $app.FullName

if ($MsixPublisher) {
    & "$PSScriptRoot/../msix/New-Installer.ps1" -PayloadDirectory $PayloadDirectory -OutputDirectory $InstallerDirectory -Version $Version -Publisher $MsixPublisher -Repository $Repository | Out-Host
    $installer = New-Item -ItemType Directory -Path (Join-Path $OutputDirectory 'installer')
    Copy-Item -LiteralPath (Join-Path $InstallerDirectory "ServiceBusExplorer-$Version.msix") -Destination $installer.FullName
}

$productVersion
