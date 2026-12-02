using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ServiceBusExplorer.Helpers;

namespace ServiceBusExplorer.Forms
{
    public partial class MainForm
    {
        private readonly List<string> topics = new List<string>();
        private readonly Dictionary<string, IReadOnlyList<string>> subscriptions = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly ContextMenuStrip topicMenu = new ContextMenuStrip();
        private CancellationTokenSource activeAction;
        private CancellationTokenSource connectionAttempt;
        private Task runningAction = Task.CompletedTask;

        private void RegisterMessagingActions()
        {
            components.Add(topicMenu);
            topicMenu.Items.Add("Load subscriptions", null, async (_, __) => await LoadSubscriptionsAsync());
            topicMenu.Items.Add("Send message", null, sendMessage_Click);
            actionsToolStripMenuItem.DropDownItems.Add("Open subscription...", null, OpenSubscription_Click);
            AddReceiveActions(actionsToolStripMenuItem.DropDownItems);
            actionsToolStripMenuItem.DropDownItems.Add("Read Event Hub partition...", null,
                (_, __) => StartOperation(ReadEventHubPartitionAsync));
            actionsToolStripMenuItem.DropDownItems.Add("Cancel current operation", null, (_, __) =>
            {
                activeAction?.Cancel();
                connectionAttempt?.Cancel();
            });
        }

        private void AddReceiveActions(ToolStripItemCollection items)
        {
            items.Add("Receive message...", null, (_, __) => StartOperation(token => ReceiveAsync(false, token)));
            items.Add("Browse sessions", null, (_, __) => StartOperation(BrowseSessionsAsync));
            items.Add("Receive from session...", null, (_, __) => StartOperation(token => ReceiveAsync(true, token)));
        }

        private void StartOperation(Func<CancellationToken, Task> action)
        {
            if (closing || activeAction != null || !pendingConnectionChange.IsCompleted)
            {
                WriteToLog("Finish or cancel the active operation first.");
                return;
            }
            runningAction = RunOperationAsync(action);
        }

        private async Task RunOperationAsync(Func<CancellationToken, Task> action)
        {
            using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            activeAction = cancellation;
            try { await action(cancellation.Token); }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { WriteToLog("Operation canceled."); }
            catch (Exception ex) { if (!closing) HandleException(ex); }
            finally { activeAction = null; }
        }

        private async Task RefreshTopicsAsync(DesktopServiceBusConnection current, CancellationToken token,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<string>>> discoverTopics = null)
        {
            token.ThrowIfCancellationRequested();
            if (current.EntityScope != null) return;
            try
            {
                var names = await (discoverTopics == null ? current.GetTopicsAsync(token) : discoverTopics(current, token));
                token.ThrowIfCancellationRequested();
                if (closing || current != connection) return;
                topics.Clear();
                topics.AddRange(names);
                filterTreeViewTextBox_TextChanged(this, EventArgs.Empty);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception ex) { if (!closing) HandleException(ex); }
        }

        private void AddTopicNodes(TreeNode root)
        {
            if (topics.Count == 0 && subscriptions.Count == 0) return;
            var group = root.Nodes.Add("Topics");
            foreach (var name in topics.Concat(subscriptions.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var branch = subscriptions.TryGetValue(name, out var known) ? known : Array.Empty<string>();
                var filter = filterTreeViewTextBox.Text;
                var match = name.Contains(filter, StringComparison.OrdinalIgnoreCase);
                var visible = branch.Where(sub => match || sub.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToArray();
                if (!match && visible.Length == 0) continue;
                var topic = new TreeNode(name) { Tag = new EntityTarget(name, isTopic: true), ContextMenuStrip = topicMenu };
                group.Nodes.Add(topic);
                foreach (var sub in visible)
                    topic.Nodes.Add(new TreeNode(sub) { Tag = new EntityTarget(name, sub), ContextMenuStrip = queueContextMenuStrip });
            }
        }

        private async Task LoadSubscriptionsAsync()
        {
            var current = connection;
            var target = SelectedTarget;
            if (current == null || target?.IsTopic != true) return;
            try
            {
                var names = await current.GetSubscriptionsAsync(target.Name, lifetime.Token);
                if (closing || current != connection) return;
                subscriptions[target.Name] = names;
                filterTreeViewTextBox_TextChanged(this, EventArgs.Empty);
                if (names.Count == 0) WriteToLog($"No subscriptions found for {target.Name}.");
            }
            catch (Exception ex) { if (!closing) HandleException(ex); }
        }

        private void OpenSubscription_Click(object sender, EventArgs args)
        {
            if (connection == null) { WriteToLog("Connect to Service Bus before opening a subscription."); return; }
            var scope = connection.EntityScope;
            const string separator = "/subscriptions/";
            var index = scope?.LastIndexOf(separator, StringComparison.OrdinalIgnoreCase) ?? -1;
            var initialTopic = index >= 0 ? scope.Substring(0, index) : scope ?? SelectedTarget?.Name ?? "";
            var initialSub = index >= 0 ? scope.Substring(index + separator.Length) : SelectedTarget?.Subscription ?? "";
            using var dialog = new ParameterForm("Open subscription", new[] { "Topic", "Subscription" }, new[] { initialTopic, initialSub });
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var topic = dialog.ParameterValues[0].Trim();
            var sub = dialog.ParameterValues[1].Trim();
            if (!IsSubscriptionWithinScope(scope, topic, sub))
            {
                WriteToLog("Enter a topic and subscription within the connected entity scope.");
                return;
            }
            subscriptions.TryGetValue(topic, out var known);
            subscriptions[topic] = (known ?? Array.Empty<string>()).Append(sub).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            filterTreeViewTextBox.Clear();
            filterTreeViewTextBox_TextChanged(this, EventArgs.Empty);
            var nodes = serviceBusTreeView.Nodes[0].Nodes.Cast<TreeNode>().SelectMany(g => g.Nodes.Cast<TreeNode>())
                .SelectMany(n => n.Nodes.Cast<TreeNode>());
            serviceBusTreeView.SelectedNode = nodes.First(n => n.Tag is EntityTarget e &&
                string.Equals(e.Name, topic, StringComparison.OrdinalIgnoreCase) && string.Equals(e.Subscription, sub, StringComparison.OrdinalIgnoreCase));
        }

        internal static bool IsSubscriptionWithinScope(string scope, string topic, string subscription)
        {
            if (string.IsNullOrWhiteSpace(topic) || string.IsNullOrWhiteSpace(subscription) ||
                topic.Split('/').Any(segment => string.IsNullOrWhiteSpace(segment) || segment == "." || segment == "..") ||
                subscription.Contains('/'))
                return false;

            return scope == null || scope.Equals(topic, StringComparison.OrdinalIgnoreCase) ||
                scope.Equals(topic + "/subscriptions/" + subscription, StringComparison.OrdinalIgnoreCase);
        }

        private bool TryGetReceiveTarget(out EntityTarget target)
        {
            target = SelectedTarget;
            if (connection != null && target is { IsTopic: false }) return true;
            WriteToLog("Select a queue or subscription first.");
            return false;
        }

        private async Task BrowseSessionsAsync(CancellationToken token)
        {
            if (!TryGetReceiveTarget(out var target)) return;
            var sessions = await connection.BrowseSessionsAsync(target.Name, target.Subscription, token);
            if (sessions.Count == 0) WriteToLog("No sessions found.");
            foreach (var session in sessions) WriteToLog($"Session ID: {session}");
        }

        private async Task ReceiveAsync(bool fromSession, CancellationToken token)
        {
            if (!TryGetReceiveTarget(out var target)) return;
            string session = null;
            if (fromSession)
            {
                using var prompt = new ParameterForm("Receive from session", new[] { "Session ID" }, new[] { "" });
                if (prompt.ShowDialog(this) != DialogResult.OK) return;
                session = prompt.ParameterValues[0];
                if (string.IsNullOrEmpty(session)) return;
            }
            bool completed = false;
            var received = await connection.ReceiveAndSettleAsync(target.Name, target.Subscription, session, message =>
            {
                var answer = MessageBox.Show(this,
                    $"Complete and remove message {message.MessageId} from {target.Subscription ?? target.Name}? Select No to abandon it for redelivery.",
                    "Settle received message", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                completed = answer == DialogResult.Yes;
                return Task.FromResult(completed);
            }, token);
            WriteToLog(received ? (completed ? "Completed the message." : "Abandoned the message for redelivery.") : "No message was available.");
        }

        private async Task ReadEventHubPartitionAsync(CancellationToken token)
        {
            using var dialog = new ParameterForm("Read Event Hub partition",
                new[] { "Event Hubs connection string", "Event hub", "Consumer group", "Partition ID", "Maximum events" },
                new[] { "", "", "$Default", "0", "10" });
            ((TextBox)dialog.Controls.Find("txtEvent Hubs connection string", true).Single()).UseSystemPasswordChar = true;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var values = dialog.ParameterValues;
            if (!int.TryParse(values[4], out var limit) || limit < 1)
            {
                WriteToLog("Maximum events must be a positive number.");
                return;
            }
            var count = await DesktopEventHubReader.ReadAsync(values[0], values[1], values[2], values[3], limit, data =>
            {
                WriteToLog($"Partition {values[3]}, sequence {data.SequenceNumber}, offset {data.OffsetString}: {data.EventBody}");
                return Task.CompletedTask;
            }, token);
            WriteToLog($"Read {count} events from partition {values[3]}.");
        }

        private async Task ConnectWithEntraAsync(bool browserOnly)
        {
            if (closing || !pendingConnectionChange.IsCompleted || HasOpenConnectionWindows()) return;
            using var prompt = new ParameterForm("Connect with Microsoft Entra ID",
                new[] { "Public Azure namespace name", "Tenant ID (optional)" }, new[] { "", "" }, new[] { false, true });
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            var name = prompt.ParameterValues[0].Trim();
            var tenant = prompt.ParameterValues[1].Trim();
            if (name.Length == 0 || name.Length > 63 || name.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '-')) ||
                (tenant.Length != 0 && !Guid.TryParse(tenant, out _)))
            {
                WriteToLog("Enter the namespace name and, optionally, a tenant GUID.");
                return;
            }
            var previous = EntraCredentialFactory.UseSystemBrowserOnly;
            DesktopServiceBusConnection candidate = null;
            try
            {
                EntraCredentialFactory.UseSystemBrowserOnly = browserOnly;
                await ConnectAsync(() => candidate = new DesktopServiceBusConnection(name + ".servicebus.windows.net",
                    EntraCredentialFactory.CreateNewSdkTokenCredential(tenant)), (bus, token) => bus.GetQueuesAsync(token));
            }
            finally
            {
                if (candidate == null || connection != candidate) EntraCredentialFactory.UseSystemBrowserOnly = previous;
            }
        }
    }
}
