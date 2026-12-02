# Maps each distribution to one immutable archive and its package-channel metadata.
function Get-ReleaseAsset {
    param(
        [Parameter(Mandatory)][string] $Version,
        [Parameter(Mandatory)][ValidatePattern('^[0-9a-f]{40}$')][string] $Commit,
        [Parameter(Mandatory)][ValidateSet('net472', 'net11.0-windows')][string] $Target,
        [switch] $Preview
    )
    $numberVersion = & "$PSScriptRoot/../../GetNumberVersion.ps1" -Version $Version
    if ($Target -eq 'net472') {
        $architecture = 'anycpu'
        $wingetArchitecture = 'neutral'
        $chocoId = 'servicebusexplorer'
        $dependency = 'netfx-4.7.2'
        $wingetId = 'PaoloSalvatori.ServiceBusExplorer'
        if ($Preview) { $wingetId += '.Preview' }
    } else {
        $architecture = 'win-x64'
        $wingetArchitecture = 'x64'
        $chocoId = 'servicebusexplorer-pilot'
        $dependency = 'dotnet-11.0-desktopruntime'
        $wingetId = 'PaoloSalvatori.ServiceBusExplorer.Pilot'
    }
    [pscustomobject]@{
        FileName = "ServiceBusExplorer-$Version-$Commit-$Target-$architecture.zip"
        Target = $Target
        Architecture = $architecture
        FileVersion = $numberVersion
        ChocoId = $chocoId
        ChocoDependency = $dependency
        WingetId = $wingetId
        WingetArchitecture = $wingetArchitecture
    }
}

function Get-VerifiedReleaseZip {
    param([string[]] $ZipPath, [string] $FileName)
    $matchesByName = @($ZipPath | Where-Object { [IO.Path]::GetFileName($_) -ceq $FileName })
    if ($matchesByName.Count -ne 1) { throw "Expected one $FileName, found $($matchesByName.Count)." }
    $zip = Get-Item -LiteralPath $matchesByName[0] -ErrorAction Stop
    $digest = (Get-Content -Raw -LiteralPath "$($zip.FullName).sha256" -ErrorAction Stop).Trim()
    if ($digest -notmatch '^[a-fA-F0-9]{64}$' -or $digest -ne (Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash) {
        throw "SHA-256 mismatch for $FileName."
    }
    $zip
}
