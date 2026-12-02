# Phase 3 Windows desktop compatibility handoff

Phase 3 of [#944](https://github.com/paolosalvatori/ServiceBusExplorer/issues/944) starts at the [Phase 2 handoff](net11-phase-2.md), `d51892f50cebf3e0d0641d27c855d04502c0affd`. The rollback reference is the original `net472` Release ZIP from `4e2b3551308842d933c9b55eced172366da4bc6d`. Both desktop targets continue to build in isolation. Deferred resource cleanup is tracked separately in [#947](https://github.com/paolosalvatori/ServiceBusExplorer/issues/947).

**Tested product revision** `aa7b25e07de231970002fb1c5d2d11e53ba21e2f` on `feat/net11-phase-3`. The documentation commit adds this handoff, the emulator configuration and the screenshot. List the 60 changed product and fixture files with `git diff --name-status d51892f aa7b25e`.

**Independent Reviewer approved the source handoff and rejected full Phase 3 acceptance.** Security approved the saved Entra settings and local credential-cache fix. The live rows below require a designated disposable Azure environment, identity or external peer.

| Upstream #944 criterion | Status |
| --- | --- |
| Relay routes and external add-ins | **Pending.** The unchanged external DLLs passed on Framework. Live WCF Relay and Hybrid Connections exchanges remain outstanding. |
| Messaging workflows and sign-in | **Pending.** Service Bus emulator and offline SDK/desktop checks passed. Cloud identity, live Event Hubs, Notification Hubs and Event Grid checks remain outstanding. |
| Saved settings, message exports and checkpoints through rollback | **Passed** for the recorded fixtures and format limits. |

## Release verification

| Check on the tested revision | Result |
| --- | --- |
| Pilot and Framework Release restore/build | **Passed.** No NuGet restore warnings. Both builds retained the existing MSB3884 warning for the missing ruleset. The two responsive main windows launched from their own output paths and exited with code 0. |
| Framework full suite and rerun | **946/948**, then **947/948**, with zero skips. Listener ownership failed on both runs. Normal-contrast dialog-button theme restoration also failed on the first run. These match the two Phase 1 failure signatures. |
| Isolated desktop tests | Listener ownership **0/1**. Dialog-button theme **1/2**, with high contrast passing. Both tests remain enabled. |
| Pilot regression suite | **40/40**, zero skips. This includes file compatibility, conditional registration updates, Event Grid publishing, and saved Entra browser-mode and local sign-out behavior. |

## Compatibility results

| Workflow | Result and evidence | Remaining acceptance check |
| --- | --- | --- |
| WCF Relay and Hybrid Connections | **Pending.** The retained Framework distribution provides the existing WCF Relay UI. The SOAP replay checks below exercise messages queued on Service Bus. | **Azure Engineer and Relay peer owner:** on a disposable Relay namespace, discover a WCF Relay, send a marked request, verify the peer reply and inspector, then stop and restart. Repeat with a separate Hybrid Connections sender/listener pair, including disconnect and restart. |
| External message inspectors and generators | **Passed on the retained Framework route.** Two independently compiled add-in DLLs loaded from the original desktop application's configuration. The generator set the expected ID/body; the inspector set the marker to 41 before send and 42 after receive. **Failed on direct pilot loading:** those unchanged DLLs depend on the old public interfaces and `Microsoft.ServiceBus`. | Run existing binaries with the Framework executable. A native modern external add-in contract or cross-process host remains a maintainer decision. [Reproducible add-in and replay fixture](../../src/Phase3.CompatibilityFixture/run.ps1) |
| Service Bus queues, topics and sessions | **Passed on the local Microsoft emulator** for the tested queue send/peek/settlement, topic send and subscription peek/abandon/redelivery/complete paths. The original Framework desktop displayed the marked queue and subscription messages in its peek and receive grids. The pilot UI browsed a held session while an independent receiver renewed its lock and completed its original delivery. Explicit session receive used the chosen session. An independent peer decoded both AMQP and WCF-origin traffic sent by Framework and pilot. | The emulator validates these data-plane operations with synthetic credentials. Live identity and permission checks are listed below. |
| SAS-only Event Hubs administration and checkpoints | **Passed offline** for checkpoint compatibility. A Framework file seeded offset 10. A successful callback advanced to 20. A failed callback left 20 on disk. Restart requested the next event strictly after 20 and committed 30; the Framework reader reopened the file with the other group and lease metadata intact. | **Azure Engineer:** use a disposable Event Hubs namespace and the existing Manage SAS, without ARM credentials. Check hub/group administration and partition IDs using the retained Framework route. Exercise the pilot reader against marked events and verify resume offsets across a real restart. Tracked in [#941](https://github.com/paolosalvatori/ServiceBusExplorer/issues/941). |
| Notification Hubs and Event Grid | **Passed offline** through both desktop editors and real SDKs. Both loaded registration `123456789`, changed `{"order":1}` to `{"order":2}`, sent the conditional update and reopened the result with the registration name, token and tags intact. The Event Grid dialogs produced CloudEvents with the same source, type and typed JSON data. The Framework SDK posted to a disposable HTTP receiver; the pilot test captured its SDK POST. | **Azure Engineer:** use a designated test registration to perform a live GET/update/GET. Publish a new unique marker to a disposable namespace topic and verify its ID and payload at the authorized subscription or webhook. |
| Sign-in and UI lifecycle | **Passed locally** for the observed listener ownership/cancellation and start/stop paths. An idle receive was canceled. The real pilot listener started and stopped twice and restored the main window as the authentication owner. An in-flight editor send received its cancellation token while the emulator was paused. Once the broker resumed the form reported cancellation, reset its button and successfully retried the same body. On a separate cold connection the operation did not complete within 15 seconds while the broker remained unresponsive. Real Azure authentication remains **pending**. | **Tester and tenant owner:** exercise broker and system-browser success, dismissal, access denied, and retry from both the main window and listener using a disposable identity. Verify that prompts return focus to the originating window. |
| Saved data and rollback | **Passed** for the tested copies of application/roaming settings, message exports and checkpoints. On the normal pilot executable, **File → Open message file** loaded the historical AMQP-text and WCF display exports. The property grid changed their Label; **Save** wrote new copies. The original Framework binary reopened the display bodies, message IDs, correlation ID, typed count 42 and two-minute TTL. Changing the theme in the pilot persisted Dark and preserved an unknown setting. | Framework JSON stores the historical display representation. Use the pilot's `.amqp` archive to preserve complete AMQP Data/Value/Sequence wire sections; the retained application reopens the Framework JSON format. |

The [pilot message editor screenshot](phase3/pilot-message-rollback.png) shows the historical file reopened after the pilot saved it. The Label is `after`, the typed count is 42 and the TTL is two minutes.

The independent emulator peer exposed one data regression: WCF replay to a different destination retained the old SOAP `To` header. The pilot now retargets the recognized envelope. The original Framework decoder observed `sb://localhost/p3-framework`, the expected action/body and typed properties on both senders. The normal desktop startup also exposed a Framework-only WCF configuration section that prevented theme changes. The pilot now generates its application configuration from the shared source while omitting that section; editing a historical mapped configuration retains its WCF settings.

The pilot also restores the browser preference from named Entra profiles and offers local sign-out to clear cached credentials. The regression tests cover both values of `Entra.SystemBrowserOnly`. Real tenant authentication remains a separate manual check.

## Retained evidence

The full run is in `TestResults/phase3/candidate-aa7b25e/` in the Phase 3 worktree. It contains the five TRX files, resolved package graphs, output hashes, exact commands, and executable launch records. `emulator-final.log` and `replay-final.log` are the repeat checks at the final revision. `TestResults/phase3/desktop-flow/final-rollback.log` records the historical reader's verification after the actual pilot file-dialog run. The handoff bundle is `TestResults/phase3/phase3-evidence-aa7b25e.zip`.

The emulator and SQL Server containers were stopped after verification. The private WSL distribution `Sbe944-Phase3` is stopped and its disk remains registered on the evidence host.

## Reproduce on Windows

Run from the repository root with SDK 11.0.100 and a Windows Desktop Runtime 11 installation. Use a fresh results directory. The version variable matches the assembly metadata used for the Release builds.

```powershell
$env:FILE_VERSION = '1.2.3'
$pilot = 'src/ServiceBusExplorer/ServiceBusExplorer.Pilot.csproj'
$solution = 'src/ServiceBusExplorer.slnx'
$tests = 'src/ServiceBusExplorer.Tests'
$pilotTests = 'src/ServiceBusExplorer.Pilot.Tests'
$out = Join-Path $PWD 'TestResults/phase3/candidate-aa7b25e'
New-Item -Type Directory -Force $out | Out-Null
dotnet restore $pilot
dotnet build $pilot -c Release -f net11.0-windows --no-restore -p:FileVersion=1.2.3 -p:InformationalVersion=1.2.3
dotnet restore $solution
dotnet build $solution -c Release --no-restore -p:FileVersion=1.2.3 -p:InformationalVersion=1.2.3
dotnet list $pilot package --include-transitive --no-restore
dotnet list src/ServiceBusExplorer/ServiceBusExplorer.csproj package --include-transitive --no-restore
dotnet test $tests -c Release --no-build --no-restore --logger 'trx;LogFileName=full.trx' --results-directory $out
dotnet test $tests -c Release --no-build --no-restore --filter 'FullyQualifiedName~QueueListenerWindowOwnsWorkerSignInAndRestoresMainOnClose' --logger 'trx;LogFileName=listener.trx' --results-directory $out
dotnet test $tests -c Release --no-build --no-restore --filter 'FullyQualifiedName~DialogButtons_PreserveHoverPressedFeedbackAndRestoreLightAppearance' --logger 'trx;LogFileName=theme.trx' --results-directory $out
dotnet test $tests -c Release --no-build --no-restore --logger 'trx;LogFileName=full-rerun.trx' --results-directory $out
dotnet restore $pilotTests
dotnet test $pilotTests -c Release --no-restore -p:FileVersion=1.2.3 -p:InformationalVersion=1.2.3 --logger 'trx;LogFileName=pilot.trx' --results-directory $out
```

For emulator tests, start a disposable instance with the [Phase 3 namespace configuration](phase3/emulator-config.json). Expose AMQP and management only on localhost, ports 5672 and 5300. The fixture consumes messages from the named test queues and subscriptions. The run used Microsoft Service Bus emulator digest `sha256:5a96d893b245031740f7d46e0fe5ff282d24b78c4b7d761dd57590f3f010a9b3` and SQL Server 2022 digest `sha256:4525e3efac9f3e241cb003bb2ff2a82818b502f37e12049d788b1a9fa7e13b7f`. [Microsoft setup instructions](https://learn.microsoft.com/azure/service-bus-messaging/test-locally-with-service-bus-emulator)

```powershell
dotnet run --project src/Phase3.ServiceBusEmulator/Phase3.ServiceBusEmulator.csproj -c Release
# Set $rollback to the extracted original Framework Release directory.
& ./src/Phase3.CompatibilityFixture/run.ps1 -FrameworkPayload $rollback -Evidence (Join-Path $out 'addins-and-replay') -UseLocalEmulator

$checkpointDir = (New-Item -Type Directory -Force (Join-Path $out 'checkpoints')).FullName
$checkpointFramework = 'src/Phase3.EventHubsCheckpointFixture/Phase3.EventHubsCheckpointFixture.csproj'
$checkpointPilot = 'src/Phase3.EventHubsCheckpointFixture/Phase3.EventHubsCheckpointFixture.Pilot.csproj'
dotnet run --project $checkpointFramework -c Release -- seed $checkpointDir
dotnet run --project $checkpointPilot -c Release -- process $checkpointDir
dotnet run --project $checkpointFramework -c Release -- reopen $checkpointDir
```

The two executable paths are `src/ServiceBusExplorer/bin/Release/ServiceBusExplorer.exe` and `src/ServiceBusExplorer/bin/Pilot/Release/net11.0-windows/ServiceBusExplorer.exe`. For rollback, extract `ServiceBusExplorer-4e2b35513088-net472-anycpu-1.2.3.zip` into a fresh directory. The original SHA-256 is `C5BC45966762958F03C05EE4442B484B8555332307A5F48D12DC4C9748EAC9D9`. The Visual Studio designer round-trip remains the open item from [Phase 2](net11-phase-2.md).
