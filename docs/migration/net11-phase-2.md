# Phase 2 handoff for the Windows desktop pilot

The opt-in project is `src/ServiceBusExplorer/ServiceBusExplorer.Pilot.csproj`. The existing solution continues to select the Framework application and its test suite. The stack is based on the Phase 1 handoff at `5ff415a75ee5a57abfb5e6a091eebf8670b4bbe5` on `feat/net11-phase-1`. The Phase 1 rollback binaries come from `4e2b3551308842d933c9b55eced172366da4bc6d`. [Phase 1 handoff](net11-phase-1.md)

**Tested product revision** `cf7d3a6ae92a788d6c96d26cb87f3c736f9a0161`. Use `git diff --name-status 5ff415a cf7d3a6` to list the 45 changed product and test files. The subsequent documentation commit adds this handoff and the screenshots.

## Handoff decision

| Criterion | Result | Evidence |
| --- | --- | --- |
| 1. Release build, dependencies and rollback | **Passed** | The pilot and Framework restored with NuGet audit enabled, built in sequence and published to distinct locations. Both EXEs opened responsive main windows from their build directories and exited with code 0. All 60 files in the pilot build payload retained their hashes through the Framework build. |
| 2. Desktop controls, screenshots and designer | **Pending** | The normal pilot menu opened both windows. Editor resources, chart points, editable property and all 16 screenshots passed. **WinForms Engineer** needs a Windows host with the Visual Studio IDE and .NET desktop workload to open `Forms/ParameterForm.cs` in the pilot designer, save, close, reopen and verify the controls and `ParameterForm.resx` icon. This host has Visual Studio Build Tools only. |
| 3. Framework suite and isolated regressions | **Passed for execution and investigation** | Both full suites passed 945/946. Listener ownership failed in isolation. The dialog-button theory passed both rows. Both tests remain enabled. No new Framework failure remained. The opt-in modern regression suite passed 7/7. |

**Independent Reviewer verdict — REJECT full acceptance, ready for a pilot handoff.** The second review closed both connected-mode findings and verified the high-DPI layout. The remaining acceptance item is the Visual Studio designer round-trip. The supplementary JetBrains Rider 2026.3 check opened `ParameterForm` and loaded its designer model; the save and reopen steps are pending.

Raw evidence is retained in the Phase 2 worktree under `TestResults/phase2/candidate-cf7d3a6/`. It includes `commands.txt`, restore/build/publish logs, package graphs, SHA-256 manifests, launch evidence and the five TRX files. The `TestResults/phase2/ui-driver/` directory contains the offline fixture and its exact capture commands. The [screenshots](net11-phase-2/) are included with this handoff.

## Pilot scope

The pilot uses the application's `Program.Main`, shared `MainForm` constructor, desktop designer, dashboard, message editor and listener control. Use **Actions → Open message editor** or **Actions → Open queue listener** to inspect the controls offline. **File → Connect** accepts a Service Bus connection string. Connected queue actions use the modern Azure SDK for queue discovery, peek, send and listening. Live operations were outside the offline evidence collected here.

The pilot has a smaller command set than the Framework build. Saved namespace connections, interactive Entra sign-in, legacy inspectors and generators, WCF Relay, SAS-only Event Hubs administration and other service explorers remain available through the Framework executable. The queue pilot does not establish feature parity or change the support decision recorded in Phase 1.

## Build outputs and packages

| Path relative to `src/ServiceBusExplorer/` | Framework | Pilot |
| --- | --- | --- |
| Intermediate | `obj/Release/` | `obj/Pilot/Release/net11.0-windows/` |
| Executable | `bin/Release/ServiceBusExplorer.exe` | `bin/Pilot/Release/net11.0-windows/ServiceBusExplorer.exe` |
| Publish directory | `bin/Release/publish/` | `bin/Pilot/Release/net11.0-windows/publish/` |

Both application assets files resolve `Microsoft.Extensions.Caching.Memory` 6.0.3. Only the Framework graph includes `WindowsAzure.ServiceBus` 7.0.1. The pilot consumes EventGridExplorerLibrary, EventHubs, Relay, ServiceBus and Utilities through their existing `netstandard2.0` projects. The desktop project selects the appropriate references for each target. Both restores use NuGet audit, and both Release builds retain the existing MSB3884 warning for `MinimumRecommendedRules.ruleset`.

## Reproduce the two builds

Run from the repository root on Windows with the .NET 11 SDK and Windows Desktop Runtime. The verification host ran Windows 11 x64 build 26320, SDK 11.0.100, and Desktop Runtime 11.0.0.

```powershell
$env:FILE_VERSION = '1.2.3'
$pilot = 'src/ServiceBusExplorer/ServiceBusExplorer.Pilot.csproj'
$solution = 'src/ServiceBusExplorer.slnx'
$tests = 'src/ServiceBusExplorer.Tests'
$results = Join-Path $PWD 'TestResults/phase2/candidate-cf7d3a6'
New-Item -ItemType Directory -Force $results | Out-Null

dotnet restore $pilot
dotnet build $pilot -c Release -f net11.0-windows --no-restore -p:InformationalVersion=1.2.3 -p:FileVersion=1.2.3
dotnet list $pilot package --include-transitive --no-restore
dotnet restore $solution
dotnet build $solution -c Release --no-restore -p:InformationalVersion=1.2.3 -p:FileVersion=1.2.3
dotnet test $tests -c Release --no-build --no-restore --logger 'trx;LogFileName=full.trx' --results-directory $results
dotnet test $tests -c Release --no-build --no-restore --filter 'FullyQualifiedName~QueueListenerWindowOwnsWorkerSignInAndRestoresMainOnClose' --logger 'trx;LogFileName=listener.trx' --results-directory $results
dotnet test $tests -c Release --no-build --no-restore --filter 'FullyQualifiedName~DialogButtons_PreserveHoverPressedFeedbackAndRestoreLightAppearance' --logger 'trx;LogFileName=theme.trx' --results-directory $results
dotnet test $tests -c Release --no-build --no-restore --logger 'trx;LogFileName=full-rerun.trx' --results-directory $results
```

The pilot has a separate regression project. Run it explicitly.

```powershell
dotnet restore src/ServiceBusExplorer.Pilot.Tests
dotnet test src/ServiceBusExplorer.Pilot.Tests -c Release --no-restore -p:FileVersion=1.2.3 -p:InformationalVersion=1.2.3 --logger 'trx;LogFileName=pilot-regressions.trx' --results-directory $results
```

The following commands published the two already built executables to the directories listed above.

```powershell
dotnet publish $pilot -c Release -f net11.0-windows --no-build --no-restore -p:FileVersion=1.2.3 -p:InformationalVersion=1.2.3
dotnet publish src/ServiceBusExplorer/ServiceBusExplorer.csproj -c Release -f net472 --no-build --no-restore -p:FileVersion=1.2.3 -p:InformationalVersion=1.2.3
```

## Desktop verification

The direct-launch check starts each executable from its Release directory after building both targets. The pilot navigation check invokes the two Actions menu items on the running application and verifies the native child windows **Repair and Resubmit Message** and **Queue Listener**.

The offline comparison opens the production message form with the same JSON body on both targets. It reads the six FastColoredTextBox marker colors, edits `MessageId` using the property grid's in-place text editor and verifies that the model now contains `edited-in-grid`. The listener fixture hosts the production `ListenerControl` and sends two measurements through its statistics update method. It verifies that the listener chart contains the samples. Windows Graphics Capture records the composited window by handle.

The Framework window uses Windows DPI virtualization. With the monitor at 150%, Windows composites its 96-DPI content at 144 DPI. The pilot renders natively at 144 DPI. The screenshots below use the same input and theme at each physical monitor setting. The host returned to its original 100% setting after capture.

| View | Framework light | Pilot light | Framework dark | Pilot dark |
| --- | --- | --- | --- | --- |
| Message, 100% | [PNG](net11-phase-2/Framework-Light-96dpi-message.png) | [PNG](net11-phase-2/Pilot-Light-96dpi-message.png) | [PNG](net11-phase-2/Framework-Dark-96dpi-message.png) | [PNG](net11-phase-2/Pilot-Dark-96dpi-message.png) |
| Listener, 100% | [PNG](net11-phase-2/Framework-Light-96dpi-listener.png) | [PNG](net11-phase-2/Pilot-Light-96dpi-listener.png) | [PNG](net11-phase-2/Framework-Dark-96dpi-listener.png) | [PNG](net11-phase-2/Pilot-Dark-96dpi-listener.png) |
| Message, 150% | [PNG](net11-phase-2/Framework-Light-144dpi-message.png) | [PNG](net11-phase-2/Pilot-Light-144dpi-message.png) | [PNG](net11-phase-2/Framework-Dark-144dpi-message.png) | [PNG](net11-phase-2/Pilot-Dark-144dpi-message.png) |
| Listener, 150% | [PNG](net11-phase-2/Framework-Light-144dpi-listener.png) | [PNG](net11-phase-2/Pilot-Light-144dpi-listener.png) | [PNG](net11-phase-2/Framework-Dark-144dpi-listener.png) | [PNG](net11-phase-2/Pilot-Dark-144dpi-listener.png) |

## Regression investigation

The final Framework runs used `FILE_VERSION=1.2.3`. Both full suites passed 945/946 with zero skips. The listener ownership test failed in both full runs and in isolation (0/1) with the zero-handle assertion observed in Phase 1. Both dialog-button contrast cases passed in both final suites and in isolation (2/2). Phase 1 recorded 946/946 and 944/946 on its two full runs.

The following regressions were found and fixed during Phase 2.

- The Framework assembly-version test initially included new import-only project files and failed while reading their XML. It now checks the projects in the retained Framework solution. The original version assertions remain enabled.
- On `4c39373`, the first suite and rerun both passed 918/946. Short `System.Drawing` type names in the new editor color resources failed to load on Framework. The resource entries now use a fully qualified assembly name. All 38 message resubmission cases passed in the focused retest. At `739c4d2`, the suites passed 944/946 and 945/946.
- Independent review found that a repeated send could reuse a previously edited body, and that reconnecting could dispose a client still owned by an editor or listener. The corrected send path prepares a fresh outbound message. Connection changes now recheck window ownership after queue discovery. Pilot tests exercise failed retries, unchanged structured AMQP bodies, and delayed reconnects. An additional layout test resizes the form and both splitter panels after the 150% screenshots exposed clipped controls.

## Rollback

The retained Phase 1 ZIP is `ServiceBusExplorer-4e2b35513088-net472-anycpu-1.2.3.zip`. Its SHA-256 was reverified as `C5BC45966762958F03C05EE4442B484B8555332307A5F48D12DC4C9748EAC9D9`. Extract it to its own directory and start `ServiceBusExplorer.exe`. The evidence host retains the ZIP in the Phase 1 checkout under `TestResults/net11-phase1-4e2b35513088-20261130-044327/`.
