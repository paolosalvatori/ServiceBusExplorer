using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using ServiceBusExplorer.Common.Helpers;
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
        private string startupConnection;
        private string startupProfile;
        private Task pendingConnectionChange = Task.CompletedTask;
        private bool closing;
        private bool readyToClose;

        public static MainForm SingletonMainForm => mainSingletonMainForm;
        public BodyType MessageBodyType => BodyType.String;
        private sealed class EntityTarget
        {
            internal EntityTarget(string name, string subscription = null, bool isTopic = false)
            {
                Name = name;
                Subscription = subscription;
                IsTopic = isTopic;
            }

            internal string Name { get; }
            internal string Subscription { get; }
            internal bool IsTopic { get; }
        }
        private EntityTarget SelectedTarget => serviceBusTreeView.SelectedNode?.Tag as EntityTarget;

        public MainForm(string argument, string value, string logMessage) : this(logMessage)
        {
            if (argument == "/c") startupConnection = value;
            else if (argument == "/n") startupProfile = value;
        }

        public MainForm(string logMessage) : this()
        {
            ThemeManager.RegisterComponents(components);
            fileToolStripMenuItem.DropDownItems.Insert(0, new ToolStripMenuItem("Open message file...", null, OpenMessageFile_Click));
            EntraWindowOwners.Register(this, mainWindow: true);
            connectUsingEntraToolStripMenuItem.Text = "Connect with Microsoft Entra ID";
            connectUsingEntraToolStripMenuItem.DropDownItems.Add("Windows broker...", null, async (_, __) => await ConnectWithEntraAsync(false));
            connectUsingEntraToolStripMenuItem.DropDownItems.Add("System browser...", null, async (_, __) => await ConnectWithEntraAsync(true));
            RefreshSavedConnections();
            fileToolStripMenuItem.DropDownOpening += (_, __) => RefreshSavedConnections();
            manageArmEventHubMenuItem.Visible = false;
            optionsToolStripMenuItem.Visible = false;
            linkLabelNewVersionAvailable.Visible = false;
            actionsToolStripMenuItem.DropDownItems.Clear();
            actionsToolStripMenuItem.DropDownItems.Add("Open message editor", null, sendMessage_Click);
            actionsToolStripMenuItem.DropDownItems.Add("Open queue listener", null, createEntityListenerMenuItem_Click);
            RegisterMessagingActions();
            RegisterServiceEditorActions();
            try
            {
                var settings = ConfigurationHelper.GetMainProperties(TwoFilesConfiguration.GetCurrentConfigFileUse(), new MainSettings(), WriteToLog);
                EntraCredentialFactory.UseSystemBrowserOnly = settings.EntraSystemBrowserOnly;
                ThemeManager.SetThemeMode(settings.ThemeMode);
            }
            catch (Exception ex) { HandleException(ex); }
            var theme = new ToolStripMenuItem("Theme");
            foreach (ThemeMode mode in Enum.GetValues(typeof(ThemeMode)))
                theme.DropDownItems.Add(mode.ToString(), null, (_, __) => SaveThemeMode(mode));
            viewToolStripMenuItem.DropDownItems.Add(theme);
            queueContextMenuStrip.Items.Clear();
            queueContextMenuStrip.Items.Add("Peek message", null, async (_, __) => await PeekMessageAsync());
            queueContextMenuStrip.Items.Add("Send message", null, sendMessage_Click);
            queueContextMenuStrip.Items.Add("Create listener", null, createEntityListenerMenuItem_Click);
            AddReceiveActions(queueContextMenuStrip.Items);
            serviceBusTreeView.NodeMouseDoubleClick += async (_, e) =>
            {
                if (e.Node.Tag is EntityTarget { IsTopic: false }) await PeekMessageAsync();
            };
            dashboardControl.OnRefreshRequested = RefreshQueuesAsync;
            dashboardControl.OnSyncWithTreeViewChanged = () => dashboardControl.ApplyFilter(filterTreeViewTextBox.Text);
            dashboardControl.OnRowDoubleClicked = (name, type) =>
            {
                var node = serviceBusTreeView.Nodes.Find(name, true).FirstOrDefault();
                if (node != null) serviceBusTreeView.SelectedNode = node;
            };
            toolStripStatusLabel.Text = ".NET 11 pilot";
            WriteToLog(logMessage);
            WriteToLog("Use File > Connect to browse messages. WCF Relay, Event Hubs administration and legacy message add-ins are available in the Framework application.");
        }

        partial void RegisterServiceEditorActions();

        private void SaveThemeMode(ThemeMode mode)
        {
            try
            {
                var settings = TwoFilesConfiguration.Create(TwoFilesConfiguration.GetCurrentConfigFileUse());
                settings.SetValue(ConfigurationParameters.ThemeMode, mode.ToString());
                settings.Save();
                ThemeManager.SetThemeMode(mode);
            }
            catch (Exception ex) { HandleException(ex); }
        }

        private void OpenMessageFile_Click(object sender, EventArgs e)
        {
            using var dialog = new OpenFileDialog
            {
                Title = "Open message file",
                Filter = "Message files (*.json;*.amqp)|*.json;*.amqp",
                CheckFileExists = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                var messages = DesktopMessageFile.Load(dialog.FileName);
                foreach (var message in messages)
                    new MessageForm(message, connection, WriteToLog).Show(this);
            }
            catch (Exception ex) { HandleException(ex); }
        }

        public void WriteToLog(string message, bool async = true)
        {
            if (string.IsNullOrWhiteSpace(message) || IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => WriteToLog(message))); return; }
            lstLog.Items.Add(message);
            lstLog.TopIndex = lstLog.Items.Count - 1;
        }

        private async void MainForm_Shown(object sender, EventArgs e)
        {
            if (startupProfile != null) await ConnectSavedAsync(startupProfile);
            else if (startupConnection != null) await ConnectAsync(startupConnection);
            startupProfile = null;
            startupConnection = null;
        }

        private async void connectUsingSASToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using var prompt = new ParameterForm("Connect to Service Bus", new[] { "Connection string" }, new[] { "" }, new[] { false });
            foreach (TextBox input in prompt.Controls.Find("mainPanel", true).SelectMany(c => c.Controls.OfType<TextBox>()))
                input.UseSystemPasswordChar = true;
            if (prompt.ShowDialog(this) == DialogResult.OK) await ConnectAsync(prompt.ParameterValues[0]);
        }

        private Task ConnectAsync(string connectionString)
        {
            return ConnectAsync(() => new DesktopServiceBusConnection(connectionString),
                (candidate, token) => candidate.GetQueuesAsync(token));
        }

        internal Task ConnectAsync(Func<DesktopServiceBusConnection> createConnection,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<string>>> discoverQueues,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<string>>> discoverTopics = null,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<QueueRuntimeProperties>>> discoverQueueStats = null)
        {
            if (closing || !pendingConnectionChange.IsCompleted || HasOpenConnectionWindows())
                return Task.CompletedTask;
            return pendingConnectionChange = SwitchConnectionAsync(createConnection, discoverQueues, discoverTopics, discoverQueueStats);
        }

        private bool HasOpenConnectionWindows()
        {
            if (activeAction != null)
            {
                WriteToLog("Finish or cancel the active operation before switching connections.");
                return true;
            }
            if (OwnedForms.Length == 0) return false;
            WriteToLog("Close the open message or listener windows before switching connections.");
            return true;
        }

        private async Task SwitchConnectionAsync(Func<DesktopServiceBusConnection> createConnection,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<string>>> discoverQueues,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<string>>> discoverTopics,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<QueueRuntimeProperties>>> discoverQueueStats)
        {
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            connectionAttempt = attempt;
            DesktopServiceBusConnection release = null;
            try
            {
                var candidate = release = createConnection();
                var names = await discoverQueues(candidate, attempt.Token);
                // Discovery yields the UI thread. A peek, editor or listener can open on the old connection.
                if (attempt.IsCancellationRequested || closing || HasOpenConnectionWindows()) return;
                release = connection;
                connection = candidate;
                topics.Clear();
                subscriptions.Clear();
                dashboardControl.ClearQueues(candidate.EntityScope != null);
                ShowQueueTree(names);
                await RefreshTopicsAsync(candidate, attempt.Token, discoverTopics);
                attempt.Token.ThrowIfCancellationRequested();
                await RefreshDashboardAsync(candidate, attempt.Token, discoverQueueStats);
            }
            catch (OperationCanceledException) when (attempt.IsCancellationRequested)
            {
                if (!closing) WriteToLog("Connection operation canceled.");
            }
            catch (Exception ex) { if (!closing) HandleException(ex); }
            finally
            {
                connectionAttempt = null;
                if (release != null) await release.DisposeAsync();
            }
        }

        private void ShowQueueTree(IEnumerable<string> names)
        {
            queues.Clear();
            queues.AddRange(names);
            filterTreeViewTextBox_TextChanged(this, EventArgs.Empty);
            SetTitle(connection.FullyQualifiedNamespace, "Service Bus");
        }

        private void filterTreeViewTextBox_TextChanged(object sender, EventArgs e)
        {
            if (connection == null) return;
            serviceBusTreeView.BeginUpdate();
            try
            {
                serviceBusTreeView.Nodes.Clear();
                var root = serviceBusTreeView.Nodes.Add(connection.FullyQualifiedNamespace);
                var group = root.Nodes.Add(connection.EntityScope == null ? "Queues" : "Scoped entity");
                foreach (string queue in queues.Where(name => name.Contains(filterTreeViewTextBox.Text, StringComparison.OrdinalIgnoreCase)))
                    group.Nodes.Add(new TreeNode(queue) { Name = queue, Tag = new EntityTarget(queue), ContextMenuStrip = queueContextMenuStrip });
                AddTopicNodes(root);
                root.ExpandAll();
                dashboardControl.ApplyFilter(filterTreeViewTextBox.Text);
            }
            finally { serviceBusTreeView.EndUpdate(); }
        }

        private async Task RefreshDashboardAsync(DesktopServiceBusConnection current, CancellationToken token,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<QueueRuntimeProperties>>> discoverQueueStats = null)
        {
            token.ThrowIfCancellationRequested();
            if (current.EntityScope != null)
            {
                dashboardControl.ClearQueues(scoped: true);
                return;
            }
            try
            {
                var stats = await (discoverQueueStats == null
                    ? current.GetQueueRuntimePropertiesAsync(token)
                    : discoverQueueStats(current, token));
                token.ThrowIfCancellationRequested();
                if (!closing && current == connection) dashboardControl.ShowQueues(stats, filterTreeViewTextBox.Text);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
            catch (Exception ex) { if (!closing) HandleException(ex); }
        }

        private async Task RefreshQueuesAsync()
        {
            var current = connection;
            if (current == null) return;
            try
            {
                var names = await current.GetQueuesAsync(lifetime.Token);
                if (!closing && current == connection)
                {
                    subscriptions.Clear();
                    ShowQueueTree(names);
                    await RefreshTopicsAsync(current, lifetime.Token);
                    if (!closing && current == connection) await RefreshDashboardAsync(current, lifetime.Token);
                }
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception ex) { if (!closing) HandleException(ex); }
        }

        private async void refreshEntity_Click(object sender, EventArgs e) => await RefreshQueuesAsync();
        private async void refreshEntityMenuItem_Click(object sender, EventArgs e) => await RefreshQueuesAsync();
        private void serviceBusTreeView_NodeMouseClick(object sender, TreeNodeMouseClickEventArgs e) => serviceBusTreeView.SelectedNode = e.Node;

        private async Task PeekMessageAsync()
        {
            var current = connection;
            var target = SelectedTarget;
            if (current == null || target == null || target.IsTopic) return;
            try
            {
                var messages = await current.PeekMessagesAsync(target.Name, target.Subscription, 1, lifetime.Token);
                if (closing || current != connection) return;
                if (messages.Count == 0) WriteToLog("The selected entity has no messages to peek.");
                else new MessageForm(messages[0], current, WriteToLog).Show(this);
            }
            catch (Exception ex) { if (!closing) HandleException(ex); }
        }

        private void sendMessage_Click(object sender, EventArgs e)
        {
            if (closing) return;
            var editor = new MessageForm(new DesktopMessage(new ServiceBusMessage("")), connection, WriteToLog);
            editor.SendDestination = SelectedTarget?.Name;
            editor.Show(this);
        }

        private void createEntityListenerMenuItem_Click(object sender, EventArgs e)
        {
            if (closing) return;
            var selected = SelectedTarget;
            var queue = selected is { Subscription: null, IsTopic: false } ? selected.Name : null;
            if (connection != null && queue == null) { WriteToLog("Select a queue to open its listener."); return; }
            var listener = new ListenerControl(WriteToLog, null, null, connection, queue) { Dock = DockStyle.Fill };
            var window = new ThemedForm { Text = queue == null ? "Queue Listener" : $"Listener for queue {queue}", Icon = Icon, ClientSize = listener.Size };
            EntraWindowOwners.Register(window);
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
                try { await listener.ShutdownAsync(); }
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
            if (closing) return;
            closing = true;
            lifetime.Cancel();
            try
            {
                await pendingConnectionChange;
                await runningAction;
                await Task.WhenAll(OwnedForms.OfType<MessageForm>().Select(form => form.CancelSendAsync()));
                await ListenerShutdownCoordinator.Shared.StopAndPersistAsync(() => { }, HandleException);
                if (connection != null) await connection.DisposeAsync();
                connection = null;
                readyToClose = true;
                BeginInvoke(new Action(Close));
            }
            catch (Exception ex) { closing = false; HandleException(ex); }
        }
    }
}
