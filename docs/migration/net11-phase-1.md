# Phase 1 handoff for the Windows desktop migration

**30 November 2026 · `feat/net11-phase-1` · `4e2b3551308842d933c9b55eced172366da4bc6d`**

**Begin Phase 2 as a side-by-side fork pilot.** The Framework rollback ZIP opened the main window under a fresh Windows profile, and the retained binaries and test results give the pilot a comparison point. Two desktop checks failed on the same Framework binaries that passed the first suite. Keep both tests enabled and compare candidate results against the individual Framework runs before claiming listener or theme parity.

## Baseline and rollback artifact

The build used the tracked source and package versions at the baseline SHA above. The only working change at intake was in the README.

| Windows check | Result |
| --- | --- |
| Build environment | Windows x64, build 26320.10022. .NET SDK 11.0.100, MSBuild 18.12.2 and .NET Framework 4.8.1. The application targets `net472`. |
| Framework Release restore and build | **Passed.** Nine projects built with file and informational version 1.2.3. One existing MSB3884 warning for the missing `MinimumRecommendedRules.ruleset`, zero errors. The build used fresh Release output directories. |
| First full suite | **Passed.** 946 discovered, 946 executed, 946 passed, 0 failed, 0 skipped. The listener test and both dialog-button theory rows passed in this run. |
| Isolated listener, then immediate retry | **Failed both times.** Each run discovered and executed 1 test, 0 passed, 1 failed, 0 skipped. Both reported a zero window handle. |
| Full suite after isolated failures | **Failed.** 946 discovered and executed, 944 passed, 2 failed, 0 skipped. The listener failure recurred, and the normal-contrast dialog-button test failed when restoring light appearance. |
| Isolated dialog-button theory | **Failed on normal contrast.** 2 discovered and executed, 1 passed (high contrast), 1 failed (normal contrast), 0 skipped. |
| Complete rollback ZIP and extraction | **Passed.** 82 files, 7 directories, 35,654,504 uncompressed bytes. All file hashes matched the original Release output and fresh extraction, including the EXE, configuration and native broker DLLs for x86, x64 and Arm64. The EXE reports file version 1.2.3. |
| Packaged EXE in a disposable Windows profile | **Passed.** The executable from a fresh extraction opened the visible `Service Bus Explorer` main window under a newly loaded standard-user profile and exited normally with code 0. The verifier confirmed cleanup. |

**ZIP SHA-256** `C5BC45966762958F03C05EE4442B484B8555332307A5F48D12DC4C9748EAC9D9` (12,773,685 bytes).

The rollback archive is `ServiceBusExplorer-4e2b35513088-net472-anycpu-1.2.3.zip`. The archive and raw test evidence are retained locally.

## What failed in the desktop tests

The follow-up runs used an interactive Windows desktop and the same Release binaries and version metadata. The listener test uses a real WinForms listener and a synthetic credential. Both isolated runs and the full rerun reported `Did not expect requestedHandle to be equal to 0`. The stack points to line 739, alongside the test’s nonzero-handle and owner-equality assertions. The test PDB identifies the checked-out source. The exact event sequence that left a handle at zero is unresolved. **Tester and WinForms Engineer** can distinguish handle creation from credential timing by recording the listener handle at creation, at the credential callback and after `Application.DoEvents()` in a repeat on an interactive desktop. [Listener test](../../src/ServiceBusExplorer.Tests/Helpers/ServiceBusHelperEntraTests.cs)

The other failing case was `DialogButtons_PreserveHoverPressedFeedbackAndRestoreLightAppearance(highContrast: False)`. The test expected `ControlText` after returning to light appearance and observed RGB (232, 235, 240), the normal dark palette’s text color. The same row failed when only its two theory cases were selected. Its high-contrast row passed. **WinForms Engineer and Tester** can record the button’s foreground at the light transition and after mouse enter/leave in a fresh profile to locate where the dark color survives. These are Framework observations. [Theme test](../../src/ServiceBusExplorer.Tests/Forms/ThemeReviewTests.cs)

## Compatibility decisions

The fork owner chose `net11.0-windows` for an opt-in Windows pilot and retained `net472` for comparison and rollback. Upstream maintainers have discussed .NET 10 and asked for functional and visual parity. They own upstream adoption. The fork can gather that evidence without reopening its pilot target. [Fork tracker #944](https://github.com/paolosalvatori/ServiceBusExplorer/issues/944) · [Upstream .NET 10 discussion](https://github.com/paolosalvatori/ServiceBusExplorer/issues/863#issuecomment-4152914424) · [Parity request](https://github.com/paolosalvatori/ServiceBusExplorer/issues/863#issuecomment-4153122939)

| Area | Established on this revision | Open decision, owner and smallest deciding test |
| --- | --- | --- |
| Windows versions | The README lists Windows 10 or later and Framework 4.6.2. The app config also declares 4.6.2, while the compiled project targets 4.7.2. CI uses Windows Server 2022. The baseline covers one Windows client build. | **Fork maintainer @larrycaw** sets the minimum supported client edition/build and decides whether Server Desktop is included. **WinForms Engineer and Tester** open the main form, message form and listener and complete one broker sign-in on the oldest claimed Windows 10 edition/build and Windows 11. Repeat on Server Desktop if claimed. Check the runtime’s edition and servicing limits before recording a support floor. [README](../../README.md) · [App project](../../src/ServiceBusExplorer/ServiceBusExplorer.csproj) · [.NET 11 Windows support](https://github.com/dotnet/core/blob/main/release-notes/11.0/supported-os.md#windows) |
| Architectures and deployment | The solution lists Any CPU and x86. The app selects AnyCPU even in its x86 configurations. The WinGet workflow labels the first ZIP x64. Broker native assets have architecture-specific directories. These describe build and packaging behavior. | **@larrycaw** selects the RIDs, any emulation guarantee and framework-dependent or self-contained delivery. **DevOps Engineer and Tester** extract one matching ZIP on each proposed native x64, x86 or Arm64 system, check process architecture, open the app and complete broker sign-in. For framework-dependent delivery, verify the matching Desktop Runtime. Exercise emulation separately if advertised. [Solution](../../src/ServiceBusExplorer.slnx) · [WinGet selection](../../.github/workflows/winget-submission.yml) · [Chocolatey payload](../../src/ServiceBusExplorer/ServiceBusExplorer.nuspec) |
| WCF Relay | Relay discovery uses the legacy namespace manager. The test UI constructs WCF bindings and opens channels. Hybrid Connections use a different protocol. The Framework lane retains the current WCF workflow. | **@larrycaw** chooses a retained Framework distribution, an isolated Framework helper or an explicit support change. **Azure Engineer**, with a WCF peer owner, discovers a disposable Relay in the UI, exchanges one marked request/reply with the existing peer and observes the inspector. Check that opening an ordinary queue does not initialize WCF. Verify Hybrid Connections with a separate sender/listener pair if claimed. [Relay discovery](../../src/Common/WindowsAzure/ServiceBusRelay.cs) · [Relay test UI](../../src/ServiceBusExplorer/Controls/TestRelayControl.cs) · [Isolation issue #942](https://github.com/paolosalvatori/ServiceBusExplorer/issues/942) |
| SAS-only Event Hubs administration | Hub and consumer-group management and partition discovery use `NamespaceManager`. Existing SAS-only operators can have Manage claims without an Entra management token or Azure RBAC. ARM requires a different credential and permission set. | **@larrycaw** owns the support guarantee. **Azure Engineer** exercises the proposed adapter on a disposable namespace with a saved Manage SAS connection and no management-plane sign-in. List, create, update and delete a test hub and group where supported, then compare partition IDs and metadata to Framework. Check an optional ARM path separately. [Hub](../../src/Common/WindowsAzure/ServiceBusEventHub.cs) · [Group](../../src/Common/WindowsAzure/ServiceBusConsumerGroup.cs) · [Partition](../../src/Common/WindowsAzure/ServiceBusPartition.cs) · [SAS management issue #941](https://github.com/paolosalvatori/ServiceBusExplorer/issues/941) |
| External inspectors and generators | The public brokered-message interfaces expose legacy `BrokeredMessage`. The main form resolves configured type names, checks interfaces and instantiates add-ins. The staged Event Hubs port already requires older EventData add-ins to rebuild against `EventDataEnvelope`. | **@larrycaw** selects binary compatibility, a documented rebuild contract or Framework hosting. **.NET and WinForms Engineers** compile an external inspector and generator against the baseline, save their hashes and configured type names, then load the same DLLs through both apps. Generate one marked message and verify the inspector’s observable change. Test a rebuilt pair or Framework route separately if the original DLLs fail. Repeat for any Event Hubs contract promised. [Inspector](../../src/Common/Helpers/IBrokeredMessageInspector.cs) · [Generator](../../src/Common/Helpers/IBrokeredMessageGenerator.cs) · [Configuration loader](../../src/ServiceBusExplorer/Forms/MainForm.cs) · [Event Hubs contract decision](../../docs/sdk-migration-decisions.md) |

The assessed revision was `49535050cf0a80816d705c1d26dde5254b4c78f5`. Comparing it with the baseline found identical `src` and `.github/workflows` trees. The solution has four `net472` projects (desktop, Common, NotificationHubs and tests) and five `netstandard2.0` libraries. The fork pins `Azure.Messaging.ServiceBus` 7.21.0 and `WindowsAzure.ServiceBus` 7.0.1. The older upstream comparison in #944 used 7.20.1 for the modern package. The migration plan is available at the historical commit linked below. Its editor smoke test and failed retarget are historical results. [Assessed plan](https://github.com/larrycaw/ServiceBusExplorer/blob/ffcadfc4ba8e47f775f91a8afb1908b96c821074/docs/migration/dotnet-11.md) · [Current package pins](../../src/Directory.Packages.props)

## Reproducing the baseline

From the repository root on a Windows desktop, use a fresh results directory and match the test version to the build.

```powershell
$solution = 'src/ServiceBusExplorer.slnx'
$tests = 'src/ServiceBusExplorer.Tests'
$results = Join-Path ([IO.Path]::GetTempPath()) ('sbe-phase1-' + [guid]::NewGuid())
$env:FILE_VERSION = '1.2.3'
dotnet --info
dotnet restore $solution
dotnet list $solution package --include-transitive --no-restore
dotnet build $solution -c Release --no-restore -p:InformationalVersion=1.2.3 -p:FileVersion=1.2.3
dotnet test $solution -c Release --no-build --no-restore --logger trx --results-directory (Join-Path $results 'full-suite')
dotnet test $tests -c Release --no-build --no-restore --filter FullyQualifiedName~QueueListenerWindowOwnsWorkerSignInAndRestoresMainOnClose --logger trx --results-directory (Join-Path $results 'isolated-listener')
dotnet test $tests -c Release --no-build --no-restore --filter FullyQualifiedName~QueueListenerWindowOwnsWorkerSignInAndRestoresMainOnClose --logger trx --results-directory (Join-Path $results 'isolated-listener-retry')
dotnet test $tests -c Release --no-build --no-restore --logger trx --results-directory (Join-Path $results 'full-suite-rerun')
dotnet test $tests -c Release --no-build --no-restore --filter FullyQualifiedName~DialogButtons_PreserveHoverPressedFeedbackAndRestoreLightAppearance --logger trx --results-directory (Join-Path $results 'isolated-theme')
```

Package the complete `src/ServiceBusExplorer/bin/Release` directory, then extract it to a fresh directory. Compare relative paths, file lengths and SHA-256 hashes before launching the extracted executable under a disposable standard-user profile.

Emulator and live Azure checks, native architecture coverage, modern WinForms and designer checks, and clean-machine installation remain pending for later phases.
