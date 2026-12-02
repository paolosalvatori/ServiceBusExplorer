# Run with Windows PowerShell on a disposable Windows machine with local administrator rights.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $PayloadDirectory,
    [Parameter(Mandatory)][string] $TestDirectory
)
$ErrorActionPreference = 'Stop'
$work = New-Item -ItemType Directory -Path $TestDirectory
$payload = Join-Path $work.FullName 'payload'
Copy-Item -LiteralPath $PayloadDirectory -Destination $payload -Recurse
$probe = Join-Path $payload 'UpgradeProbe.exe'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
& "$framework\csc.exe" /nologo /target:exe "/out:$probe" "/reference:$framework\netstandard.dll" "/reference:$payload\ServiceBusExplorer.Common.dll" "/reference:$payload\ServiceBusExplorer.Utilities.dll" "/reference:$payload\Microsoft.ServiceBus.dll" "$PSScriptRoot\UpgradeProbe.cs"
if ($LASTEXITCODE) { throw 'Could not build the upgrade probe.' }
Copy-Item -LiteralPath "$payload/ServiceBusExplorer.exe.config" -Destination "$probe.config"

$subject = "CN=SBE MSIX Test $([guid]::NewGuid().ToString('N'))"
$certificate = New-SelfSignedCertificate -Type CodeSigningCert -Subject $subject -CertStoreLocation Cert:\CurrentUser\My
try {
    $cer = Export-Certificate -Cert $certificate -FilePath (Join-Path $work.FullName 'test.cer')
    Import-Certificate -FilePath $cer.FullName -CertStoreLocation Cert:\LocalMachine\TrustedPeople | Out-Null
    $bin = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits/10/bin'
    $sdk = Get-ChildItem $bin -Directory -Filter '10.*' | Where-Object { Test-Path "$($_.FullName)/x64/signtool.exe" } |
        Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
    foreach ($version in '1.0.0', '1.0.1') {
        & "$PSScriptRoot/../New-Installer.ps1" -PayloadDirectory $payload -OutputDirectory $work.FullName -Version $version -Publisher $subject -Repository 'example/ServiceBusExplorer'
        $msix = Join-Path $work.FullName "ServiceBusExplorer-$version.msix"
        & "$($sdk.FullName)/x64/signtool.exe" sign /fd SHA256 /sha1 $certificate.Thumbprint $msix
        if ($LASTEXITCODE) { throw 'Test signing failed.' }
        if ((Get-AuthenticodeSignature -LiteralPath $msix).Status -ne 'Valid') { throw 'Signature verification failed.' }
        Add-AppxPackage -Path $msix
        $app = Get-AppxPackage -Name PaoloSalvatori.ServiceBusExplorer | Where-Object Publisher -eq $subject
        [xml]$feed = Get-Content -Raw (Join-Path $work.FullName 'ServiceBusExplorer.appinstaller')
        $main = $feed.AppInstaller.MainPackage
        if (!$app -or $app.Version -ne "$version.0" -or $main.Version -ne $app.Version -or
            $main.Name -ne $app.Name -or $main.Publisher -ne $app.Publisher -or
            $main.Uri -ne "https://github.com/example/ServiceBusExplorer/releases/download/$version/ServiceBusExplorer-$version.msix" -or
            $feed.AppInstaller.Uri -ne 'https://github.com/example/ServiceBusExplorer/releases/latest/download/ServiceBusExplorer.appinstaller') {
            throw "Installed identity or update feed mismatch for $version."
        }
        $operation = if ($version -eq '1.0.0') { 'write' } else { 'read' }
        $result = Join-Path $work.FullName "$operation.txt"
        Invoke-CommandInDesktopPackage -PackageFamilyName $app.PackageFamilyName -AppId ServiceBusExplorer -Command "$($app.InstallLocation)\UpgradeProbe.exe" -Args "$operation `"$result`""
        foreach ($attempt in 1..60) {
            if (Test-Path -LiteralPath $result) { break }
            Start-Sleep -Seconds 1
        }
        if (!(Test-Path $result)) { throw "Timed out waiting for the packaged $operation probe." }
        $outcome = Get-Content -Raw $result
        if ($outcome -ne 'pass') { throw $outcome }
    }

    $exe = Join-Path $app.InstallLocation 'ServiceBusExplorer.exe'
    Start-Process explorer.exe "shell:AppsFolder\$($app.PackageFamilyName)!ServiceBusExplorer"
    foreach ($attempt in 1..45) {
        $window = Get-Process -Name ServiceBusExplorer -ErrorAction SilentlyContinue |
            Where-Object { $_.Path -eq $exe -and $_.MainWindowTitle -like '*Service Bus Explorer*' } |
            Select-Object -First 1
        if ($window) { break }
        Start-Sleep -Seconds 1
    }
    if (!$window) { throw 'The installed Start menu entry did not open the Service Bus Explorer window.' }
    [void]$window.CloseMainWindow()
} finally {
    Get-AppxPackage -Name PaoloSalvatori.ServiceBusExplorer | Where-Object Publisher -eq $subject | Remove-AppxPackage
    if (Test-Path "Cert:\LocalMachine\TrustedPeople\$($certificate.Thumbprint)") {
        Remove-Item -LiteralPath "Cert:\LocalMachine\TrustedPeople\$($certificate.Thumbprint)"
    }
    Remove-Item -LiteralPath "Cert:\CurrentUser\My\$($certificate.Thumbprint)" -DeleteKey
}
