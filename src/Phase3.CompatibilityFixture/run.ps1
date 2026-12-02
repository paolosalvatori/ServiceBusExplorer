param(
    [Parameter(Mandatory)] [string] $FrameworkPayload,
    [Parameter(Mandatory)] [string] $Evidence,
    [switch] $UseLocalEmulator
)
$ErrorActionPreference = 'Stop'
$payload = (Resolve-Path -LiteralPath $FrameworkPayload).Path
$evidenceRoot = (New-Item -ItemType Directory -Force -Path $Evidence).FullName
$framework = (New-Item -ItemType Directory -Force -Path (Join-Path $evidenceRoot 'FrameworkHost')).FullName
$pilot = (New-Item -ItemType Directory -Force -Path (Join-Path $evidenceRoot 'PilotHost')).FullName
$fixture = (New-Item -ItemType Directory -Force -Path (Join-Path $evidenceRoot 'marker')).FullName
dotnet build "$PSScriptRoot/Framework/FrameworkProbe.csproj" -c Release "-p:FrameworkPayload=$payload"
if ($LASTEXITCODE) { throw 'Original Framework fixture build failed' }
dotnet build "$PSScriptRoot/Pilot/PilotProbe.csproj" -c Release
if ($LASTEXITCODE) { throw 'Pilot fixture build failed' }

Get-ChildItem -LiteralPath $payload | Copy-Item -Destination $framework -Recurse -Force
Copy-Item -LiteralPath "$PSScriptRoot/Framework/bin/Release/net472/FrameworkProbe.exe" -Destination $framework -Force
Get-ChildItem -LiteralPath "$PSScriptRoot/Pilot/bin/Release/net11.0-windows" | Copy-Item -Destination $pilot -Recurse -Force

# Compile independent add-ins solely against the public assemblies shipped with the historical executable.
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$facade = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.7.2\Facades\netstandard.dll'
[xml]$config = Get-Content -Raw -LiteralPath "$framework/ServiceBusExplorer.exe.config"
foreach ($kind in 'Generator','Inspector') {
    $dll = Join-Path $framework "Phase3$kind.dll"
    $code = Join-Path $PSScriptRoot "$kind.cs"
    & $csc /nologo /target:library "/out:$dll" "/reference:$facade" "/reference:$framework\Microsoft.ServiceBus.dll" "/reference:$framework\ServiceBusExplorer.Common.dll" "/reference:$framework\ServiceBusExplorer.Utilities.dll" $code
    if ($LASTEXITCODE) { throw "External $kind build failed" }
    Copy-Item -LiteralPath $dll -Destination $pilot -Force
    $entry = $config.CreateElement('add')
    $entry.SetAttribute('key', "Phase3$kind")
    $entry.SetAttribute('value', "Phase3Extensions.$kind, Phase3$kind")
    [void] $config.configuration."brokeredMessage${kind}s".AppendChild($entry)
}
$setting = $config.configuration.appSettings.add | Where-Object key -eq 'ConfigFile'
if (!$setting) {
    $setting = $config.CreateElement('add')
    $setting.SetAttribute('key','ConfigFile')
    [void]$config.configuration.appSettings.AppendChild($setting)
}
$setting.SetAttribute('value','ApplicationConfig')
$config.Save("$framework/FrameworkProbe.exe.config")
$config.Save("$pilot/PilotProbe.dll.config")

Get-FileHash "$framework/Phase3Generator.dll","$framework/Phase3Inspector.dll","$pilot/Phase3Generator.dll","$pilot/Phase3Inspector.dll" |
    Select-Object Path,Hash | ConvertTo-Json | Set-Content "$evidenceRoot/addin-hashes.json"
Push-Location $framework
try {
    & './FrameworkProbe.exe' addins $fixture 2>&1 | Tee-Object "$evidenceRoot/framework-addins.log"
    if ($LASTEXITCODE) { throw 'Framework add-in check failed' }
} finally { Pop-Location }
Push-Location $pilot
try {
    dotnet PilotProbe.dll addins $pilot 2>&1 | Tee-Object "$evidenceRoot/pilot-addins.log"
    if ($LASTEXITCODE) { throw 'Pilot add-in boundary check failed' }
} finally { Pop-Location }

if ($UseLocalEmulator) {
    & "$framework/FrameworkProbe.exe" seed $fixture 2>&1 | Tee-Object "$evidenceRoot/framework-send.log"
    if ($LASTEXITCODE) { throw 'Original Framework replay check failed' }
    dotnet "$pilot/PilotProbe.dll" replay $fixture 2>&1 | Tee-Object "$evidenceRoot/pilot-send.log"
    if ($LASTEXITCODE) { throw 'Pilot send failed' }
    & "$framework/FrameworkProbe.exe" verify $fixture 2>&1 | Tee-Object "$evidenceRoot/pilot-received.log"
    if ($LASTEXITCODE) { throw 'Independent receiver found a pilot replay mismatch' }
}
