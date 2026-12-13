# .NET 10 Windows desktop pilot

The opt-in pilot for [fork issue #19](https://github.com/larrycaw/ServiceBusExplorer/issues/19) is a manual, framework-dependent Windows x64 build. The existing solution, release workflows and rollback package use .NET Framework 4.7.2.

## Build on Windows x64

Use the .NET 10 SDK and the x64 .NET 10 Desktop Runtime. Run these commands from the repository root.

```powershell
dotnet build src/ServiceBusExplorer/ServiceBusExplorer.Pilot.csproj -c Release
dotnet test src/ServiceBusExplorer.Pilot.Tests -c Release
```

Start `src/ServiceBusExplorer/bin/Pilot/Release/net10.0-windows/win-x64/ServiceBusExplorer.exe`. The pilot app and its Common library use separate `bin/Pilot` and `obj/Pilot` directories. The production Framework app still builds to `src/ServiceBusExplorer/bin/Release/ServiceBusExplorer.exe`.

## Connect with Microsoft Entra

Choose **File → Connect with Microsoft Entra → System browser**. Enter the public Azure namespace name without its domain and, optionally, the tenant ID. Select a work or school account that can list queues and read messages.

To verify sign-in, open **Peek message** on a non-session queue, then peek again. Both reads should use the account selected at connection without another account picker. The pilot keeps the sign-in in memory for that connection. Queue discovery still supports Continuous Access Evaluation (CAE), so Entra can require further verification when policy or session state changes.

## Queue workflow

1. Choose **File → Connect** and enter a Service Bus namespace connection string with a SAS key name and key. The SAS policy needs **Manage** for queue discovery and validation and **Send** and **Listen** for messaging.
2. Select a queue with sessions disabled. Open **Peek message** from the queue menu to view the first available message without settling it.
3. Choose **Compose message** to open an empty editor bound to that queue. Enter the body and select **Send**.
4. Choose **Open queue listener** and select **Start**. The listener receives in PeekLock mode and explicitly completes each successfully processed delivery. Use a disposable test queue for this check since completed deliveries are removed.

The pilot checks the queue's session setting before each operation, but Azure Service Bus opens messaging links by queue name. The check and the operation are not atomic. If you plan to delete and recreate a queue under the same name, stop the listener and disconnect the pilot first. After the replacement is ready, reconnect and select the queue again.

Enter credentials in the connection dialog for each process. Theme selections under **View → Theme** also last for the process. Use the Framework executable for saved connections and the full explorer.

## Peek a topic subscription

1. Choose **File → Connect** and enter a namespace SAS connection string. Discovery and validation require **Manage**. Peek requires **Listen**.
2. Expand **Topics**, then expand a topic to list its non-session subscriptions. The pilot loads each list on demand. The dashboard still shows queues.
3. Right-click a subscription and choose **Peek message**, or double-click it. Check the topic and subscription in the viewer title. The viewer shows the first available message without locking or consuming it. If there are no messages, the pilot writes a log entry.

![The inventory subscription selected under the orders topic](../img/pilot-subscriptions.png)

![Read-only message from orders/Subscriptions/inventory](../img/pilot-subscription-peek.png)

To switch topics, select the subscription under the new topic, even if it has the same name. To switch namespaces, close open message and listener windows, reconnect and expand **Topics** again. The pilot checks the selected subscription before each Peek. As with queues, avoid deleting and recreating an entity under the same name during an operation.

## Listen on a disposable non-session subscription

Completion removes a message from its subscription. Use a disposable nonproduction subscription. The namespace SAS policy needs **Manage** to validate the subscription and **Listen** to receive and complete its deliveries.

Right-click the subscription, choose **Open subscription listener**, verify the topic/subscription in the title, and click **Start**. The listener holds up to two deliveries in PeekLock with automatic completion and lock renewal disabled. Identify the row by sequence number and message ID, using the horizontal scrollbar for long IDs. **Complete selected** applies only to that locked delivery. Review the reported outcome. If completion is unconfirmed, independently Peek before deciding whether to try again.

Closing stops new work and drains accepted completions within their lock deadlines. Lock expiry stops reception to avoid repeated redelivery. Close and reopen the listener to start a new run deliberately.

### Verify the subscription listener on Windows

1. Prepare disposable topics A and B with a non-session subscription named shared on each. Seed each with a distinguishable message. Independently Peek both and record the message IDs, bodies and sequence numbers. Keep other consumers off the fixtures.
2. Select B/shared, directly right-click A/shared, open its listener, check its title, and select B/shared again in the tree. Start the listener and verify A's row. Allow the lock to expire or close without completing. Independently Peek both and confirm both messages remain.
3. Reopen A/shared, start, select its recorded delivery, and click **Complete selected** once. Close. Independently Peek both subscriptions from the beginning and verify A's message is gone and B's original ID/body remains. Capture cursor-free evidence without credentials and remove the disposable fixtures.

## Verify against Framework

From the repository root, build and run the release-default solution with matching version values.

```powershell
$env:FILE_VERSION = '1.2.3'
dotnet restore src/ServiceBusExplorer.slnx
dotnet build src/ServiceBusExplorer.slnx -c Release --no-restore -p:FileVersion=1.2.3 -p:InformationalVersion=1.2.3
dotnet test src/ServiceBusExplorer.slnx -c Release --no-build --no-restore --logger 'trx;LogFileName=net472.trx' --results-directory TestResults
```

For settings verification, seed a disposable Windows profile with a saved Framework namespace and a theme. Record the file paths and hashes, run the pilot, enter test credentials and change the theme, then close the pilot. Compare the file paths and hashes and reopen the saved settings with the checksum-verified Framework application.

For live Azure verification, use the same namespace and disposable queue in both apps. Confirm queue discovery excludes a session-enabled queue. Peek a uniquely identified delivery in the pilot and confirm it remains available in Framework. Send a fresh message from the pilot composer, check the body and ID, and verify that the pilot listener completes the delivery and a subsequent Peek no longer finds that ID. The pilot regression suite uses mocked SDK clients for these messaging operations.

## Verify subscription Peek against live Azure

Use a disposable topic in a nonproduction namespace with two non-session subscriptions. Seed distinct test messages with a separate client so that each subscription has a different message ID and body. Independently Peek each subscription and record its ID, sequence number and body. In the pilot, open each subscription in turn and compare the viewer title and message to those records. Use a fresh independent receiver for each subscription to Peek again from the beginning. Check that the same messages remain and that their delivery counts have not changed. Remove only the fixtures you created.
