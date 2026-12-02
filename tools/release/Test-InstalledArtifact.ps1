[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $ZipPath,
    [Parameter(Mandatory)][ValidateSet('net472', 'net11.0-windows')][string] $Target,
    [Parameter(Mandatory)][version] $ExpectedVersion,
    [Parameter(Mandatory)][string] $EvidenceDirectory
)

$ErrorActionPreference = 'Stop'
$archive = Get-Item -LiteralPath $ZipPath
$evidence = New-Item -ItemType Directory -Path $EvidenceDirectory -Force
if (Get-ChildItem -LiteralPath $evidence.FullName -Force) { throw 'Use an empty evidence directory.' }
$payload = Join-Path $evidence.FullName 'extracted'
$profileRoot = Join-Path $evidence.FullName 'profile'
$local = Join-Path $profileRoot 'AppData/Local'
$roaming = Join-Path $profileRoot 'AppData/Roaming'
$result = [ordered]@{
    status = 'failed'
    startedUtc = [datetime]::UtcNow.ToString('o')
    archive = $archive.Name
    zipSha256 = (Get-FileHash -LiteralPath $archive.FullName).Hash
    sourceSha = $env:SOURCE_SHA
    target = $Target
    os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
}
$machines = @{ 0x014c = 'x86'; 0x8664 = 'x64'; 0xaa64 = 'arm64' }
$app = $null

function Get-PeArchitecture([string] $Path) {
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($Path))
    try {
        $reader.BaseStream.Position = 0x3c
        $reader.BaseStream.Position = $reader.ReadInt32()
        if ($reader.ReadUInt32() -ne 0x4550) { throw "Invalid PE signature in $Path" }
        $architecture = $machines[[int]$reader.ReadUInt16()]
        if (!$architecture) { throw "Unknown PE architecture in $Path" }
        return $architecture
    } finally { $reader.Dispose() }
}

function New-IsolatedStartInfo([string] $File) {
    $info = [Diagnostics.ProcessStartInfo]::new($File)
    $info.UseShellExecute = $false
    $info.WorkingDirectory = $payload
    $info.EnvironmentVariables['USERPROFILE'] = $profileRoot
    $info.EnvironmentVariables['LOCALAPPDATA'] = $local
    $info.EnvironmentVariables['APPDATA'] = $roaming
    return $info
}

try {
    New-Item -Type Directory -Path $payload, $local, $roaming | Out-Null
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($archive.FullName, $payload)
    $exe = Get-Item -LiteralPath (Join-Path $payload 'ServiceBusExplorer.exe')
    $result.exeSha256 = (Get-FileHash -LiteralPath $exe.FullName).Hash
    $result.fileVersion = $exe.VersionInfo.FileVersion
    $result.productVersion = $exe.VersionInfo.ProductVersion
    $productNumber = ($result.productVersion -split '[-+]')[0]
    foreach ($actual in $result.fileVersion, $productNumber) {
        if ($actual -ne $ExpectedVersion.ToString() -and $actual -ne "$ExpectedVersion.0") {
            throw "Executable version $actual differs from expected $ExpectedVersion."
        }
    }
    $config = 'ServiceBusExplorer.exe.config'
    $expectedBrokers = [ordered]@{
        'runtimes/win-x64/native/msalruntime.dll' = 'x64'
        'runtimes/win-x86/native/msalruntime_x86.dll' = 'x86'
        'runtimes/win-arm64/native/msalruntime_arm64.dll' = 'arm64'
    }
    if ($Target -eq 'net472') {
        $result.frameworkRelease = Get-ItemPropertyValue 'HKLM:/SOFTWARE/Microsoft/NET Framework Setup/NDP/v4/Full' Release
        if ($result.frameworkRelease -lt 461808) { throw '.NET Framework 4.7.2 or later is required.' }
        $expectedRuntime = 'clr.dll'
    } else {
        $config = 'ServiceBusExplorer.dll.config'
        $runtimeConfig = Get-Content -Raw -LiteralPath (Join-Path $payload 'ServiceBusExplorer.runtimeconfig.json') | ConvertFrom-Json
        $desktop = @($runtimeConfig.runtimeOptions.frameworks | Where-Object name -eq 'Microsoft.WindowsDesktop.App')
        if ($desktop.Count -ne 1 -or ([version]$desktop[0].version).Major -ne 11 -or (Test-Path -LiteralPath (Join-Path $payload 'coreclr.dll'))) {
            throw 'Expected a framework-dependent .NET 11 Windows Desktop executable.'
        }
        $result.requiredDesktopRuntime = $desktop[0].version
        if ((Get-PeArchitecture $exe.FullName) -ne 'x64') { throw 'Expected an x64 pilot executable.' }
        $expectedBrokers = [ordered]@{ 'msalruntime.dll' = 'x64' }
        $expectedRuntime = 'coreclr.dll'
    }
    $configPath = Join-Path $payload $config
    [xml]$configuration = Get-Content -Raw -LiteralPath $configPath
    if ($configuration.DocumentElement.LocalName -ne 'configuration') { throw "Invalid $config." }
    $result.config = $config
    $result.configSha256 = (Get-FileHash -LiteralPath $configPath).Hash
    if ($Target -eq 'net472') { $result.configSku = $configuration.configuration.startup.supportedRuntime.sku }
    $result.brokerLibraries = @(foreach ($item in $expectedBrokers.GetEnumerator()) {
        $library = Get-Item -LiteralPath (Join-Path $payload $item.Key)
        $machine = Get-PeArchitecture $library.FullName
        if ($machine -ne $item.Value) { throw "Unexpected architecture $machine in $($item.Key)." }
        [ordered]@{ path = $item.Key; architecture = $machine; sha256 = (Get-FileHash -LiteralPath $library.FullName).Hash }
    })

    # Check the effective Windows known folders before starting either app with the same environment.
    $probeInfo = New-IsolatedStartInfo (Get-Command powershell.exe).Source
    $probeInfo.CreateNoWindow = $true
    $probeInfo.RedirectStandardOutput = $true
    $probeInfo.Arguments = '-NoProfile -NonInteractive -Command "[Environment]::GetFolderPath(''ApplicationData''); [Environment]::GetFolderPath(''LocalApplicationData'')"'
    $probe = [Diagnostics.Process]::Start($probeInfo)
    try {
        $folders = $probe.StandardOutput.ReadToEnd().Trim() -split '\r?\n'
        $probe.WaitForExit()
        if ($probe.ExitCode -ne 0 -or $folders.Count -ne 2 -or $folders[0] -ne $roaming -or $folders[1] -ne $local) {
            throw 'Failed to verify isolated application data folders.'
        }
    } finally { $probe.Dispose() }

    if (-not ('InstalledArtifact.Native' -as [type])) {
        Add-Type -Namespace InstalledArtifact -Name Native -MemberDefinition @'
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool IsWow64Process2(IntPtr process, out ushort processMachine, out ushort nativeMachine);
'@
    }
    $app = [Diagnostics.Process]::Start((New-IsolatedStartInfo $exe.FullName))
    $timeout = [Diagnostics.Stopwatch]::StartNew()
    do {
        Start-Sleep -Milliseconds 250
        $app.Refresh()
        if ($app.HasExited) { throw "Application exited during startup with code $($app.ExitCode)." }
        $ready = $app.MainWindowHandle -ne [IntPtr]::Zero -and $app.MainWindowTitle -match 'Service\s*Bus\s*Explorer' -and $app.Responding
    } until ($ready -or $timeout.Elapsed.TotalSeconds -ge 60)
    if (!$ready) { throw 'No responsive Service Bus Explorer main window within 60 seconds.' }
    $result.mainWindow = $app.MainWindowTitle
    [uint16]$processMachine = 0
    [uint16]$nativeMachine = 0
    if (![InstalledArtifact.Native]::IsWow64Process2($app.Handle, [ref]$processMachine, [ref]$nativeMachine)) {
        throw [ComponentModel.Win32Exception]::new([Runtime.InteropServices.Marshal]::GetLastWin32Error())
    }
    if ($processMachine -eq 0) { $processMachine = $nativeMachine }
    $result.processArchitecture = $machines[[int]$processMachine]
    $result.osArchitecture = $machines[[int]$nativeMachine]
    if ($result.processArchitecture -notin $expectedBrokers.Values -or !$result.osArchitecture) {
        throw 'No matching broker library for the observed application process.'
    }
    $runtime = @($app.Modules | Where-Object ModuleName -eq $expectedRuntime)
    if ($runtime.Count -ne 1) { throw "Could not identify the loaded runtime $expectedRuntime." }
    $result.runtimePath = $runtime[0].FileName
    $result.runtimeVersion = $runtime[0].FileVersionInfo.ProductVersion
    if ($Target -eq 'net11.0-windows') {
        $desktopModule = @($app.Modules | Where-Object { $_.FileName -match '[\\/]shared[\\/]Microsoft.WindowsDesktop.App[\\/]11\.[^\\/]+[\\/]' } | Select-Object -First 1)
        if (!$desktopModule) { throw 'Could not verify a loaded shared Windows Desktop Runtime 11 module.' }
        $result.desktopRuntimePath = Split-Path $desktopModule[0].FileName
    }
    if (!$app.CloseMainWindow() -or !$app.WaitForExit(15000)) { throw 'Application failed to close its main window normally.' }
    $result.exitCode = $app.ExitCode
    if ($app.ExitCode -ne 0) { throw "Application exited with code $($app.ExitCode)." }
    $result.status = 'passed'
} catch {
    $result.error = $_.Exception.Message
    throw
} finally {
    if ($app) {
        if (!$app.HasExited) { $app.Kill(); $app.WaitForExit() }
        $app.Dispose()
    }
    $result.finishedUtc = [datetime]::UtcNow.ToString('o')
    $result | ConvertTo-Json -Depth 5 | Set-Content -Encoding utf8 -LiteralPath (Join-Path $evidence.FullName 'installed.json')
}
