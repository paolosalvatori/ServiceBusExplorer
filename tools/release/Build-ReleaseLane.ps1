[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('net472', 'net11.0-windows')][string] $Target,
    [Parameter(Mandatory)][string] $Commit,
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $OutputDirectory
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ReleaseAsset.ps1"
$asset = Get-ReleaseAsset -Version $Version -Commit $Commit -Target $Target
if ((git rev-parse HEAD) -ne $Commit) { throw 'Requested candidate differs from HEAD.' }
if (!(Test-Path env:SBE_ARTIFACTS_ROOT)) { throw 'Set SBE_ARTIFACTS_ROOT to a fresh absolute path for this commit, target and architecture.' }
if (Test-Path -LiteralPath $env:SBE_ARTIFACTS_ROOT) { throw "Expected a fresh build root: $env:SBE_ARTIFACTS_ROOT" }
$properties = @("-p:FileVersion=$($asset.FileVersion)", "-p:InformationalVersion=$Version")
function Invoke-DotNet {
    & dotnet @args
    if ($LASTEXITCODE) { throw "dotnet $args failed ($LASTEXITCODE)." }
}
if ($Target -eq 'net472') {
    Invoke-DotNet restore src/ServiceBusExplorer.slnx
    Invoke-DotNet build src/ServiceBusExplorer.slnx -c Release --no-restore @properties
    $payload = Join-Path $env:SBE_ARTIFACTS_ROOT 'bin/ServiceBusExplorer/Release'
} else {
    $tests = 'src/ServiceBusExplorer.Pilot.Tests/ServiceBusExplorer.Pilot.Tests.csproj'
    $app = 'src/ServiceBusExplorer/ServiceBusExplorer.Pilot.csproj'
    Invoke-DotNet restore $tests -r win-x64
    Invoke-DotNet build $tests -c Release -r win-x64 --no-restore --self-contained false @properties
    $payload = Join-Path $env:SBE_ARTIFACTS_ROOT 'publish'
    Invoke-DotNet publish $app -c Release -f net11.0-windows -r win-x64 --self-contained false --no-restore -o $payload @properties
}
& "$PSScriptRoot/New-ReleaseZip.ps1" -PayloadDirectory $payload -OutputDirectory $OutputDirectory -Version $Version -Commit $Commit -Target $Target
