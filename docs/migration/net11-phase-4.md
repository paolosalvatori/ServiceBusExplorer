# Phase 4 Windows distribution rehearsal

**Retain the Framework distribution and keep the .NET 11 pilot opt-in.** Existing inspector and generator binaries, WCF Relay, and Manage-SAS-only Event Hubs administration use the Framework application. The rehearsal assumes framework-dependent `win-x64` delivery for the pilot. Upstream maintainers own the adoption decision in [#944](https://github.com/paolosalvatori/ServiceBusExplorer/issues/944) and [#863](https://github.com/paolosalvatori/ServiceBusExplorer/issues/863).

The [Phase 4 PR](https://github.com/paolosalvatori/ServiceBusExplorer/pull/949) builds on [Phase 3 PR #953](https://github.com/paolosalvatori/ServiceBusExplorer/pull/953). The Phase 3 parent of this candidate is `e2b5fa3d9b2fd648cd06df9ff9d1744ffd4eb90e`. [Phase 4-only comparison](https://github.com/larrycaw/ServiceBusExplorer/compare/e2b5fa3d9b2fd648cd06df9ff9d1744ffd4eb90e...1aa040f27a9e89717b6f3f78b21fc25b5bc2d2c5)

## Verification

**Tested product commit** `1aa040f27a9e89717b6f3f78b21fc25b5bc2d2c5`. All six Windows CI jobs passed on 1 December 2026. The rollback below used the pilot ZIP from that run and the retained Phase 1 Framework ZIP. [Candidate CI](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445)

| Acceptance criterion | Result for `1aa040f` |
| --- | --- |
| Build and test both targets | **Passed.** Both Release lanes used SDK 11.0.100. Framework passed 1,025/1,025 twice, the isolated listener passed 1/1 and the isolated theme tests passed 2/2. The pilot passed 69/69. Zero skips. [Framework TRXs](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/artifacts/15534905933) · [Pilot TRX](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/artifacts/15533469908) |
| Verify separate ZIPs from the same commit | **Passed.** Both inner ZIPs matched their published SHA-256 files. The installed executables reported file version `1.2.3` and product version `1.2.3+1aa040f27a9e89717b6f3f78b21fc25b5bc2d2c5`. |
| Rehearse Chocolatey and WinGet | **Passed.** With both ZIPs present, forward and reverse discovery selected the same ZIP and checksum for each channel. CI checked the Chocolatey payloads and command shims, and validated both WinGet manifests and their command names. [Package job](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/job/142953346044) · [Packages and manifests](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/artifacts/15534007403) |
| Launch installed desktops and roll back | **Passed.** Three fresh Windows runners opened the desktop and exited normally. On the x64 developer host, the original Framework readers recovered the settings, message exports and checkpoints after the CI pilot saved them. [Installation and rollback instructions](../../README.md#trying-the-pilot-and-rolling-back) |
| Cutover decision | **Hold.** Framework remains the default. The Visual Studio designer round trip and live Azure checks remain open. The support matrix below lists the owners and required environments. |

The [earlier handoff](https://github.com/larrycaw/ServiceBusExplorer/blob/5323111b4c281830ccb8662c0daaa48ee616a0c4/docs/migration/net11-phase-4.md) records the rollback for `26e012d`, its isolated Framework theme failure, the relative-TTL regression and the review decision for that revision.

### Distributions and installed results

| Asset from candidate CI | SHA-256 of the inner distribution ZIP | Payload |
| --- | --- | --- |
| [Framework AnyCPU ZIP](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/artifacts/15534348357) | `7439101AC93F7B7D834EA63ACF4623A2E0F8E6F52A1EB661ED01C22FAB0FBF5A` | `ServiceBusExplorer.exe`, Framework 4.7.2 startup configuration and x86/x64/Arm64 broker DLLs under `runtimes/`. |
| [Pilot win-x64 ZIP](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/artifacts/15535895144) | `E4DC9E19BDFB820560C508ABC69B157DD1205082932C39A7D9E96FCFDFF3F410` | x64 `ServiceBusExplorer.exe`, `ServiceBusExplorer.dll.config`, Windows Desktop Runtime 11.0.0 requirement and root x64 `msalruntime.dll`. |

Each Actions artifact contains a distribution ZIP named `ServiceBusExplorer-1.2.3-1aa040f27a9e89717b6f3f78b21fc25b5bc2d2c5-<target>-<architecture>.zip` and its digest. The installed records and both package discovery orders also identify these ZIPs by hash.

| Clean Windows image | ZIP / actual process | Loaded runtime | Result |
| --- | --- | --- | --- |
| Server 2025 x64, build 26100 | Framework / x64 | Framework release 533509, CLR 4.8.9363.0 | Responsive main window, exit 0. [Installed record](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/artifacts/15534348834) |
| Windows 11 Arm64, build 26200 | Framework / Arm64 | Framework release 533509, CLR 4.8.9363.0 | Responsive main window, exit 0. [Installed record](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/artifacts/15534152113) |
| Server 2025 x64, build 26100 | Pilot / x64 | Shared Windows Desktop Runtime 11.0.0 x64 | Responsive main window, exit 0. [Installed record](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/artifacts/15534398973) |

The Framework package uses Chocolatey ID `servicebusexplorer` with prerequisite `netfx-4.7.2`, and WinGet ID `PaoloSalvatori.ServiceBusExplorer` with architecture `neutral`. The pilot rehearsal uses `servicebusexplorer-pilot` with `dotnet-11.0-desktopruntime`, and `PaoloSalvatori.ServiceBusExplorer.Pilot` with architecture `x64` and dependency `Microsoft.DotNet.DesktopRuntime.11`. Both WinGet manifests select the root executable. Chocolatey installs it under `tools/` and records the selected ZIP and EXE hashes in `VERIFICATION.txt`. [Package evidence](https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46733666445/artifacts/15534007403)

For side-by-side installation, the pilot Chocolatey package suppresses its automatic shim with an empty `tools/ServiceBusExplorer.exe.ignore` marker. Launch it directly from its package directory. WinGet exposes `ServiceBusExplorer-pilot.exe` for the pilot. Framework keeps its existing command in both channels.

### Rollback to the original Framework build

**Passed on 1 December 2026** on the x64 developer host (Windows build 26320). The driver freshly extracted the CI pilot identified above and the Phase 1 rollback archive `ServiceBusExplorer-4e2b35513088-net472-anycpu-1.2.3.zip`. The original archive matched SHA-256 `C5BC45966762958F03C05EE4442B484B8555332307A5F48D12DC4C9748EAC9D9` and its executable matched `B0E45983C4DC7695503EEA2CB2E61B590ED0DE38B453E204E69C0CE998A6D764`. A separate launch of that original ZIP opened a responsive main window under CLR 4.8.9364.0 and exited with code 0.

The same fixture drivers used for `26e012d` loaded the installed assemblies against fresh disposable data. The original Framework writer seeded all three fixtures before the pilot edited them.

| Fixture | What the original Framework readers recovered after the pilot save |
| --- | --- |
| User settings | The pilot changed `themeMode` from `Light` to `Dark`. Framework reopened `Dark` and the unknown setting `future=retained`. |
| AMQP text and WCF display exports | Both Framework-format JSON files reopened with their original display bodies, message IDs and correlation ID, the edited label `after`, integer property `typed-count=42` and exact two-minute TTL. Full AMQP wire archives still require the pilot reader. |
| Event Hubs checkpoint leases | A failed callback left offset 20 on disk. The pilot retried strictly after 20 and committed 30. Framework reopened offsets 30 and 120 in their respective consumer groups, with their sequence numbers and lease metadata intact. |

<details>
<summary>Rollback driver transcript for 1aa040f</summary>

```text
amqp-text exported bodyType=Stream bytes=14 display-length=14
wcf-binary exported bodyType=Wcf bytes=111 display-length=132
amqp-text.json edited metadata with unchanged display body
wcf-binary.json edited metadata with unchanged display body
Pilot persisted themeMode=Dark
Framework wrote two distinct consumer groups with their original lease metadata.
Production reader requested exclusive offsets 10 then 20; callback failure left 20 on disk, retry committed 30.
amqp-text label=after count=42 ttl=00:02:00 id=id-amqp-text
wcf-binary label=after count=42 ttl=00:02:00 id=id-wcf-binary
Framework reopened pilot user settings. Theme=Dark future=retained.
Framework reopened position 30 exclusively; both lease identities and metadata matched.
```

</details>

On the evidence host, run the following from the main repository root. The retained verifier uses the Phase 1 ZIP and Phase 3 fixture drivers on that host. Use a fresh rollback output directory for each repeat.

```powershell
$run = 'TestResults/phase4/1aa040f'
gh run download 46733666445 --repo paolosalvatori/ServiceBusExplorer --dir "$run/upstream"
$pilotZip = (Resolve-Path "$run/upstream/zip-*-win-x64/*-win-x64.zip").Path
pwsh -NoProfile -File ./TestResults/p4-winforms/TestResults/Verify-Rollback.ps1 -OutputDirectory "$run/rollback" -PilotZip $pilotZip
```

The evidence host retains the fixture transcript in `rollback/reader.log`, the archive and recovered-file hashes in `rollback/rollback.json`, and the original desktop launch record in `original-launch/installed.json`, all under `TestResults/phase4/1aa040f/`.

## Reproduce the rehearsal

Check out the tested product commit on Windows. Use PowerShell 7, SDK 11.0.100, .NET Framework 4.7.2 or later, x64 Windows Desktop Runtime 11, Chocolatey and WinGet. Start in the repository root with a fresh results directory. The `net472` bundle comes from the complete isolated solution Release output. The pilot is published for `win-x64` with `--self-contained false`. The two suites use the same version as their respective binaries. A failing test makes the lane fail after all of its TRXs have been written.

```powershell
$sha = (git rev-parse HEAD).Trim()
if ((dotnet --version) -ne '11.0.100') { throw 'Use SDK 11.0.100' }
$out = Join-Path $PWD "TestResults/phase4/$sha"
$archives = Join-Path $out 'archives'
$failedTests = @()
git fetch --no-tags https://github.com/paolosalvatori/ServiceBusExplorer.git '+refs/tags/*:refs/upstream-release-tags/*'
foreach ($target in 'net472', 'net11.0-windows') {
    $arch = if ($target -eq 'net472') { 'anycpu' } else { 'win-x64' }
    $lane = Join-Path $out "$target-$arch"
    $env:SBE_ARTIFACTS_ROOT = Join-Path $lane 'build'
    $env:NUGET_PACKAGES = Join-Path $lane 'nuget'
    ./tools/release/Build-ReleaseLane.ps1 -Target $target -Commit $sha -Version 1.2.3 -OutputDirectory $archives
    try {
        ./tools/release/Test-ReleaseLane.ps1 -Target $target -Version 1.2.3 -ResultsDirectory (Join-Path $lane 'trx')
    } catch {
        $failedTests += $target
        Write-Warning $_
    }
}
./tools/release/Test-PackageSelection.ps1 -ArchiveDirectory $archives -OutputDirectory (Join-Path $out 'packages') -Commit $sha -Version 1.2.3
. ./tools/release/ReleaseAsset.ps1
$env:SOURCE_SHA = $sha
foreach ($target in 'net472', 'net11.0-windows') {
    $asset = Get-ReleaseAsset -Target $target -Version 1.2.3 -Commit $sha
    $zip = Get-VerifiedReleaseZip (Get-ChildItem "$archives/*.zip").FullName $asset.FileName
    ./tools/release/Test-InstalledArtifact.ps1 -ZipPath $zip.FullName -Target $target -ExpectedVersion 1.2.3 -EvidenceDirectory (Join-Path $out "installed/$target")
}
if ($failedTests) { throw "Test failures in $($failedTests -join ', '). See the lane TRXs." }
```

[Build and publish commands](../../tools/release/Build-ReleaseLane.ps1) · [Full suites, retry and isolated filters](../../tools/release/Test-ReleaseLane.ps1) · [Two input orders](../../tools/release/Test-PackageSelection.ps1) · [Chocolatey pack, file inspection and WinGet validation](../../tools/release/New-DistributionPackage.ps1) · [Installed desktop verifier](../../tools/release/Test-InstalledArtifact.ps1)

## Support and outstanding checks

| Workflow or environment | Evidence and release decision | Owner, environment and next action |
| --- | --- | --- |
| Framework listener and normal-contrast theme | Both isolated checks passed on this candidate, as did both full Framework runs. The earlier isolated theme failure is recorded in the previous handoff. | WinForms Engineer and Tester retain the isolated cases in the Windows suite to catch recurrences. |
| Framework desktop and .NET 11 pilot | Use the verified combinations above. The pilot requires the x64 Desktop Runtime. | Maintainer and Tester: designate a minimum serviced Windows client build and any Server Desktop claim. On each proposed minimum image, extract the indicated ZIP, start the main window, message form and listener, and complete a broker sign-in. |
| Native x86, other pilot architectures and emulation | The Framework ZIP includes an x86 broker DLL. The pilot rehearsal produces only a native x64 artifact. | Maintainer selects any additional supported architecture. Tester runs the matching package and broker sign-in on native x86 or Arm64, or in the explicitly selected emulation environment, and records the measured process architecture and runtime. |
| Visual Studio designer | Phase 2 verified 16 screenshots across light/dark and 96/144 DPI. The Visual Studio designer round trip is pending. | WinForms Engineer: on Windows with the Visual Studio IDE, .NET desktop workload and SDK 11, open `Forms/ParameterForm.cs` in the pilot designer, save, close, reopen, and inspect the controls and the `ParameterForm.resx` icon. |
| WCF Relay and Hybrid Connections | Framework retains WCF Relay. Service Bus SOAP replay and the emulator provide separate, offline evidence. | Azure Engineer and Relay peer owner: on a disposable Relay namespace, discover the WCF Relay from the Framework UI, exchange a marked request and reply, verify inspector output, stop and restart. Repeat the exchange, disconnect and restart using a separate Hybrid Connections sender/listener pair. |
| Service Bus and Entra | Phase 3 exercised queue/topic/session operations on the emulator. Live UI sign-in, sign-out, cancellation and permissions remain open. | Tester and tenant owner: use a disposable identity, authorized test queue and denied identity. Exercise broker and system-browser success, dismissal, denial and retry from both the main window and listener. Verify focus, local sign-out and queue access on both distributions. |
| Event Hubs and checkpoints | Use Framework for Manage-SAS-only administration. Offline checkpoint tests cover retry and exclusive restart. | Azure Engineer: on a disposable Event Hubs namespace with Manage SAS and no ARM credentials, exercise hub/group administration and compare partition IDs on Framework. Read marked events on the pilot, restart and verify the next offset and persisted group. [#941](https://github.com/paolosalvatori/ServiceBusExplorer/issues/941) |
| Notification Hubs and Event Grid | Phase 3 exercised both editors with the SDKs offline. | Azure Engineer: on a designated test registration, run GET/update/GET and check template, handle and tags. On a disposable Event Grid namespace topic, publish a unique ID and verify the ID and payload at an authorized subscription or webhook. |
| External add-ins | Phase 3 loaded the original independently compiled inspector and generator on Framework. Direct pilot loading failed. | Maintainer: retain the Framework route or agree a modern contract. If a modern route is proposed, .NET and WinForms Engineers must run an externally built generator and inspector through the configured loader, send/receive a marker and verify both callbacks. |

The [Phase 1 baseline](https://github.com/paolosalvatori/ServiceBusExplorer/issues/944#issuecomment-7358259117), [Phase 2 designer and screenshots](net11-phase-2.md) and [Phase 3 parity and rollback evidence](net11-phase-3.md) record the preceding checks. Resource cleanup has its own tracker in [#947](https://github.com/paolosalvatori/ServiceBusExplorer/issues/947).

## Rehearsal versus publication

The .NET 11 rehearsal builds target-specific packages but does not publish them. The tag-driven Framework release keeps its existing Chocolatey template, stable MSIX packaging and WinGet submission. The rehearsal packaging helper uses a separate template under tools/release. Switching production to the new ZIP and digest contract requires changing its publisher and WinGet consumer together.

## Changed files

The following paths comprise the Phase 4 changes at the tested commit relative to its Phase 3 parent. Reproduce the list with `git diff --name-only e2b5fa3...1aa040f`.

```text
.github/workflows/build-test.yml
.github/workflows/handle-pull-request.yml
.github/workflows/handle-tag.yml
.github/workflows/publish.yml
.github/workflows/winget-submission.yml
.gitignore
README.md
docs/migration/net11-phase-3.md
docs/migration/net11-phase-4.md
src/Common/Common.csproj
src/Common/Pilot/DesktopMessage.cs
src/Common/Pilot/DesktopMessageFile.cs
src/Directory.Build.props
src/NotificationHubs/NotificationHubs.csproj
src/ServiceBusExplorer.Pilot.Tests/Phase3MessageFileTests.cs
src/ServiceBusExplorer.Tests/AssemblyVersionShould.cs
src/ServiceBusExplorer.Tests/Forms/ThemeReviewTests.cs
src/ServiceBusExplorer.Tests/ServiceBusExplorer.Tests.csproj
src/ServiceBusExplorer/App.config
src/ServiceBusExplorer/ServiceBusExplorer.csproj
src/ServiceBusExplorer/ServiceBusExplorer.nuspec
tools/release/Build-ReleaseLane.ps1
tools/release/New-DistributionPackage.ps1
tools/release/New-ReleaseZip.ps1
tools/release/ReleaseAsset.ps1
tools/release/Test-InstalledArtifact.ps1
tools/release/Test-PackageSelection.ps1
tools/release/Test-ReleaseLane.ps1
```
