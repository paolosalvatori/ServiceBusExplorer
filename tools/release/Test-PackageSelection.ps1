[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $ArchiveDirectory,
    [Parameter(Mandatory)][string] $OutputDirectory,
    [Parameter(Mandatory)][string] $Commit,
    [Parameter(Mandatory)][string] $Version
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ReleaseAsset.ps1"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$files = @(Get-ChildItem -LiteralPath $ArchiveDirectory -Filter '*.zip' -File | Sort-Object Name | ForEach-Object FullName)
if ($files.Count -ne 2) { throw 'Supply the Framework and pilot ZIPs together.' }
foreach ($order in 'forward','reverse') {
    if ($order -eq 'reverse') { [array]::Reverse($files) }
    Write-Host "$order discovery order: $($files -join ', ')"
    foreach ($target in 'net472','net11.0-windows') {
        $out = Join-Path $OutputDirectory "$order/$target"
        & "$PSScriptRoot/New-DistributionPackage.ps1" -ZipPath $files -Version $Version -Commit $Commit -Target $target -OutputDirectory $out
        $asset = Get-ReleaseAsset -Version $Version -Commit $Commit -Target $target
        $zip = Get-VerifiedReleaseZip $files $asset.FileName
        $hash = (Get-FileHash -LiteralPath $zip.FullName).Hash
        $installer = Get-Content -Raw -LiteralPath (Join-Path $out "winget/$($asset.WingetId).installer.yaml")
        foreach ($value in "Architecture: $($asset.WingetArchitecture)", "InstallerSha256: $hash", "RelativeFilePath: ServiceBusExplorer.exe", "/$($zip.Name)") {
            if (!$installer.Contains($value)) { throw "Unexpected installer manifest; missing $value." }
        }
        $alias = [regex]::Match($installer, '(?m)^    PortableCommandAlias: ([^\r\n]+)')
        $isPilot = $target -eq 'net11.0-windows'
        if ($isPilot) {
            if (!$alias.Success -or $alias.Groups[1].Value -cne 'ServiceBusExplorer-pilot.exe') {
                throw 'Pilot manifest requires its own portable command alias.'
            }
        } elseif ($alias.Success) {
            throw 'Framework manifest must keep its default command name.'
        }
        $package = Get-ChildItem -LiteralPath $out -Filter '*.nupkg' -File
        $nupkg = [IO.Compression.ZipFile]::OpenRead($package.FullName)
        try {
            $ignore = $nupkg.GetEntry('tools/ServiceBusExplorer.exe.ignore')
            if ($isPilot) {
                if (!$ignore -or $ignore.Length -ne 0) { throw 'Pilot package requires an empty shim ignore marker.' }
            } elseif ($ignore) {
                throw 'Framework package must retain its default Chocolatey shim.'
            }
        } finally { $nupkg.Dispose() }
        if ($order -eq 'reverse') {
            $firstManifest = Join-Path $OutputDirectory "forward/$target/winget/$($asset.WingetId).installer.yaml"
            if ($installer -cne (Get-Content -Raw -LiteralPath $firstManifest)) { throw 'Input order changed the installer manifest.' }
        }
    }
}
