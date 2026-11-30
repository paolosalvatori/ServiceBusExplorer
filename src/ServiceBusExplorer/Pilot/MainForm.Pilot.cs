using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure.Messaging.ServiceBus;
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
        private Task pendingConnectionChange = Task.CompletedTask;
        private bool closing;
        private bool readyToClose;

        public static MainForm SingletonMainForm => mainSingletonMainForm;
        public BodyType MessageBodyType => BodyType.String;
        private string SelectedQueue => serviceBusTreeView.SelectedNode?.Tag as string;

        public MainForm(string argument, string value, string logMessage) : this(logMessage)
        {
            if (argument == "/c") startupConnection = value;
            else WriteToLog("Named connections are available in the Framework application. Use File > Connect for this pilot.");
        }

        public MainForm(string logMessage) : this()
        {
            ThemeManager.RegisterComponents(components);
            fileToolStripMenuItem.DropDownItems.Insert(0, new ToolStripMenuItem("Open message file...", null, OpenMessageFile_Click));
            connectUsingEntraToolStripMenuItem.Visible = false;
            savedConnectionsToolStripMenuItem.Visible = false;
            logOutFromEntraToolStripMenuItem.Visible = false;
            optionsToolStripMenuItem.Visible = false;
            linkLabelNewVersionAvailable.Visible = false;
            actionsToolStripMenuItem.DropDownItems.Clear();
            actionsToolStripMenuItem.DropDownItems.Add("Open message editor", null, sendMessage_Click);
            actionsToolStripMenuItem.DropDownItems.Add("Open queue listener", null, createEntityListenerMenuItem_Click);
            RegisterServiceEditorActions();
            try
            {
                var settings = ConfigurationHelper.GetMainProperties(TwoFilesConfiguration.GetCurrentConfigFileUse(), new MainSettings(), WriteToLog);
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
            serviceBusTreeView.NodeMouseDoubleClick += async (_, e) =>
            {
                if (e.Node.Tag is string) await PeekMessageAsync();
            };
            dashboardControl.OnRefreshRequested = RefreshQueuesAsync;
            dashboardControl.OnRowDoubleClicked = (name, type) =>
            {
                var node = serviceBusTreeView.Nodes.Find(name, true).FirstOrDefault();
                if (node != null) serviceBusTreeView.SelectedNode = node;
            };
            toolStripStatusLabel.Text = ".NET 11 pilot";
            WriteToLog(logMessage);
            WriteToLog("Use File > Connect to browse queues. Event Hubs, Relay, other administration and legacy add-ins are available in the Framework application.");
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
            if (startupConnection != null) await ConnectAsync(startupConnection);
            startupConnection = null;
        }

        private async void connectUsingSASToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using var prompt = new ParameterForm("Connect to Service Bus", new[] { "Connection string" }, new[] { "" });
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
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<string>>> discoverQueues)
        {
            if (closing || !pendingConnectionChange.IsCompleted || HasOpenConnectionWindows())
                return Task.CompletedTask;
            return pendingConnectionChange = SwitchConnectionAsync(createConnection, discoverQueues);
        }

        private bool HasOpenConnectionWindows()
        {
            if (OwnedForms.Length == 0) return false;
            WriteToLog("Close the open message or listener windows before switching connections.");
            return true;
        }

        private async Task SwitchConnectionAsync(Func<DesktopServiceBusConnection> createConnection,
            Func<DesktopServiceBusConnection, CancellationToken, Task<IReadOnlyList<string>>> discoverQueues)
        {
            DesktopServiceBusConnection release = null;
            try
            {
                var candidate = release = createConnection();
                var names = await discoverQueues(candidate, lifetime.Token);
                // Discovery yields the UI thread. A peek, editor or listener can open on the old connection.
                if (closing || HasOpenConnectionWindows()) return;
                release = connection;
                connection = candidate;
                ShowQueueTree(names);
                await RefreshDashboardAsync();
            }
            catch (Exception ex) { if (!closing) HandleException(ex); }
            finally { if (release != null) await release.DisposeAsync(); }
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
                var group = root.Nodes.Add("Queues");
                foreach (string queue in queues.Where(name => name.Contains(filterTreeViewTextBox.Text, StringComparison.OrdinalIgnoreCase)))
                    group.Nodes.Add(new TreeNode(queue) { Name = queue, Tag = queue, ContextMenuStrip = queueContextMenuStrip });
                root.ExpandAll();
                dashboardControl.ApplyFilter(filterTreeViewTextBox.Text);
            }
            finally { serviceBusTreeView.EndUpdate(); }
        }

        private async Task RefreshDashboardAsync()
        {
            var current = connection;
            if (current == null) return;
            try
            {
                var stats = await current.GetQueueRuntimePropertiesAsync(lifetime.Token);
                if (!closing && current == connection) dashboardControl.ShowQueues(stats);
            }
            catch (Exception ex) { if (!closing) HandleException(ex); }
        }

        private async Task RefreshQueuesAsync()
        {
            var current = connection;
            if (current == null) return;
            try
            {
                var names = await current.GetQueuesAsync(lifetime.Token);
                if (!closing && current == connection) { ShowQueueTree(names); await RefreshDashboardAsync(); }
            }
            catch (Exception ex) { if (!closing) HandleException(ex); }
        }

        private async void refreshEntity_Click(object sender, EventArgs e) => await RefreshQueuesAsync();
        private async void refreshEntityMenuItem_Click(object sender, EventArgs e) => await RefreshQueuesAsync();
        private void serviceBusTreeView_NodeMouseClick(object sender, TreeNodeMouseClickEventArgs e) => serviceBusTreeView.SelectedNode = e.Node;

        private async Task PeekMessageAsync()
        {
            var current = connection;
            var queue = SelectedQueue;
            if (current == null || queue == null) return;
            try
            {
                var messages = await current.PeekMessagesAsync(queue, 1, lifetime.Token);
                if (closing || current != connection) return;
                if (messages.Count == 0) WriteToLog($"Queue {queue} has no messages to peek.");
                else new MessageForm(messages[0], current, WriteToLog).Show(this);
            }
            catch (Exception ex) { if (!closing) HandleException(ex); }
        }

        private void sendMessage_Click(object sender, EventArgs e)
        {
            if (closing) return;
            new MessageForm(new DesktopMessage(new ServiceBusMessage("")), connection, WriteToLog).Show(this);
        }

        private void createEntityListenerMenuItem_Click(object sender, EventArgs e)
        {
            if (closing) return;
            var queue = SelectedQueue;
            if (connection != null && queue == null) { WriteToLog("Select a queue to open its listener."); return; }
            var listener = new ListenerControl(WriteToLog, null, null, connection, queue) { Dock = DockStyle.Fill };
            var window = new ThemedForm { Text = queue == null ? "Queue Listener" : $"Listener for queue {queue}", Icon = Icon, ClientSize = listener.Size };
            window.Controls.Add(listener);
            window.Show(this);
        }

        private async void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (readyToClose) return;
            e.Cancel = true;
            if (closing) return;
            closing = true;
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
            catch (Exception ex) { closing = false; HandleException(ex); }
        }
    }
}
