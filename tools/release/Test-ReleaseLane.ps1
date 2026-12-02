[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('net472', 'net11.0-windows')][string] $Target,
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $ResultsDirectory
)
$ErrorActionPreference = 'Stop'
$env:FILE_VERSION = & "$PSScriptRoot/../../GetNumberVersion.ps1" -Version $Version
$properties = @("-p:FileVersion=$env:FILE_VERSION", "-p:InformationalVersion=$Version")
$results = New-Item -ItemType Directory -Force -Path $ResultsDirectory
$failed = [Collections.Generic.List[string]]::new()
function Invoke-ReleaseTest {
    param([string] $Name, [string] $Project, [string[]] $Options)
    & dotnet test $Project -c Release --no-build --no-restore @properties @Options --logger "trx;LogFileName=$Name.trx" --results-directory $results.FullName
    $code = $LASTEXITCODE
    $trx = Join-Path $results.FullName "$Name.trx"
    if ($code -ne 0 -or !(Test-Path -LiteralPath $trx)) {
        $failed.Add("$Name (exit $code)")
    } elseif ([int]([xml](Get-Content -Raw -LiteralPath $trx)).TestRun.ResultSummary.Counters.executed -lt 1) {
        $failed.Add("$Name (zero executed)")
    }
}
if ($Target -eq 'net472') {
    $env:SBE_SOLUTION_DIRECTORY = (Resolve-Path "$PSScriptRoot/../../src").Path
    $project = 'src/ServiceBusExplorer.Tests/ServiceBusExplorer.Tests.csproj'
    Invoke-ReleaseTest 'full' $project
    Invoke-ReleaseTest 'listener' $project @('--filter','FullyQualifiedName~QueueListenerWindowOwnsWorkerSignInAndRestoresMainOnClose')
    Invoke-ReleaseTest 'theme' $project @('--filter','FullyQualifiedName~DialogButtons_PreserveHoverPressedFeedbackAndRestoreLightAppearance')
    Invoke-ReleaseTest 'full-rerun' $project
} else {
    Invoke-ReleaseTest 'pilot' 'src/ServiceBusExplorer.Pilot.Tests/ServiceBusExplorer.Pilot.Tests.csproj' @('-r','win-x64')
}
if ($failed.Count) { throw "Test failures: $($failed -join ', ')." }
