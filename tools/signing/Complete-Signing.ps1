# Checks the files returned by SignPath and puts them in place of the unsigned ones.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $UnsignedDirectory,
    [Parameter(Mandatory)][string] $SignedDirectory,
    [Parameter(Mandatory)][string] $PayloadDirectory,
    [Parameter(Mandatory)][string] $InstallerDirectory,
    # Releases need a certificate that Windows trusts and a timestamp. The test certificate has no trusted root.
    [switch] $RequireTrusted
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Assert-Signature([string] $Path, [string] $Name) {
    $signature = Get-AuthenticodeSignature -LiteralPath $Path
    # Windows reports UnknownError for an intact signature whose root certificate is not trusted.
    $accepted = if ($RequireTrusted) { @('Valid') } else { @('Valid', 'UnknownError') }
    if (!$signature.SignerCertificate -or "$($signature.Status)" -notin $accepted) {
        throw "$Name is not signed correctly: $($signature.Status). $($signature.StatusMessage)"
    }
    if ($RequireTrusted -and !$signature.TimeStamperCertificate) { throw "$Name has no timestamp." }
    [pscustomobject]@{ File = $Name; Status = "$($signature.Status)"; Signer = $signature.SignerCertificate.Subject }
}

$unsignedRoot = (Get-Item -LiteralPath $UnsignedDirectory).FullName
$names = @(Get-ChildItem -LiteralPath $unsignedRoot -File -Recurse | ForEach-Object { [IO.Path]::GetRelativePath($unsignedRoot, $_.FullName) })
if (!$names) { throw "No files were submitted from '$UnsignedDirectory'." }

# Check everything before replacing anything.
foreach ($name in $names) {
    $path = Join-Path $SignedDirectory $name
    if (!(Test-Path -LiteralPath $path)) { throw "SignPath did not return $name." }
    Assert-Signature $path $name

    if ([IO.Path]::GetExtension($name) -eq '.msix') {
        $archive = [IO.Compression.ZipFile]::OpenRead((Get-Item -LiteralPath $path).FullName)
        $extracted = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString()))
        try {
            $entries = @($archive.Entries | Where-Object { $_.FullName -like 'ServiceBusExplorer.exe' -or $_.FullName -like 'ServiceBusExplorer.*.dll' })
            if (!$entries) { throw "$name contains no Service Bus Explorer files." }
            foreach ($entry in $entries) {
                $file = Join-Path $extracted.FullName $entry.Name
                [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $file)
                Assert-Signature $file "$name > $($entry.FullName)"
            }
        } finally {
            $archive.Dispose()
            Remove-Item -Recurse -Force -LiteralPath $extracted.FullName
        }
    }
}

foreach ($name in $names) {
    $target = if ([IO.Path]::GetExtension($name) -eq '.msix') { $InstallerDirectory } else { $PayloadDirectory }
    Copy-Item -LiteralPath (Join-Path $SignedDirectory $name) -Destination $target -Force
}
