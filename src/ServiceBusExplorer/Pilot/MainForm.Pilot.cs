using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Enums;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.UIHelpers;
using ServiceBusExplorer.UIHelpers.Theming;

namespace ServiceBusExplorer.Forms
{
    public partial class MainForm
    {
        private DesktopServiceBusConnection connection;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly List<string> queues = new List<string>();
        private TreeNode queueGroup;
        private IReadOnlyList<string> topics;
        private TopicBranch topicMenuTarget;
        private SubscriptionNode subscriptionMenuTarget;
        private CancellationTokenSource subscriptionPeek;
        private readonly HashSet<Task> pendingConnectionReads = new HashSet<Task>();
        private Task pendingConnectionChange = Task.CompletedTask;
        private bool closing;
        private bool readyToClose;

        public static MainForm SingletonMainForm => mainSingletonMainForm;
        public BodyType MessageBodyType => BodyType.String;
        private string SelectedQueue => serviceBusTreeView.SelectedNode?.Tag as string;

        private sealed class TopicBranch : TreeNode
        {
            public string Topic { get; }
            public bool LoadStarted { get; set; }

            public TopicBranch(string topic = null) : base(topic ?? "Topics")
            {
                Topic = topic;
                Name = Text;
                ImageKey = SelectedImageKey = topic == null ? "Topic.ico" : "Class.ico";
                Nodes.Add("Loading…");
            }
        }

        private sealed class SubscriptionNode : TreeNode
        {
            public string Topic { get; }

            public SubscriptionNode(string topic, string subscription) : base(subscription)
            {
                Topic = topic;
                Name = subscription;
                ImageKey = SelectedImageKey = "UserInfo.ico";
            }
        }

        private readonly Func<string, Azure.Identity.InteractiveBrowserCredentialOptions, DesktopServiceBusConnection> createEntraConnection;
        private readonly TimeSpan entraDiscoveryTimeout;

        public MainForm(string logMessage) : this(logMessage, DesktopEntraConnection.Create, TimeSpan.FromMinutes(3)) { }

        internal MainForm(string logMessage,
            Func<string, Azure.Identity.InteractiveBrowserCredentialOptions, DesktopServiceBusConnection> createEntraConnection,
            TimeSpan entraDiscoveryTimeout) : this()
        {
            this.createEntraConnection = createEntraConnection;
            this.entraDiscoveryTimeout = entraDiscoveryTimeout;
            ThemeManager.RegisterComponents(components);
            ConfigureConnectionMenu();
            ConfigureActionsAndView();
            ConfigureQueueMenu();
            ConfigureTopicMenu();
            ConfigureSubscriptionMenu();
            ConfigureEntityNavigation();
            ConfigureDashboard();
            toolStripStatusLabel.Text = ".NET 10 Windows pilot";
            UpdateSelection();
            WriteToLog(logMessage);
            WriteToLog("Use File > Connect with a namespace SAS connection string. Select a queue or expand Topics to peek a subscription.");
        }

        private void ConfigureConnectionMenu()
        {
            connectUsingEntraToolStripMenuItem.Text = "Connect with Microsoft Entra";
            connectUsingEntraToolStripMenuItem.DropDownItems.Add("System browser", null, async (_, __) => await ConnectEntraAsync(false));
            connectUsingEntraToolStripMenuItem.DropDownItems.Add("Windows broker", null, async (_, __) => await ConnectEntraAsync(true));
            savedConnectionsToolStripMenuItem.Visible = false;
            logOutFromEntraToolStripMenuItem.Visible = false;
            manageArmEventHubMenuItem.Visible = false;
        }

        private void ConfigureActionsAndView()
        {
            optionsToolStripMenuItem.Visible = false;
            linkLabelNewVersionAvailable.Visible = false;
            actionsToolStripMenuItem.DropDownItems.Clear();
            actionsToolStripMenuItem.DropDownItems.Add("Compose message", null, sendMessage_Click);
            actionsToolStripMenuItem.DropDownItems.Add("Open queue listener", null, createEntityListenerMenuItem_Click);
            var theme = new ToolStripMenuItem("Theme");
            foreach (ThemeMode mode in Enum.GetValues(typeof(ThemeMode)))
                theme.DropDownItems.Add(mode.ToString(), null, (_, __) => ThemeManager.SetThemeMode(mode));
            viewToolStripMenuItem.DropDownItems.Add(theme);
        }

        private void ConfigureQueueMenu()
        {
            queueContextMenuStrip.Items.Clear();
            queueContextMenuStrip.Items.Add("Peek message", null, async (_, __) => await PeekMessageAsync());
            queueContextMenuStrip.Items.Add("Compose message", null, sendMessage_Click);
            queueContextMenuStrip.Items.Add("Create listener", null, createEntityListenerMenuItem_Click);
        }

        private void ConfigureTopicMenu()
        {
            topicContextMenuStrip.Items.Clear();
            topicContextMenuStrip.Opening += (_, e) =>
            {
                topicMenuTarget = serviceBusTreeView.SelectedNode as TopicBranch;
                e.Cancel = topicMenuTarget?.Topic == null;
            };
            topicContextMenuStrip.Items.Add("Compose message", null, (_, __) =>
            {
                if (!closing && connection != null && topicMenuTarget?.Topic != null &&
                    topicMenuTarget == serviceBusTreeView.SelectedNode)
                    MessageForm.CreateTopicComposer(topicMenuTarget.Topic, connection, WriteToLog).Show(this);
            });
        }

        private void ConfigureSubscriptionMenu()
        {
            subscriptionContextMenuStrip.Items.Clear();
            subscriptionContextMenuStrip.Opening += (_, e) =>
            {
                subscriptionMenuTarget = serviceBusTreeView.SelectedNode as SubscriptionNode;
                e.Cancel = subscriptionMenuTarget == null;
            };
            subscriptionContextMenuStrip.Items.Add("Peek message", null, async (_, __) =>
            {
                if (subscriptionMenuTarget != null && subscriptionMenuTarget == serviceBusTreeView.SelectedNode)
                    await PeekMessageAsync();
            });
            subscriptionContextMenuStrip.Items.Add("Open subscription listener", null, (_, __) =>
            {
                var target = subscriptionMenuTarget;
                if (closing || connection == null || target == null || target != serviceBusTreeView.SelectedNode) return;
                var listener = new SubscriptionListener(connection, target.Topic, target.Name);
                ShowListener(listener, $"Listener for {target.Topic}/Subscriptions/{target.Name}", listener.ShutdownAsync);
            });
        }

        private void ConfigureEntityNavigation()
        {
            serviceBusTreeView.AfterSelect += (_, __) => UpdateSelection();
            serviceBusTreeView.AfterExpand += async (_, e) =>
            {
                if (e.Node is TopicBranch branch) await LoadBranchAsync(branch);
            };
            serviceBusTreeView.NodeMouseDoubleClick += async (_, e) =>
            {
                if (e.Node.TreeView == serviceBusTreeView && (e.Node.Tag is string || e.Node is SubscriptionNode))
                {
                    serviceBusTreeView.SelectedNode = e.Node;
                    await PeekMessageAsync();
                }
            };
        }

        private void ConfigureDashboard()
        {
            dashboardControl.OnRefreshRequested = RefreshQueuesAsync;
            dashboardControl.OnSyncWithTreeViewChanged = () => dashboardControl.ApplyFilter(filterTreeViewTextBox.Text);
            dashboardControl.OnRowSelected = dashboardControl.OnRowDoubleClicked = (name, type) =>
            {
                var node = queueGroup?.Nodes[name];
                if (node == null && !string.IsNullOrEmpty(filterTreeViewTextBox.Text))
                {
                    filterTreeViewTextBox.Text = string.Empty;
                    node = queueGroup?.Nodes[name];
                }
                serviceBusTreeView.SelectedNode = node;
                // Clearing SelectedNode does not raise AfterSelect.
                UpdateSelection();
            };
        }

        public void WriteToLog(string message, bool async = true)
        {
            if (string.IsNullOrWhiteSpace(message) || IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => WriteToLog(message))); return; }
            lstLog.Items.Add(message);
            lstLog.TopIndex = lstLog.Items.Count - 1;
        }

        private void MainForm_Shown(object sender, EventArgs e) { }

        private async void connectUsingSASToolStripMenuItem_Click(object sender, EventArgs e)
        {
            string connectionString;
            using (var prompt = new ParameterForm("Connect to Service Bus", new[] { "Namespace SAS connection string" },
                       new[] { "" }, new[] { false }))
            {
                foreach (TextBox input in prompt.Controls.Find("mainPanel", true).SelectMany(c => c.Controls.OfType<TextBox>()))
                    input.UseSystemPasswordChar = true;
                if (prompt.ShowDialog(this) != DialogResult.OK) return;
                connectionString = prompt.ParameterValues[0];
            }
            await ConnectAsync(connectionString);
        }

        internal enum SignInMethod { NamespaceSas, SystemBrowser, WindowsBroker }

        private static bool IsEntraSignInFailure(SignInMethod method, Exception error)
        {
            if (method == SignInMethod.NamespaceSas) return false;
            if (error is Azure.Identity.AuthenticationFailedException || error is Microsoft.Identity.Client.MsalException) return true;
            return method == SignInMethod.WindowsBroker && (error is DllNotFoundException || error is BadImageFormatException || error is EntryPointNotFoundException);
        }

        private sealed class EntraDiscoveryTimeoutException : TimeoutException
        {
            public EntraDiscoveryTimeoutException() : base("Microsoft Entra sign-in or queue discovery timed out. Connect again to retry.") { }
        }

        private async Task ConnectEntraAsync(bool useBroker)
        {
            using var prompt = new ParameterForm("Connect with Microsoft Entra", new[] { "Public Azure namespace name", "Tenant ID (optional)" },
                new[] { "", "" }, new[] { false, true });
            if (prompt.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var host = DesktopEntraConnection.NamespaceHost(prompt.ParameterValues[0]);
                var options = DesktopEntraConnection.CredentialOptions(prompt.ParameterValues[1], useBroker, Handle);
                await ConnectAsync(() => createEntraConnection(host, options), async (candidate, token) =>
                {
                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                    deadline.CancelAfter(entraDiscoveryTimeout);
                    try { return await candidate.GetQueuesAsync(deadline.Token); }
                    catch (OperationCanceledException) when (deadline.IsCancellationRequested && !token.IsCancellationRequested)
                    {
                        throw new EntraDiscoveryTimeoutException();
                    }
                }, useBroker ? SignInMethod.WindowsBroker : SignInMethod.SystemBrowser);
            }
            catch (ArgumentException ex) { WriteToLog(ex.Message); }
        }

        private Task ConnectAsync(string connectionString)
        {
            return ConnectAsync(() => new DesktopServiceBusConnection(connectionString),
                (candidate, token) => candidate.GetQueuesAsync(token));
        }

        internal Task ConnectAsync(Func<DesktopServiceBusConnection> createConnection,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<string>>> discoverQueues,
            SignInMethod method = SignInMethod.NamespaceSas)
        {
            if (closing)
                return Task.CompletedTask;
            if (!pendingConnectionChange.IsCompleted)
            {
                WriteToLog("A connection change is already in progress. Wait for it to finish before connecting again.");
                return Task.CompletedTask;
            }
            if (HasOpenConnectionWindows())
                return Task.CompletedTask;
            return pendingConnectionChange = SwitchConnectionAsync(createConnection, discoverQueues, method);
        }

        private bool HasOpenConnectionWindows()
        {
            if (OwnedForms.Length == 0) return false;
            WriteToLog("Close the open message or listener windows before switching connections.");
            return true;
        }

        private async Task SwitchConnectionAsync(Func<DesktopServiceBusConnection> createConnection,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<string>>> discoverQueues, SignInMethod method)
        {
            DesktopServiceBusConnection release = null;
            Task[] readsToDrain = Array.Empty<Task>();
            try
            {
                var candidate = release = createConnection();
                var names = await discoverQueues(candidate, lifetime.Token);
                // Discovery yields the UI thread. A peek, editor or listener can open on the old connection.
                if (closing || HasOpenConnectionWindows()) return;
                release = connection;
                readsToDrain = pendingConnectionReads.ToArray();
                connection = candidate;
                serviceBusTreeView.SelectedNode = null;
                dashboardControl.ShowQueues(Array.Empty<Azure.Messaging.ServiceBus.Administration.QueueRuntimeProperties>(), filterTreeViewTextBox.Text);
                ShowEntityTree(names);
                await RefreshDashboardAsync();
            }
            catch (ArgumentException)
            {
                if (!closing) WriteToLog("Enter a namespace SAS connection string with a shared access key name and key.");
            }
            catch (FormatException)
            {
                if (!closing) WriteToLog("Enter a valid namespace SAS connection string.");
            }
            catch (Exception ex) when (IsEntraSignInFailure(method, ex))
            {
                if (!closing)
                {
                    var mode = method == SignInMethod.WindowsBroker ? "Windows broker" : "System browser";
                    WriteToLog($"{mode} sign-in failed. Enter the namespace's tenant ID and choose a work or school account with access. " +
                        "If sign-in is still blocked, ask your administrator to check consent and Conditional Access.");
                }
            }
            catch (EntraDiscoveryTimeoutException ex) { if (!closing) WriteToLog(ex.Message); }
            catch (Azure.RequestFailedException ex)
            {
                if (!closing) WriteToLog($"Queue discovery failed (HTTP {ex.Status}). Check the namespace and discovery permissions.");
            }
            catch (Exception ex)
            {
                if (!closing) WriteToLog($"Connection failed ({ex.GetType().Name}).");
            }
            finally
            {
                if (release != null)
                {
                    try { await Task.WhenAll(readsToDrain); }
                    catch { /* The original read handlers report errors for the active connection. */ }
                    await release.DisposeAsync();
                }
            }
        }

        private void ShowEntityTree(IEnumerable<string> names)
        {
            topics = null;
            queues.Clear();
            queues.AddRange(names);
            filterTreeViewTextBox_TextChanged(this, EventArgs.Empty);
            SetTitle(connection.FullyQualifiedNamespace, "Service Bus");
        }

        private void filterTreeViewTextBox_TextChanged(object sender, EventArgs e)
        {
            if (connection == null) return;
            var selected = SelectedQueue;
            serviceBusTreeView.BeginUpdate();
            try
            {
                serviceBusTreeView.Nodes.Clear();
                var root = serviceBusTreeView.Nodes.Add(connection.FullyQualifiedNamespace);
                queueGroup = root.Nodes.Add("Queues");
                foreach (string queue in queues.Where(name => name.Contains(filterTreeViewTextBox.Text, StringComparison.OrdinalIgnoreCase)))
                    queueGroup.Nodes.Add(new TreeNode(queue) { Name = queue, Tag = queue, ContextMenuStrip = queueContextMenuStrip });
                var topicGroup = new TopicBranch();
                root.Nodes.Add(topicGroup);
                root.Expand();
                queueGroup.Expand();
                if (topics != null) topicGroup.Expand();
                if (selected != null) serviceBusTreeView.SelectedNode = queueGroup.Nodes[selected];
                UpdateSelection();
                dashboardControl.ApplyFilter(filterTreeViewTextBox.Text);
            }
            finally { serviceBusTreeView.EndUpdate(); }
        }

        private async Task LoadBranchAsync(TopicBranch branch)
        {
            if (closing || branch.LoadStarted) return;
            branch.LoadStarted = true;
            var current = connection;
            var loading = branch.Nodes[0];
            loading.Text = "Loading…";
            try
            {
                var names = branch.Topic == null
                    ? topics ?? await TrackConnectionReadAsync(current.GetTopicsAsync(lifetime.Token))
                    : await TrackConnectionReadAsync(current.GetSubscriptionsAsync(branch.Topic, lifetime.Token));
                if (closing || current != connection || branch.TreeView != serviceBusTreeView) return;

                if (branch.Topic == null)
                {
                    topics = names;
                    foreach (var topic in topics.Where(name => name.Contains(filterTreeViewTextBox.Text, StringComparison.OrdinalIgnoreCase)))
                        branch.Nodes.Add(new TopicBranch(topic) { ContextMenuStrip = topicContextMenuStrip });
                }
                else
                {
                    foreach (var name in names)
                        branch.Nodes.Add(new SubscriptionNode(branch.Topic, name) { ContextMenuStrip = subscriptionContextMenuStrip });
                }
                loading.Remove();
            }
            catch (Exception ex)
            {
                if (closing || current != connection || branch.TreeView != serviceBusTreeView) return;
                branch.LoadStarted = false;
                loading.Text = "Collapse and expand to retry";
                WriteToLog($"Could not load {(branch.Topic == null ? "topics" : "subscriptions")} ({ex.GetType().Name}).");
            }
        }

        private async Task<T> TrackConnectionReadAsync<T>(Task<T> read)
        {
            pendingConnectionReads.Add(read);
            try { return await read; }
            finally { pendingConnectionReads.Remove(read); }
        }

        private async Task RefreshDashboardAsync()
        {
            var current = connection;
            if (current == null) return;
            try
            {
                var stats = await TrackConnectionReadAsync(current.GetQueueRuntimePropertiesAsync(queues.ToArray(), lifetime.Token));
                if (!closing && current == connection) dashboardControl.ShowQueues(stats, filterTreeViewTextBox.Text);
            }
            catch (Exception ex) { if (!closing && current == connection) HandleException(ex); }
        }

        private async Task RefreshQueuesAsync()
        {
            var current = connection;
            if (current == null) return;
            try
            {
                var names = await TrackConnectionReadAsync(current.GetQueuesAsync(lifetime.Token));
                if (!closing && current == connection) { ShowEntityTree(names); await RefreshDashboardAsync(); }
            }
            catch (Exception ex) { if (!closing && current == connection) HandleException(ex); }
        }

        private async void refreshEntity_Click(object sender, EventArgs e) => await RefreshQueuesAsync();
        private async void refreshEntityMenuItem_Click(object sender, EventArgs e) => await RefreshQueuesAsync();
        private void serviceBusTreeView_NodeMouseClick(object sender, TreeNodeMouseClickEventArgs e) => serviceBusTreeView.SelectedNode = e.Node;

        private void UpdateSelection()
        {
            topicMenuTarget = null;
            subscriptionMenuTarget = null;
            subscriptionPeek?.Cancel();
            actionsToolStripMenuItem.Enabled = !closing && connection != null && SelectedQueue != null;
        }

        internal async Task PeekMessageAsync()
        {
            var current = connection;
            if (closing || current == null) return;
            if (serviceBusTreeView.SelectedNode is SubscriptionNode subscription)
            {
                await PeekSubscriptionAsync(current, subscription);
                return;
            }
            var queue = SelectedQueue;
            if (queue == null) return;
            try
            {
                var message = await TrackConnectionReadAsync(current.PeekMessageAsync(queue, lifetime.Token));
                if (closing || current != connection || queue != SelectedQueue) return;
                if (message == null) WriteToLog($"Queue {queue} has no messages to peek.");
                else MessageForm.CreatePeekViewer(queue, message, WriteToLog).Show(this);
            }
            catch (Exception ex) { if (!closing && current == connection && queue == SelectedQueue) HandleException(ex); }
        }

        private async Task PeekSubscriptionAsync(DesktopServiceBusConnection current, SubscriptionNode subscription)
        {
            subscriptionPeek?.Cancel();
            using var peek = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            subscriptionPeek = peek;
            var path = $"{subscription.Topic}/Subscriptions/{subscription.Name}";
            try
            {
                var message = await TrackConnectionReadAsync(current.PeekMessageAsync(subscription.Topic, subscription.Name, peek.Token));
                if (peek.IsCancellationRequested || current != connection || subscription != serviceBusTreeView.SelectedNode) return;
                if (message == null) WriteToLog($"Subscription {path} has no messages to peek.");
                else MessageForm.CreatePeekViewer(path, message, WriteToLog).Show(this);
            }
            catch (Exception ex)
            {
                if (!peek.IsCancellationRequested && current == connection && subscription == serviceBusTreeView.SelectedNode)
                    WriteToLog($"Could not peek subscription {path} ({ex.GetType().Name}).");
            }
            finally
            {
                if (subscriptionPeek == peek) subscriptionPeek = null;
            }
        }

        private void sendMessage_Click(object sender, EventArgs e)
        {
            var queue = SelectedQueue;
            if (closing || connection == null || queue == null) return;
            MessageForm.CreateComposer(queue, connection, WriteToLog).Show(this);
        }

        private void createEntityListenerMenuItem_Click(object sender, EventArgs e)
        {
            var queue = SelectedQueue;
            if (closing || connection == null || queue == null) return;
            var listener = new ListenerControl(WriteToLog, null, null, connection, queue) { Dock = DockStyle.Fill };
            ShowListener(listener, $"Listener for queue {queue}", listener.ShutdownAsync);
        }

        private void ShowListener(Control listener, string title, Func<Task> shutdown)
        {
            var window = new ThemedForm { Text = title, Icon = Icon, ClientSize = listener.Size };
            window.Controls.Add(listener);
            var shutdownPending = false;
            var readyToCloseListener = false;
            window.FormClosing += async (_, args) =>
            {
                if (args.Cancel || readyToCloseListener ||
                    args.CloseReason == CloseReason.WindowsShutDown ||
                    args.CloseReason == CloseReason.TaskManagerClosing)
                    return;

                args.Cancel = true;
                if (shutdownPending) return;
                shutdownPending = true;
                try { await shutdown(); }
                catch (Exception ex) { HandleException(ex); }
                finally
                {
                    readyToCloseListener = true;
                    if (!window.IsDisposed && window.IsHandleCreated) window.BeginInvoke(new Action(window.Close));
                }
            };
            window.Show(this);
        }

        private async void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (readyToClose) return;
            if (e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                closing = true;
                try { lifetime.Cancel(); }
                catch (Exception ex) { HandleException(ex); }
                ListenerShutdownCoordinator.Shared.StopForSystemShutdown(() => { }, HandleException);
                return;
            }

            e.Cancel = true;
            if (OwnedForms.OfType<MessageForm>().Any(form => form.IsSending))
            {
                WriteToLog("Wait for the active message send to finish before closing.");
                return;
            }
            if (closing) return;
            closing = true;
            foreach (var form in OwnedForms.OfType<MessageForm>()) form.SetOwnerClosing(true);
            UpdateSelection();
            lifetime.Cancel();
            try
            {
                await pendingConnectionChange;
                await ListenerShutdownCoordinator.Shared.StopAndPersistAsync(() => { }, HandleException);
                if (connection != null) await connection.DisposeAsync();
                connection = null;
                readyToClose = true;
                BeginInvoke(new Action(Close));
            }
            catch (Exception ex)
            {
                closing = false;
                foreach (var form in OwnedForms.OfType<MessageForm>()) form.SetOwnerClosing(false);
                UpdateSelection();
                HandleException(ex);
            }
        }
    }
}
