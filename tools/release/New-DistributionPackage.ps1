[CmdletBinding()]
param(
    [Parameter(Mandatory)][string[]] $ZipPath,
    [Parameter(Mandatory)][string] $Version,
    [Parameter(Mandatory)][string] $Commit,
    [Parameter(Mandatory)][ValidateSet('net472', 'net11.0-windows')][string] $Target,
    [Parameter(Mandatory)][string] $OutputDirectory,
    [ValidateSet('Chocolatey', 'WinGet')][string[]] $Format = @('Chocolatey', 'WinGet'),
    [switch] $Preview
)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/ReleaseAsset.ps1"
$asset = Get-ReleaseAsset -Version $Version -Commit $Commit -Target $Target -Preview:$Preview
$zip = Get-VerifiedReleaseZip -ZipPath $ZipPath -FileName $asset.FileName
$hash = (Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash
$url = "https://github.com/paolosalvatori/ServiceBusExplorer/releases/download/$Version/$($asset.FileName)"
$out = New-Item -ItemType Directory -Path $OutputDirectory -Force
if (Get-ChildItem -Force -LiteralPath $out.FullName) { throw "Output directory must be empty: $out" }
Add-Type -AssemblyName System.IO.Compression.FileSystem

if ('Chocolatey' -in $Format) {
    $stage = New-Item -ItemType Directory -Path (Join-Path $out.FullName 'pack')
    $payload = Join-Path $stage.FullName 'payload'
    [IO.Compression.ZipFile]::ExtractToDirectory($zip.FullName, $payload)
    $exe = Get-Item -LiteralPath (Join-Path $payload 'ServiceBusExplorer.exe')
    if ($Target -ne 'net472') {
        # Keep the opt-in pilot from replacing the Framework shim on PATH.
        New-Item -ItemType File -Path "$($exe.FullName).ignore" | Out-Null
    }
    $root = (Resolve-Path "$PSScriptRoot/../..").Path
    Copy-Item -LiteralPath (Join-Path $root 'LICENSE.txt') -Destination $payload
    $verification = "Source ZIP: $url\nTarget: $Target ($($asset.Architecture))\nSHA256 (ZIP): $hash\nSHA256 (ServiceBusExplorer.exe): $((Get-FileHash -LiteralPath $exe.FullName).Hash)"
    $verification.Replace('\n', [Environment]::NewLine) | Set-Content -LiteralPath (Join-Path $payload 'VERIFICATION.txt') -Encoding utf8
    $nuspec = (Get-Content -Raw -LiteralPath "$PSScriptRoot/ServiceBusExplorer.Rehearsal.nuspec").Replace('$version$', $Version).Replace('$packageId$', $asset.ChocoId).Replace('$runtimeDependency$', $asset.ChocoDependency)
    $specPath = Join-Path $stage.FullName 'ServiceBusExplorer.nuspec'
    $nuspec | Set-Content -LiteralPath $specPath -Encoding utf8
    & choco pack $specPath --output-directory $out.FullName
    if ($LASTEXITCODE) { throw "choco pack failed with exit $LASTEXITCODE." }

    $packages = @(Get-ChildItem -LiteralPath $out.FullName -Filter '*.nupkg')
    if ($packages.Count -ne 1) { throw "Expected one packed nupkg, found $($packages.Count)." }
    $nupkg = [IO.Compression.ZipFile]::OpenRead($packages[0].FullName)
    try {
        # Compare every file in the packaged tools tree with the selected archive and its provenance files.
        $packedFiles = @($nupkg.Entries | Where-Object { $_.FullName.StartsWith('tools/') -and $_.Name })
        $sourceFiles = @(Get-ChildItem -Recurse -File -Force -LiteralPath $payload)
        if ($packedFiles.Count -ne $sourceFiles.Count) { throw 'Packed tools file count differs.' }
        foreach ($file in $sourceFiles) {
            $key = 'tools/' + $file.FullName.Substring($payload.Length + 1).Replace('\', '/')
            $entry = $nupkg.GetEntry($key)
            if (!$entry) { throw "Missing packaged $key." }
            $stream = $entry.Open()
            try { $entryHash = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
            if ($entryHash -ne (Get-FileHash -LiteralPath $file.FullName).Hash) { throw "Pack changed $key." }
        }
        $specEntry = @($nupkg.Entries | Where-Object { $_.FullName -like '*.nuspec' })
        if ($specEntry.Count -ne 1) { throw 'Expected a single embedded nuspec.' }
        $reader = [IO.StreamReader]::new($specEntry[0].Open())
        try { [xml]$packedSpec = $reader.ReadToEnd() } finally { $reader.Dispose() }
        $metadata = $packedSpec.package.metadata
        if ($metadata.id -ne $asset.ChocoId -or $metadata.dependencies.dependency.id -ne $asset.ChocoDependency) {
            throw 'Incorrect packed package ID or runtime dependency.'
        }
    } finally { $nupkg.Dispose() }
    Write-Host "Verified $($packages[0].Name): $($sourceFiles.Count) matching files, $($asset.ChocoDependency), tools/ServiceBusExplorer.exe."
}

if ('WinGet' -in $Format) {
    $manifest = New-Item -ItemType Directory -Path (Join-Path $out.FullName 'winget')
    $id = $asset.WingetId
    $header = @("PackageIdentifier: $id", "PackageVersion: '$($asset.FileVersion)'")
    $schemaVersion = 'ManifestVersion: 1.6.0'
    $header + @('DefaultLocale: en-US','ManifestType: version',$schemaVersion) |
        Set-Content -LiteralPath (Join-Path $manifest.FullName "$id.yaml") -Encoding utf8
    $header + @('PackageLocale: en-US','Publisher: Paolo Salvatori','PackageName: Service Bus Explorer','License: MIT',
        'LicenseUrl: https://github.com/paolosalvatori/ServiceBusExplorer/blob/main/LICENSE.txt',
        'ShortDescription: Windows desktop tool for administering Azure messaging entities.',
        'ManifestType: defaultLocale',$schemaVersion) |
        Set-Content -LiteralPath (Join-Path $manifest.FullName "$id.locale.en-US.yaml") -Encoding utf8
    if ($Target -eq 'net472') {
        $dependency = @('  ExternalDependencies:', '    - Microsoft .NET Framework 4.7.2 or later')
    } else {
        $dependency = @('  PackageDependencies:', '    - PackageIdentifier: Microsoft.DotNet.DesktopRuntime.11')
    }
    $nestedInstaller = @('NestedInstallerFiles:', '  - RelativeFilePath: ServiceBusExplorer.exe')
    if ($Target -ne 'net472') {
        $nestedInstaller += '    PortableCommandAlias: ServiceBusExplorer-pilot.exe'
    }
    $header + @('InstallerType: zip','NestedInstallerType: portable') + $nestedInstaller + @('Dependencies:') + $dependency +
        @('Installers:', "  - Architecture: $($asset.WingetArchitecture)", "    InstallerUrl: $url",
          "    InstallerSha256: $hash",'ManifestType: installer',$schemaVersion) |
        Set-Content -LiteralPath (Join-Path $manifest.FullName "$id.installer.yaml") -Encoding utf8
    & winget validate --manifest $manifest.FullName --disable-interactivity
    if ($LASTEXITCODE) { throw "winget validate failed with exit $LASTEXITCODE." }
}
Write-Host "Selected $($zip.Name), SHA256 $hash."
