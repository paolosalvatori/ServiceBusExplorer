# Squad Decisions

## Current Windows pilot decision (2026-12-09)

The opt-in Windows pilot targets .NET 10 LTS (`net10.0-windows`) per [upstream #961](https://github.com/paolosalvatori/ServiceBusExplorer/issues/961). This supersedes the .NET 11 target in the historical entries below. Keep `net472` as the default and rollback path until a fully working pilot is demonstrated and maintainers approve cutover. Earlier .NET 11 evidence does not validate the .NET 10 pilot.

## Active Decisions

### 2026-12-13 — Preserve the approved .NET 10 pilot boundary
**By:** Squad Independent Reviewer (design approval, 2026-12-10)
**References:** [fork #19](https://github.com/larrycaw/ServiceBusExplorer/issues/19), [fork PR #24](https://github.com/larrycaw/ServiceBusExplorer/pull/24), [verified queue-pilot merge](https://github.com/larrycaw/ServiceBusExplorer/commit/0761a48ec47440e06952ba4c843834cd69ff4b3c)
**Decision:** Keep the Windows x64 pilot opt-in and framework-dependent. The first slice uses namespace SAS and discovered non-session queues: Peek is read-only, a separate composer sends fresh messages to its bound queue, and the listener completes deliveries in PeekLock. Ordinary pilot use must not persist credentials or theme changes into Framework settings. Keep `net472` as release default and rollback until the full pilot is demonstrated and maintainers approve cutover. This records the revised approval, not the earlier rejected design or a limit on later independently validated features.

### 2026-12-13 — Split Windows layout checks from live behavior
**References:** [fork PR #27](https://github.com/larrycaw/ServiceBusExplorer/pull/27), [fork PR #28](https://github.com/larrycaw/ServiceBusExplorer/pull/28), [hosted failure](https://github.com/larrycaw/ServiceBusExplorer/actions/runs/49047881219), [verified hosted pass](https://github.com/larrycaw/ServiceBusExplorer/actions/runs/49050033305)
**Decision:** Keep pilot CI manual, Windows x64, and separate from Framework release checks. Verify the artifact and test results against the exact commit. Assert layout only for visible controls; test intentionally hidden controls as hidden. Keep the PeekLock settlement regression independent of layout. The first hosted failure measured a hidden auto-renew label before listener startup, not a settlement failure. The corrected hosted run passed all 23 tests at merge `cf0afa1f3060529c5ae07cf0a6d222d59feeac57`. Hosted CI is not a substitute for disposable live Azure checks.

### 2026-12-13 — Record the topic and subscription live-verification pass
**By:** Squad Independent Reviewer
**References:** [fork PR #29](https://github.com/larrycaw/ServiceBusExplorer/pull/29), [verified merge](https://github.com/larrycaw/ServiceBusExplorer/commit/c640e5c65138f8cc6f7c7ba1330e23530693b2d3), [Framework test follow-up](https://github.com/larrycaw/ServiceBusExplorer/issues/31)
**Result:** The live desktop run at `c640e5c` superseded the earlier credential blocker. Direct right-click opened the intended subscription even when another topic had the same subscription name; independent Peeks confirmed unchanged message bodies, sequence numbers, and delivery counts. Session entities were excluded, existing queue actions stayed available, and all seven disposable fixtures were confirmed absent. Offline pilot tests passed 33/33. Intermittent Framework failures are tracked separately. This validates #29, not later listener changes or cutover.

### 2026-12-13 — Treat designer source review and IDE round-trip as separate checks
**References:** [fork PR #24](https://github.com/larrycaw/ServiceBusExplorer/pull/24)
**Decision:** A source review of removing redundant marker-color initialization and resources can establish default color equivalence, but not designer behavior. Record visual loading and save/reopen separately, including unexpected resource regeneration or DPI settings changes. Do not use the source-only verdict to tick a designer validation gate.

### 2026-11-30T00-58-20: Allocate reasoning effort by role for ServiceBusExplorer
**By:** Human
**What:** Allocate reasoning effort by role for ServiceBusExplorer
**References:** team.md, routing.md, config.json
**Why:** Use extra-high effort for the Lead on architecture and for independent review, high for .NET, Azure, WinForms and Security engineering, medium for routine testing and DevOps with high for complex cases, and low for Scribe and routine triage. Select the model separately according to the task and host capabilities. This policy governs team dispatch. The .NET 11 migration roadmap remains a proposal.
#### 2026-11-30T01-10-07: Align optional support reviews with installed v2 charters
**By:** Squad Coordinator
**What:** Align optional support reviews with installed v2 charters
**References:** fact-checker/policy.md, rai/policy.md, agents/rai/charter.md, agents/fact-checker/charter.md, routing.md
**Why:** Accepted for ServiceBusExplorer: Rai and Fact Checker provide advisory reviews on request. Only a selected gate can block on an unmet requirement with evidence. The coordinator applies lockout and assigns a different qualified reviser. The rejecting reviewer provides no implementation or revision pairing. Both roles retain their review categories and append evidence to their own trails. The coordinator submits accepted durable decisions for Scribe. This reconciliation changes support policy text and leaves the independent review gate in routing intact.

### 2026-11-30 — Approve a conditional .NET 11 feasibility pilot at base 4953505
**By:** Independent Reviewer
**What:** Approve a conditional .NET 11 feasibility pilot at base 4953505
**References:** 49535050cf0a80816d705c1d26dde5254b4c78f5, routing.md, skills/servicebusexplorer-migration/SKILL.md
**Why:** Independent Reviewer approved Lead's technical investigation design for 49535050cf0a80816d705c1d26dde5254b4c78f5. Keep the net472 baseline runnable and gate any future runtime cutover on a real Windows desktop and extension pilot, Azure parity evidence, persisted-data rollback, and release-channel validation. The .NET 11 roadmap remains a proposal. This verdict does not authorize implementation, support removal or release promotion.

### 2026-11-30 — Approve the phased .NET 11 migration planning document at base 4953505
**By:** Independent Reviewer
**What:** Approve the phased .NET 11 migration planning document at base 4953505
**References:** docs/migration/dotnet-11.md, 49535050cf0a80816d705c1d26dde5254b4c78f5
**Why:** Reviewed docs/migration/dotnet-11.md against the feasibility request and the proposal-only scope. The draft distinguishes the green Framework rerun and narrow editor smoke from the failed full retarget and identifies executable desktop, messaging, persisted-data and release gates. No material correction required. This verdict covers the planning document only.

### 2026-11-30T02-31-36: Approve the repository skill for implementing migration phases in issue #944
**By:** Independent Reviewer
**What:** Approve the repository skill for implementing migration phases in issue #944
**References:** .agents/skills/implement-dotnet11-migration/SKILL.md, docs/migration/dotnet-11.md, https://github.com/paolosalvatori/ServiceBusExplorer/issues/944
**Why:** Approved the work/team skill at base ffcadfc4 with SKILL.md Git blob dc32aab3, compatibility fixtures 8d400326 and baseline helper 8f2be667. The skill covers issue #944's four phases, worktree-specific Graphify discovery, evidence requirements and maintainer decisions. Validation included file and project relationship discovery with direct source checks, a failed restore that stopped the helper with diagnostic evidence, and the skill validator. This verdict covers the skill. Runtime adoption, support changes and release promotion remain maintainer decisions.

### 2026-11-30T03-43-40: Use net11.0-windows for this fork's Windows desktop pilot
**By:** Human (fork owner)
**What:** Use net11.0-windows for this fork's Windows desktop pilot
**References:** issue #944, issue #863, .agents/skills/implement-dotnet11-migration/SKILL.md
**Why:** The fork owner selected net11.0-windows for the ServiceBusExplorer Windows desktop pilot. Keep the existing net472 application as the runnable baseline and rollback package. This decision sets the fork pilot target. Upstream adoption, release promotion, supported Windows versions/architectures and feature removals remain separate maintainer decisions. Phase 1 runs at 4e2b3551308842d933c9b55eced172366da4bc6d.

### 2026-11-30T05-20-55: Approve Phase 2 pilot design at 5ff415a
**By:** Independent Reviewer
**What:** Approve Phase 2 pilot design at 5ff415a
**References:** issue #944, 5ff415a75ee5a57abfb5e6a091eebf8670b4bbe5, docs/migration/net11-phase-1.md
**Why:** The independent design gate approves Lead's opt-in project graph, production Program/MainForm, MessageForm and listener, and explicit Framework boundary. Keep the existing rollback ZIP and net472 application. Review the actual integrated candidate, package graph and runtime evidence separately before readiness.

### 2026-11-30T05-30-15: Approve Phase 2 scoped SAS boundary at cf2b48a
**By:** Security
**What:** Approve Phase 2 scoped SAS boundary at cf2b48a
**References:** issue #944, cf2b48a, src/Common/Pilot/DesktopServiceBusConnection.cs
**Why:** Focused Security review found the pilot obtains queue metrics within the configured entity, preserves namespace and data credential scope, and renews generated signatures via the existing PerRetry policy. Offline verification compared the generated HMAC-SHA256 and one-hour expiry against synthetic expected values. Live Azure acceptance was not exercised.

### 2026-11-30T05-38-10: Reject Phase 2 desktop candidate 739c4d2 for send and connection lifetime defects
**By:** Independent Reviewer
**What:** Reject Phase 2 desktop candidate 739c4d2 for send and connection lifetime defects
**References:** issue #944, 739c4d2, src/ServiceBusExplorer/Pilot/MainForm.Pilot.cs, src/ServiceBusExplorer/Pilot/MessageForm.Pilot.cs
**Why:** Static independent review identified that restoring an initial body after an intervening send can retransmit stale edited bytes, and a window can open during reconnect discovery against a client disposed on connection swap. Independent .NET Engineer will revise and submit to re-review. Existing sequential build, package, resource and Framework regression evidence is retained.

### 2026-11-30T05-44-21: Close repeated-send and reconnect review findings at 5076e81
**By:** Independent Reviewer
**What:** Close repeated-send and reconnect review findings at 5076e81
**References:** 5076e81, 739c4d2, src/ServiceBusExplorer.Pilot.Tests/PilotEditorAndConnectionTests.cs
**Why:** Read-only re-review of the independently revised pilot confirms that each send uses a fresh AMQP message and that reconnect commit/disposal rechecks opening windows. Six offline STA regression tests passed, including AMQP Value and Sequence bodies, failed send retry, slow queue discovery, and shutdown cancellation. Overall sign-off remains separate.

### 2026-11-30T05-48-10: Handoff Phase 2 pilot cf7d3a6; reject complete acceptance pending Visual Studio designer round trip
**By:** Independent Reviewer
**What:** Handoff Phase 2 pilot cf7d3a6; reject complete acceptance pending Visual Studio designer round trip
**References:** issue #944, cf7d3a6ae92a788d6c96d26cb87f3c736f9a0161, docs/migration/net11-phase-2.md
**Why:** No open source blockers. Criteria 1 and 3 passed, criterion 2 pending only the VS designer check. Normal two builds, publishes, direct launches, form actions, 16 captures and 7 pilot regressions passed. Framework full runs each 945/946 with the known listener failure, listener 0/1 and theme 2/2. WinForms Engineer must open ParameterForm in the Visual Studio designer with .NET desktop workload, save, close/reopen and verify controls and RESX reload. Rider generated the designer model; manual save/reopen was not confirmed at review. This is a pilot handoff and not release approval.

### 2026-11-30T06-11-25: Approve Phase 3 compatibility evidence design at d51892f
**By:** Independent Reviewer
**What:** Approve Phase 3 compatibility evidence design at d51892f
**References:** #944, d51892f, implement-dotnet11-migration/references/compatibility.md
**Why:** Lead assigned persisted messages and configuration to .NET, application actions and original ABI add-in verification to WinForms, service workflows and checkpoints to Azure, and side-by-side execution to Tester. Preserve the Framework fallback and the original legacy extension ABI. All seven fixtures require explicit offline, emulator or live attribution and concrete external inputs for pending checks; review the integrated candidate separately.

### 2026-11-30T06-35-13: Reject saved Entra mode and logout behavior on Phase 3 f1e0b2f
**By:** Security
**What:** Reject saved Entra mode and logout behavior on Phase 3 f1e0b2f
**References:** #944, f1e0b2f, MainForm.Pilot.cs
**Why:** The pilot reads the existing Entra.SystemBrowserOnly setting but applies only the theme on startup, and hides the Framework app-local credential cache reset despite exposing Entra authentication. Original WinForms author locked out of revising this path. Independent .NET engineer must restore both behaviors and cover configuration/credential lifecycle before re-review.

### 2026-11-30T15-30-19: Close Phase 3 saved Entra browser preference and logout source findings at aa7b25e
**By:** Security
**What:** Close Phase 3 saved Entra browser preference and logout source findings at aa7b25e
**References:** #944, aa7b25e07de231970002fb1c5d2d11e53ba21e2f, f1e0b2f, PilotEntraPreferencesTests
**Why:** APPROVE the focused source revision at aa7b25e07de231970002fb1c5d2d11e53ba21e2f. Normal startup loads Entra.SystemBrowserOnly from Framework-compatible configuration before saved connections are opened. Both desktop targets now bind the existing logout menu to the same app-local credential cache reset. ClearCache retires cached broker credentials, system-browser credentials, and SDK adapters while retaining the login gates and selected browser preference. The two isolated historical profile TRXs each passed 3/3 offline, checking credential replacement and both prompt options. Live broker and browser sign-in, dismissal, denied access and retry require a designated disposable Entra identity and remain pending. This closes the f1e0b2f source rejection and does not constitute full Phase 3 acceptance.

### 2026-11-30T15-32-32: Reject full Phase 3 acceptance pending live Azure and Relay verification; approve source handoff at aa7b25e
**By:** Independent Reviewer
**What:** Reject full Phase 3 acceptance pending live Azure and Relay verification; approve source handoff at aa7b25e
**References:** #944, aa7b25e07de231970002fb1c5d2d11e53ba21e2f, d51892f, TestResults/phase3/candidate-aa7b25e, TestResults/phase3/wcf-fixed, TestResults/phase3/send-cancel/final.log, TestResults/phase3/legacy-broker-ui
**Why:** Reviewed d51892f..aa7b25e07de231970002fb1c5d2d11e53ba21e2f. No remaining source blocker found. Security closed saved Entra browser preference and app-local logout. Verified rollback file/settings/checkpoint results, historical and pilot Service Bus UI and cross-protocol peer replay on the Microsoft emulator, exact Release TRX (Framework 946/948 then 947/948, isolated listener 0/1, dialog buttons 1/2; pilot 40/40 with zero skips), responsive normal exits from both executables. Genuine in-flight send cancellation registered; after the paused broker resumed, the same editor reset and successfully resent to an independent receiver. A separate frozen-broker run exceeded 15 seconds before cancellation returned. Full #944 Phase 3 acceptance remains REJECT: obtain authorized disposable Azure scope for SAS-only Event Hubs management and real restart, broker/system-browser WAM success, dismissal, denied access and retry, Notification Hubs update/reopen and Event Grid downstream delivery, and independent WCF Relay and Hybrid Connections peers for request/reply, disconnect and restart. Keep original Framework as verified add-in/legacy path. Retained .NET Framework distributions and emulator tests do not settle live service parity. The Phase 2 VS designer check is a separate open gate. Maintainers own support/adoption and promotion; this verdict is limited to the Phase 3 handoff.

### 2026-11-30T16-04-51: Approve Phase 4 rehearsal design at 75e0dac
**By:** Independent Reviewer
**What:** Approve Phase 4 rehearsal design at 75e0dac
**References:** #944, #948, 75e0dac, aa7b25e
**Why:** APPROVE the release rehearsal design based on handoff 75e0dac. It ties both ZIPs, both strict CI lanes and all dry runs to one candidate revision, and distinguishes target/PE identity from observed host and process architecture. Both discovery orders, packed contents, manifest prerequisites and hashes, an independent clean runner and original Framework rollback readers are explicit checks. Designer, live-service and architecture evidence will retain owners and exact actions where pending. Maintainers retain promotion authority. Integrated code, observed results and full Phase 4 acceptance require a separate independent verdict.

### 2026-11-30T16-44-36: Approve the Phase 4 upstream release-integrity source at 683e953 and 0c8e140
**By:** Security
**What:** Approve the Phase 4 upstream release-integrity source at 683e953 and 0c8e140
**References:** #944, 683e953, 0c8e140
**Why:** APPROVE the upstream rehearsal source scope. PR/dispatched jobs are read-only and use pinned checkout/actions, no publishing credentials; stable tagged production requires a main-ancestor commit, successful same-run build and maintainer-controlled tag. WinGet writes only on published release, scopes its secret to submission, consumes a single exact Framework asset and SHA-256 sidecar, and package code inspects selected executable and packed bytes. The source publishing URL is explicitly the upstream paolosalvatori/ServiceBusExplorer repository; this approval covers upstream production and nonpublishing dry runs. Actual CI, local package and installed artifact results remain the separate independent reviewer gate.

### 2026-11-30T16-58-02: Approve Phase 4 relative TTL source correction at 26e012d
**By:** Independent Reviewer
**What:** Approve Phase 4 relative TTL source correction at 26e012d
**References:** #944, 4b803d4, 26e012ddd56e5371151de39fab015d55073f4002, TestResults/p4-runtime/TestResults/msg-new
**Why:** APPROVE the relative-TTL correction in DesktopMessage.CopyForSend and DesktopMessageFile.WriteTemplate. Send/edit copies retain supplied creation/expiry values and the original relative TTL; two clock-derived times are removed only from wire copies used to compare the JSON representation. The comparison still rejects explicit timestamp/annotation or body content that Framework JSON cannot represent. Source fixtures failed 2/7 before the correction, then passed 7/7 in five runs and 42/42 for the complete pilot suite. No release or final rehearsal verdict at this point.

### 2026-11-30T17-09-07: Retain net472 distribution and keep the framework-dependent win-x64 .NET 11 pilot opt-in after the Phase 4 rehearsal
**By:** Lead
**What:** Retain net472 distribution and keep the framework-dependent win-x64 .NET 11 pilot opt-in after the Phase 4 rehearsal
**References:** #944, #949, 26e012ddd56e5371151de39fab015d55073f4002, docs/migration/net11-phase-4.md
**Why:** The hosted Windows rehearsal at 26e012ddd56e5371151de39fab015d55073f4002 verified archive selection in both input orders, clean native x64 launches, native Arm64 Framework launch and original 4e2b355 rollback on copied data. The isolated normal-contrast Framework theme case still fails in hosted CI. Retain the Framework route for original add-ins, WCF Relay and Manage-SAS-only Event Hubs administration. WinForms Engineer and Tester own the remaining desktop regressions and Visual Studio designer save/reopen; Tester and tenant owner own live broker and browser authentication; Azure Engineer and disposable resource/peer owners own live Event Hubs, Notification Hubs, Event Grid and both Relay routes. Maintainers decide minimum Windows versions, additional architectures, upstream target, the supported extension contract and promotion. This is a release rehearsal handoff in draft #949. An independent full-acceptance verdict is separate.

### 2026-11-30T17-11-26: Approve Phase 4 rehearsal handoff and reject full acceptance at 26e012d
**By:** Independent Reviewer
**What:** Approve Phase 4 rehearsal handoff and reject full acceptance at 26e012d
**References:** #944, #949, 75e0dac1a232337d8b0600c16f3c8570be6cd8e2, 26e012ddd56e5371151de39fab015d55073f4002, https://github.com/paolosalvatori/ServiceBusExplorer/actions/runs/46467762352
**Why:** APPROVE the source and release rehearsal handoff, REJECT full Phase 4 acceptance and pilot cutover. Criterion 1 FAILED because the isolated Framework dialog-buttons normal-contrast test failed (1/2), despite both hosted full runs passing 948/948, listener 1/1, pilot 42/42. Local suites each passed 947/948; isolated listener 0/1 and theme 1/2. Criteria 2 through 5 PASSED within the requested rehearsal. Upstream ZIP SHA256 was 37AE43BA12C24A77BC567B71B588C3EC12C63E7643AEF1962E1F0058FF3BD4C4 for Framework AnyCPU and 02F78F2960B7A923B1E962CC6271C419665D626DB3C0949E94F588AF72033D17 for the framework-dependent win-x64 pilot. Both ZIP orders selected the intended packed tools payload and validated manifest; Framework ran natively on x64/Arm64 and the pilot ran natively on x64, all exits zero. The local host reinstalled original ZIP C5BC45966762958F03C05EE4442B484B8555332307A5F48D12DC4C9748EAC9D9 after the upstream pilot and reopened edited messages, settings and offset 30 with both leases. No additional source blocker. Retain Framework as default and pilot opt-in, keep designer and live Azure/Relay checks explicitly assigned. To close criterion 1 Tester and WinForms Engineer must resolve/retest the known failures with strict hosted and isolated desktop runs. Maintainers decide promotion separately.

## Governance

- All meaningful changes require team consensus
- Document architectural decisions here
- Keep history focused on work, decisions focused on direction
