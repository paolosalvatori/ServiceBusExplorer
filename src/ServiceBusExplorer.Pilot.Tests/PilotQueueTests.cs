using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests;

public sealed class PilotQueueTests
{
    private const string NamespaceSas =
        "Endpoint=sb://pilot.servicebus.windows.net/;SharedAccessKeyName=offline;SharedAccessKey=b2ZmbGluZQ==";

    [Theory]
    [InlineData("System browser", "", false)]
    [InlineData("Windows broker", "", false)]
    [InlineData("System browser", "{AB123456-1234-1234-1234-123456789ABC}", false)]
    [InlineData("Windows broker", "(AB123456-1234-1234-1234-123456789ABC)", false)]
    [InlineData("System browser", "", true)]
    public Task EntraMenuSubmitsTheSelectedModeAndDiscoversQueues(string choice, string tenant, bool abandon) => OnDesktopThread(async () =>
    {
        var broker = new Broker();
        var catalog = new EntraCatalog(abandon);
        string submittedHost = null;
        Azure.Identity.InteractiveBrowserCredentialOptions submittedOptions = null;
        using var main = new MainForm(null, (host, options) =>
        {
            submittedHost = host;
            submittedOptions = options;
            return new DesktopServiceBusConnection(broker, catalog);
        }, abandon ? TimeSpan.FromMilliseconds(150) : TimeSpan.FromMinutes(3));
        main.Show();
        SubmitEntraDialog(main, choice, tenant);
        Assert.Equal("sample-ns.servicebus.windows.net", submittedHost);
        Assert.Equal(choice == "System browser" ? typeof(Azure.Identity.InteractiveBrowserCredentialOptions) :
            typeof(Azure.Identity.Broker.InteractiveBrowserCredentialBrokerOptions), submittedOptions.GetType());
        Assert.Equal(tenant.Length == 0 ? "organizations" : "ab123456-1234-1234-1234-123456789abc", submittedOptions.TenantId);
        Assert.True(catalog.RequestToken.CanBeCanceled);
        if (abandon)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            while (!broker.Disposed) await Task.Delay(10, timeout.Token);
            Assert.True(catalog.RequestToken.IsCancellationRequested);
            Assert.Equal("Microsoft Entra sign-in or queue discovery timed out. Connect again to retry.",
                Find<ListBox>(main, "lstLog").Items.Cast<string>().Last());
            await ConnectAsync(main, new Broker());
        }
        Assert.NotEmpty(Find<TreeView>(main, "serviceBusTreeView").Nodes.Find("primary", true));
        await CloseAsync(main);
    });

    [Theory]
    [InlineData("System browser", false)]
    [InlineData("Windows broker", false)]
    [InlineData("System browser", true)]
    [InlineData("Windows broker", true)]
    public Task EntraMenuReportsSignInGuidanceWithoutExceptionDetails(string choice, bool duringEnumeration) => OnDesktopThread(async () =>
    {
        var broker = new Broker();
        var catalog = new FailingEntraCatalog(duringEnumeration);
        using var main = new MainForm(null, (_, _) => new DesktopServiceBusConnection(broker, catalog), TimeSpan.FromMinutes(3));
        main.Show();
        SubmitEntraDialog(main, choice, "");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (!broker.Disposed) await Task.Delay(10, timeout.Token);
        Assert.Equal(duringEnumeration, catalog.Enumerated);
        var messages = Find<ListBox>(main, "lstLog").Items.Cast<string>().ToArray();
        Assert.Equal(choice + " sign-in failed. Enter the namespace's tenant ID and choose a work or school account with access. " +
            "If sign-in is still blocked, ask your administrator to check consent and Conditional Access.", messages.Last());
        Assert.DoesNotContain(messages, message => message.Contains("private"));
        await CloseAsync(main);
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task WindowsBrokerLoadFailureOffersManualBrowserChoice(bool wrapped) => OnDesktopThread(async () =>
    {
        var attempts = 0;
        using var main = new MainForm(null, (_, options) =>
        {
            attempts++;
            Assert.IsType<Azure.Identity.Broker.InteractiveBrowserCredentialBrokerOptions>(options);
            if (!wrapped) throw new DllNotFoundException("private native library path");
            throw new Azure.Identity.AuthenticationFailedException("private account",
                new Microsoft.Identity.Client.MsalClientException("wam_runtime_init_failed", "private native details"));
        }, TimeSpan.FromMinutes(3));
        main.Show();
        SubmitEntraDialog(main, "Windows broker", "");
        var messages = Find<ListBox>(main, "lstLog").Items.Cast<string>().ToArray();
        Assert.Equal("Windows broker could not load or initialize its native component. " +
            "Restore the complete Windows x64 pilot build including msalruntime.dll, or choose File > Connect with Microsoft Entra > System browser.", messages.Last());
        Assert.DoesNotContain(messages, message => message.Contains("private"));
        Assert.Equal(1, attempts);
        await CloseAsync(main);
    });

    [Fact]
    public Task SasConnectionKeepsItsOwnErrorHandling() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        main.Show();
        var broker = new Broker();
        await ConnectAsync(main, broker, new FailingEntraCatalog());
        Assert.Equal("Connection failed (AuthenticationFailedException).", Find<ListBox>(main, "lstLog").Items.Cast<string>().Last());
        Assert.True(broker.Disposed);
        await CloseAsync(main);
    });

    private sealed class FailingEntraCatalog(bool duringEnumeration = false) : QueueCatalog
    {
        internal bool Enumerated;
        public override AsyncPageable<QueueProperties> GetQueuesAsync(CancellationToken cancellationToken = default)
        {
            var error = new Azure.Identity.AuthenticationFailedException("private account and token",
                new Microsoft.Identity.Client.MsalClientException("other", "private wam_runtime_init_failed"));
            if (!duringEnumeration) throw error;
            return new DeferredPages<QueueProperties>(async () =>
            {
                await Task.Yield();
                Enumerated = true;
                throw error;
            });
        }
    }

    [Fact]
    public Task EntraDialogDriverSurfacesUnexpectedOwnedFormCountAndCancelsPrompt() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        using var extra = new Form();
        main.Show();
        extra.Show(main);
        Assert.Throws<Xunit.Sdk.SingleException>(() => SubmitEntraDialog(main, "System browser", ""));
        Assert.Same(extra, Assert.Single(main.OwnedForms));
        extra.Close();
        await CloseAsync(main);
    });

    private static void SubmitEntraDialog(MainForm main, string choice, string tenant)
    {
        System.Runtime.ExceptionServices.ExceptionDispatchInfo dialogError = null;
        using var driver = new System.Windows.Forms.Timer { Interval = 10 };
        driver.Tick += (_, _) =>
        {
            driver.Stop();
            try
            {
                var dialog = Assert.IsType<ParameterForm>(Assert.Single(main.OwnedForms));
                var ok = Find<Button>(dialog, "btnOk");
                Find<TextBox>(dialog, "txtTenant ID (optional)").Text = tenant;
                Assert.False(ok.Enabled);
                Find<TextBox>(dialog, "txtPublic Azure namespace name").Text = "sample-ns";
                Assert.True(ok.Enabled);
                ok.PerformClick();
            }
            catch (Exception ex)
            {
                dialogError = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex);
                foreach (var modal in main.OwnedForms.Append(Form.ActiveForm).Distinct().Where(form => form?.Modal == true))
                    modal.DialogResult = DialogResult.Cancel;
            }
        };
        var file = (ToolStripMenuItem)Assert.Single(main.Controls.OfType<MenuStrip>()).Items["fileToolStripMenuItem"];
        var entra = (ToolStripMenuItem)file.DropDownItems["connectUsingEntraToolStripMenuItem"];
        driver.Start();
        entra.DropDownItems.Cast<ToolStripItem>().Single(item => item.Text == choice).PerformClick();
        dialogError?.Throw();
        Assert.False(driver.Enabled, "The Entra menu did not open a modal dialog.");
    }

    private sealed class EntraCatalog(bool abandon) : QueueCatalog
    {
        internal CancellationToken RequestToken;
        public override AsyncPageable<QueueProperties> GetQueuesAsync(CancellationToken cancellationToken = default)
        {
            RequestToken = cancellationToken;
            if (!abandon) return base.GetQueuesAsync(cancellationToken);
            return new DeferredPages<QueueProperties>(async () =>
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
                throw new InvalidOperationException();
            });
        }
    }

    [Fact]
    public async Task AcceptsANamespaceKeyWithoutOpeningANetworkConnection()
    {
        await using var connection = new DesktopServiceBusConnection(NamespaceSas);
        Assert.Equal("pilot.servicebus.windows.net", connection.FullyQualifiedNamespace);
    }

    [Theory]
    [InlineData(NamespaceSas + ";EntityPath=queue")]
    [InlineData("Endpoint=sb://pilot.servicebus.windows.net/")]
    [InlineData("Endpoint=sb://pilot.servicebus.windows.net/queue;SharedAccessKeyName=offline;SharedAccessKey=b2ZmbGluZQ==")]
    public void RejectsCredentialsOutsideThePilotScope(string connectionString)
    {
        Assert.ThrowsAny<ArgumentException>(() => new DesktopServiceBusConnection(connectionString));
    }

    [Theory]
    [InlineData("session", typeof(InvalidOperationException))]
    [InlineData("unknown", typeof(RequestFailedException))]
    [InlineData("blocked", typeof(RequestFailedException))]
    public async Task RefusesUnsupportedOrUnverifiedQueuesBeforeOpeningDataLinks(string queue, Type expectedError)
    {
        var broker = new Broker();
        await using var connection = new DesktopServiceBusConnection(broker, new QueueCatalog());
        Assert.Equal(new[] { "primary", "secondary" }, await connection.GetQueuesAsync(default));
        var options = new ServiceBusProcessorOptions { ReceiveMode = ServiceBusReceiveMode.ReceiveAndDelete };

        await Assert.ThrowsAsync(expectedError, () => connection.PeekMessageAsync(queue, default));
        await Assert.ThrowsAsync(expectedError, () => connection.SendAsync(queue, new ServiceBusMessage("fresh"), default));
        await Assert.ThrowsAsync(expectedError, () => connection.CreateProcessorAsync(queue, options, default));
        Assert.Equal(0, broker.LinksOpened);
    }

    [Fact]
    public async Task DiscoversAllTopicPagesAndPeeksOnlyTheRequestedNonSessionSubscription()
    {
        var broker = new Broker();
        await using var connection = new DesktopServiceBusConnection(broker, new SubscriptionCatalog());
        Assert.Equal(new[] { "orders", "refunds" }, await connection.GetTopicsAsync(default));
        Assert.Equal(new[] { "shared", "primary" }, await connection.GetSubscriptionsAsync("refunds", default));

        var message = await connection.PeekMessageAsync("refunds", "primary", default);

        Assert.Same(broker.Receiver.Message, message);
        Assert.Equal(("refunds", "primary"), Assert.Single(broker.Subscriptions));
        Assert.Equal(1, broker.LinksOpened);
        Assert.Equal(1, broker.Receiver.Peeks);
        Assert.Equal(1, broker.Receiver.Disposals);
        Assert.Equal(0, broker.Receiver.Completions);
    }

    [Theory]
    [InlineData("session", typeof(InvalidOperationException))]
    [InlineData("other-topic", typeof(InvalidOperationException))]
    [InlineData("other-name", typeof(InvalidOperationException))]
    [InlineData("deleted", typeof(RequestFailedException))]
    public async Task RevalidatesDiscoveredSubscriptionBeforeOpeningReceiver(string change, Type expectedError)
    {
        var broker = new Broker();
        var catalog = new SubscriptionCatalog();
        await using var connection = new DesktopServiceBusConnection(broker, catalog);
        Assert.Contains("shared", await connection.GetSubscriptionsAsync("orders", default));

        catalog.Lookup = (topic, name) => change switch
        {
            "session" => Subscription(topic, name, requiresSession: true),
            "other-topic" => Subscription("refunds", name),
            "other-name" => Subscription(topic, "primary"),
            _ => throw new RequestFailedException(404, "Deleted")
        };

        await Assert.ThrowsAsync(expectedError, () => connection.PeekMessageAsync("orders", "shared", default));
        Assert.Equal(0, broker.LinksOpened);
    }

    [Fact]
    public Task SubscriptionMenuPeeksTheSelectedTopicAndNeverOffersQueueActions() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var broker = new Broker();
        main.Show();
        await ConnectAsync(main, broker, new SubscriptionCatalog());
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        Assert.True(FindActions(main).Enabled);
        var orders = ExpandTopic(tree, "orders");
        tree.SelectedNode = orders;
        await main.PeekMessageAsync();
        Assert.Empty(main.OwnedForms);
        Assert.False(FindActions(main).Enabled);
        tree.SelectedNode = orders.Nodes["shared"];
        var menu = tree.SelectedNode.ContextMenuStrip;
        Assert.Equal(new[] { "Peek message", "Open subscription listener" }, menu.Items.Cast<ToolStripItem>().Select(item => item.Text));
        menu.Show(tree, tree.SelectedNode.Bounds.Location);
        var refunds = ExpandTopic(tree, "refunds");
        tree.SelectedNode = refunds.Nodes["shared"];
        tree.SelectedNode = orders.Nodes["shared"];
        menu.Items[0].PerformClick();
        Assert.Equal(0, broker.LinksOpened);

        tree.SelectedNode = refunds.Nodes["shared"];
        Assert.False(FindActions(main).Enabled);
        menu.Show(tree, tree.SelectedNode.Bounds.Location);
        menu.Items[0].PerformClick();
        var viewer = Assert.IsType<MessageForm>(Assert.Single(main.OwnedForms));
        Assert.Equal("View message from refunds/Subscriptions/shared", viewer.Text);
        Assert.True(Find<MessageBodyEditor>(viewer, "txtMessageText").ReadOnly);
        Assert.False(Find<Label>(viewer, "legend").Visible);
        Assert.False(Find<Button>(viewer, "btnSubmit").Visible);
        Assert.Throws<InvalidOperationException>(() => viewer.CreateMessageForSend());
        Assert.Equal(("refunds", "shared"), Assert.Single(broker.Subscriptions));
        Assert.Equal(1, broker.Receiver.Peeks);
        Assert.Equal(0, broker.Receiver.Completions);
        Assert.Null(broker.Sent);
        Assert.Null(broker.Processor);
        viewer.Close();

        var primary = refunds.Nodes["primary"];
        typeof(TreeView).GetMethod("OnNodeMouseDoubleClick", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(tree, new object[] { new TreeNodeMouseClickEventArgs(primary, MouseButtons.Left, 2, 0, 0) });
        Assert.Equal(("refunds", "primary"), broker.Subscriptions.Last());
        Assert.Equal("View message from refunds/Subscriptions/primary", Assert.Single(main.OwnedForms).Text);
        main.OwnedForms[0].Close();

        Find<DashboardControl>(main, "dashboardControl").OnRowSelected("primary", "Queue");
        Assert.Same(tree.Nodes[0].Nodes[0].Nodes["primary"], tree.SelectedNode);
        Assert.True(FindActions(main).Enabled);
        await CloseAsync(main);
    });

    [Fact]
    public Task ChangingTopicsDuringValidationDoesNotOpenThePreviousSubscription() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var broker = new Broker();
        var validation = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var catalog = new SubscriptionCatalog { ValidationGate = validation.Task };
        main.Show();
        await ConnectAsync(main, broker, catalog);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = ExpandTopic(tree, "orders").Nodes["shared"];
        var first = main.PeekMessageAsync();
        Assert.False(first.IsCompleted);
        tree.SelectedNode = ExpandTopic(tree, "refunds").Nodes["shared"];
        validation.SetResult();
        await first;
        Assert.Empty(main.OwnedForms);
        Assert.Equal(0, broker.LinksOpened);
        await main.PeekMessageAsync();
        Assert.Equal(("refunds", "shared"), Assert.Single(broker.Subscriptions));
        Assert.Single(main.OwnedForms).Close();
        await CloseAsync(main);
    });

    [Fact]
    public Task SwitchingNamespacesDiscardsPendingSubscriptionPeekEvenWithIdenticalNames() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var previous = new Broker();
        var replacement = new Broker("next.servicebus.windows.net");
        var finishPeek = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        previous.Receiver.PeekGate = () => finishPeek.Task;
        main.Show();
        await ConnectAsync(main, previous, new SubscriptionCatalog());
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = ExpandTopic(tree, "orders").Nodes["shared"];
        var peek = main.PeekMessageAsync();
        Assert.Equal(1, previous.Receiver.Peeks);

        var switching = ConnectAsync(main, replacement, new SubscriptionCatalog());
        Assert.False(previous.Disposed);
        Assert.Equal(replacement.FullyQualifiedNamespace, tree.Nodes[0].Text);
        await main.PeekMessageAsync();
        Assert.Equal(0, replacement.LinksOpened);
        tree.SelectedNode = ExpandTopic(tree, "orders").Nodes["shared"];
        finishPeek.SetResult();
        await Task.WhenAll(switching, peek);
        Assert.True(previous.Disposed);
        Assert.Empty(main.OwnedForms);
        await main.PeekMessageAsync();
        Assert.Equal(("orders", "shared"), Assert.Single(replacement.Subscriptions));
        Assert.Equal(1, previous.LinksOpened);
        Assert.Single(main.OwnedForms).Close();
        await CloseAsync(main);
    });

    [Fact]
    public Task PendingSubscriptionDiscoveryCannotPopulateTheReplacementNamespace() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var pending = new TaskCompletionSource<AsyncPageable<SubscriptionProperties>>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var previous = new Broker();
        var catalog = new SubscriptionCatalog { Discovery = () => pending.Task };
        main.Show();
        await ConnectAsync(main, previous, catalog);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        var topics = tree.Nodes[0].Nodes["Topics"];
        topics.Expand();
        topics.Nodes["orders"].Expand();

        var switching = ConnectAsync(main, new Broker("next.servicebus.windows.net"), new SubscriptionCatalog());
        Assert.False(previous.Disposed);
        var orders = ExpandTopic(tree, "orders");
        tree.SelectedNode = orders.Nodes["shared"];
        pending.SetResult(AsyncPageable<SubscriptionProperties>.FromPages(new[]
        {
            Page<SubscriptionProperties>.FromValues(new[] { Subscription("orders", "previous-only") }, null, null)
        }));
        await switching;
        Assert.True(previous.Disposed);
        Assert.Same(orders.Nodes["shared"], tree.SelectedNode);
        Assert.Null(orders.Nodes["previous-only"]);
        await CloseAsync(main);
    });

    [Fact]
    public Task UnavailableTopicDiscoveryLeavesQueueActionsUsable() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var broker = new Broker();
        var catalog = new QueueCatalog();
        main.Show();
        await ConnectAsync(main, broker, catalog);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        Assert.Equal(0, catalog.TopicRequests);
        tree.Nodes[0].Nodes["Topics"].Expand();
        Assert.Equal(1, catalog.TopicRequests);
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        Assert.True(FindActions(main).Enabled);
        await main.PeekMessageAsync();
        Assert.Equal(1, broker.Receiver.Peeks);
        Assert.Empty(broker.Subscriptions);
        Assert.Single(main.OwnedForms).Close();
        await CloseAsync(main);
    });

    [Fact]
    public Task TopicMenuBindsFreshComposerToItsOriginalTopicAndNamespace() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        main.Show();
        var broker = new Broker();
        var catalog = new SubscriptionCatalog { SecondTopic = "primary" };
        await ConnectAsync(main, broker, catalog);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        var orders = ExpandTopic(tree, "orders");
        var topic = ExpandTopic(tree, "primary");
        tree.SelectedNode = orders;
        var menu = orders.ContextMenuStrip;
        var compose = Assert.Single(menu.Items.Cast<ToolStripItem>());
        menu.Show(tree, orders.Bounds.Location);
        tree.SelectedNode = topic;
        compose.PerformClick();
        Assert.Empty(main.OwnedForms);

        tree.SelectedNode = orders;
        var location = topic.Bounds.Location;
        typeof(TreeView).GetMethod("OnNodeMouseClick", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(tree, new object[] { new TreeNodeMouseClickEventArgs(topic, MouseButtons.Right, 1, location.X, location.Y) });
        Assert.Same(topic, tree.SelectedNode);
        menu.Show(tree, location);
        compose.PerformClick();
        var composer = Assert.IsType<MessageForm>(Assert.Single(main.OwnedForms));
        Assert.Equal("Compose message for topic primary", composer.Text);
        var body = Find<MessageBodyEditor>(composer, "txtMessageText");
        Assert.Empty(body.Text);
        body.Text = "fresh topic body";
        tree.SelectedNode = orders.Nodes["primary"];
        var replacement = new Broker("next.servicebus.windows.net");
        await ConnectAsync(main, replacement);
        Find<Button>(composer, "btnSubmit").PerformClick();
        Assert.Equal("primary", catalog.RequestedTopic);
        Assert.Equal("primary", broker.LastSenderQueue);
        Assert.Equal("fresh topic body", broker.Sent.Body.ToString());
        Assert.Equal(1, broker.LinksOpened);
        Assert.Equal(0, replacement.LinksOpened);

        composer.Close();
        catalog.RequestedTopic = null;
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        FindActions(main).DropDownItems[0].PerformClick();
        var queueComposer = Assert.IsType<MessageForm>(Assert.Single(main.OwnedForms));
        Find<MessageBodyEditor>(queueComposer, "txtMessageText").Text = "fresh queue body";
        Find<Button>(queueComposer, "btnSubmit").PerformClick();
        Assert.Equal(2, broker.LinksOpened);
        Assert.Equal("primary", broker.LastSenderQueue);
        Assert.Equal("fresh queue body", broker.Sent.Body.ToString());
        Assert.Equal(0, replacement.LinksOpened);
        Assert.Null(replacement.Sent);
        Assert.Null(catalog.RequestedTopic);
        queueComposer.Close();
        await CloseAsync(main);
    });

    [Theory]
    [InlineData("missing", typeof(RequestFailedException))]
    [InlineData("wrong-name", typeof(InvalidOperationException))]
    [InlineData("session", typeof(InvalidOperationException))]
    public async Task InvalidTopicSendNeverOpensASender(string scenario, Type error)
    {
        var catalog = new SubscriptionCatalog();
        var broker = new Broker();
        await using var connection = new DesktopServiceBusConnection(broker, catalog);
        var message = new ServiceBusMessage("fresh");
        if (scenario == "session") message.SessionId = "unsupported";
        await Assert.ThrowsAsync(error, () => connection.SendToTopicAsync(scenario, message, default));
        Assert.Equal(0, broker.LinksOpened);
        Assert.Null(broker.Sent);
    }

    private static TreeNode ExpandTopic(TreeView tree, string topic)
    {
        var topics = tree.Nodes[0].Nodes["Topics"];
        topics.Expand();
        var branch = topics.Nodes[topic];
        branch.Expand();
        Assert.Equal(new[] { "shared", "primary" }, branch.Nodes.Cast<TreeNode>().Select(node => node.Text));
        return branch;
    }

    [Fact]
    public Task DisconnectedAndRootSelectionsCannotOpenMessageWindows() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        main.Show();
        var actions = FindActions(main);
        Assert.False(actions.Enabled);
        await main.PeekMessageAsync();
        Assert.Empty(main.OwnedForms);

        await ConnectAsync(main, new Broker());
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = tree.Nodes[0];
        Assert.False(actions.Enabled);
        await main.PeekMessageAsync();
        Assert.Empty(main.OwnedForms);
        await CloseAsync(main);
    });

    [Fact]
    public Task PeekIsReadOnlyAndASeparateComposerSendsOnlyToItsBoundQueue() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var broker = new Broker();
        main.Show();
        await ConnectAsync(main, broker);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        var queues = tree.Nodes[0].Nodes[0].Nodes;
        Assert.Equal(2, queues.Count);
        tree.SelectedNode = queues["primary"];
        await main.PeekMessageAsync();
        var viewer = Assert.IsType<MessageForm>(Assert.Single(main.OwnedForms));
        var preview = Find<MessageBodyEditor>(viewer, "txtMessageText");
        Assert.True(preview.ReadOnly);
        Assert.Equal("already queued", preview.Text);
        var properties = Find<DataGridView>(viewer, "propertiesDataGridView");
        Assert.True(properties.ReadOnly);
        Assert.Contains(properties.Rows.Cast<DataGridViewRow>(), row =>
            row.Cells.Cast<DataGridViewCell>().Any(cell => Equals(cell.Value, "fixture-property")));
        var headers = Find<PropertyGrid>(viewer, "messagePropertyGrid").SelectedObject;
        Assert.All(TypeDescriptor.GetProperties(headers).Cast<PropertyDescriptor>(), property => Assert.True(property.IsReadOnly));
        Assert.False(Find<Button>(viewer, "btnSubmit").Visible);
        Assert.Throws<InvalidOperationException>(() => viewer.CreateMessageForSend());
        await viewer.SendComposedMessageAsync();
        Assert.Equal(1, broker.Receiver.Peeks);
        Assert.Equal(0, broker.Receiver.Completions);
        Assert.Null(broker.Sent);

        FindActions(main).DropDownItems[0].PerformClick();
        var composer = Assert.IsType<MessageForm>(Assert.Single(main.OwnedForms, form => form != viewer));
        var editor = Find<MessageBodyEditor>(composer, "txtMessageText");
        Assert.Empty(editor.Text);
        var details = Find<PropertyGrid>(composer, "messagePropertyGrid");
        Assert.Equal(DockStyle.Fill, details.Dock);
        Assert.True(details.Width >= 300, "The default properties panel should fit long property names.");
        Assert.False(editor.ReadOnly);
        Assert.True(Find<Label>(composer, "legend").Visible);
        Assert.False(Find<CheckBox>(composer, "chkAutoindent").Enabled);
        editor.Text = "fresh";
        tree.SelectedNode = queues["secondary"];
        await composer.SendComposedMessageAsync();
        Assert.Equal("primary", broker.LastSenderQueue);
        Assert.Equal("fresh", broker.Sent.Body.ToString());
        Assert.NotEqual("received-id", broker.Sent.MessageId);
        Assert.Empty(broker.Sent.ApplicationProperties);

        var replacement = new Broker();
        await ConnectAsync(main, replacement);
        Assert.Equal(0, replacement.LinksOpened);
        Assert.False(broker.Disposed);
        composer.Close();
        viewer.Close();
        await CloseAsync(main);
        Assert.True(broker.Disposed);
    });

    [Fact]
    public Task ComposerRejectsDuplicatePropertyNamesAndCanSendAfterCorrection() => OnDesktopThread(async () =>
    {
        var broker = new Broker();
        await using var connection = new DesktopServiceBusConnection(broker, new QueueCatalog());
        var log = new List<string>();
        using var composer = MessageForm.CreateComposer("primary", connection, (message, _) => log.Add(message));
        var grid = Find<DataGridView>(composer, "propertiesDataGridView");
        var binding = Assert.IsType<BindingSource>(grid.DataSource);
        var properties = Assert.IsType<BindingList<MessagePropertyInfo>>(binding.DataSource);
        var first = new MessagePropertyInfo("customer-id", "String", "first");
        var duplicate = new MessagePropertyInfo("customer-id", "String", "second");
        properties.Add(first);
        properties.Add(duplicate);

        await composer.SendComposedMessageAsync();

        Assert.Null(broker.Sent);
        Assert.Equal(0, broker.LinksOpened);
        Assert.Contains(log, message => message.Contains(
            "A custom property named 'customer-id' already exists. Use a unique name for each property.",
            StringComparison.Ordinal));

        duplicate.Key = "customer-region";
        await composer.SendComposedMessageAsync();

        Assert.Equal("first", broker.Sent.ApplicationProperties["customer-id"]);
        Assert.Equal("second", broker.Sent.ApplicationProperties["customer-region"]);
    });

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public Task ComposerRejectsUnnamedPropertyValuesAndCanSendAfterCorrection(string key) => OnDesktopThread(async () =>
    {
        var broker = new Broker();
        await using var connection = new DesktopServiceBusConnection(broker, new QueueCatalog());
        var log = new List<string>();
        using var composer = MessageForm.CreateComposer("primary", connection, (message, _) => log.Add(message));
        var grid = Find<DataGridView>(composer, "propertiesDataGridView");
        var binding = Assert.IsType<BindingSource>(grid.DataSource);
        var properties = Assert.IsType<BindingList<MessagePropertyInfo>>(binding.DataSource);
        properties.Add(new MessagePropertyInfo());
        var unnamed = new MessagePropertyInfo(key, "String", "west");
        properties.Add(unnamed);

        await composer.SendComposedMessageAsync();

        Assert.Null(broker.Sent);
        Assert.Equal(0, broker.LinksOpened);
        Assert.Contains(log, message => message.Contains("Enter a name for each custom property with a value.",
            StringComparison.Ordinal));

        unnamed.Key = "region";
        await composer.SendComposedMessageAsync();

        Assert.Single(broker.Sent.ApplicationProperties);
        Assert.Equal("west", broker.Sent.ApplicationProperties["region"]);
    });

    [Fact]
    public Task NonSessionListenerHidesAutoRenewAndFitsReceiveMode() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var (window, listener) = await OpenListenerAsync(main, new Broker());
        var options = Find<Grouper>(listener, "grouperOptions");
        var autoRenew = Find<Label>(options, "lblAutoRenewTimeout");
        var timeout = Find<NumericTextBox>(options, "txtAutoRenewTimeout");
        var label = Find<Label>(options, "lblReceiveMode");
        var mode = Find<ComboBox>(options, "cboReceivedMode");
        Assert.Equal("Auto-renew (sec):", autoRenew.Text);
        Assert.Equal("Receive Mode:", label.Text);

        AssertLayout();
        // Exercise the narrow runner layout on larger desktops too.
        window.ClientSize = new System.Drawing.Size(Math.Min(window.ClientSize.Width, 1024), window.ClientSize.Height);
        AssertLayout();
        await CloseAsync(window);
        await CloseAsync(main);

        void AssertLayout()
        {
            // Session fields keep their designer positions. Receive Mode is the last visible column.
            Assert.False(autoRenew.Visible);
            Assert.False(timeout.Visible);
            foreach (var control in new Control[] { label, mode })
            {
                Assert.Same(options, control.Parent);
                Assert.True(control.Visible, $"{control.Name} should be visible.");
                Assert.True(control.Width > 0 && control.Height > 0 && options.ClientRectangle.Contains(control.Bounds),
                    $"{control.Name} bounds {control.Bounds} should fit within {options.ClientRectangle}.");
            }
            Assert.True(label.Width >= label.PreferredSize.Width && label.Height >= label.PreferredSize.Height,
                $"{label.Name} bounds {label.Bounds} should fit its preferred size {label.PreferredSize}.");
        }
    });

    [Fact]
    public Task ListenerStartsInPeekLockAndCompletesThroughTheReceivedDelivery() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var broker = new Broker();
        var (window, listener) = await OpenListenerAsync(main, broker);
        var mode = Find<ComboBox>(listener, "cboReceivedMode");
        Assert.False(mode.Enabled);
        Assert.Equal("PeekLock", Assert.Single(mode.Items));
        Find<Button>(listener, "btnStart").PerformClick();
        Assert.NotNull(broker.Processor);
        Assert.Equal("primary", broker.ProcessorQueue);
        Assert.Equal(ServiceBusReceiveMode.PeekLock, broker.ProcessorOptions.ReceiveMode);
        Assert.False(broker.ProcessorOptions.AutoCompleteMessages);
        await broker.Processor.DeliverAsync(broker.Receiver);
        Assert.Equal(1, broker.Receiver.Completions);
        Assert.Equal("received-id", broker.Receiver.Completed.MessageId);
        await CloseAsync(window);
        await CloseAsync(main);
    });

    [Theory]
    [InlineData("session", typeof(InvalidOperationException))]
    [InlineData("wrong topic", typeof(InvalidOperationException))]
    [InlineData("deleted", typeof(RequestFailedException))]
    public async Task SubscriptionListenerRevalidatesBeforeOpeningProcessor(string scenario, Type expected)
    {
        var broker = new Broker();
        var catalog = new SubscriptionCatalog
        {
            Lookup = (topic, name) => scenario switch
            {
                "session" => Subscription(topic, name, requiresSession: true),
                "wrong topic" => Subscription("other", name),
                _ => throw new RequestFailedException(404, "Deleted")
            }
        };
        await using var connection = new DesktopServiceBusConnection(broker, catalog);
        await Assert.ThrowsAsync(expected, () => connection.CreateSubscriptionProcessorAsync("orders", "shared", default));
        Assert.Equal(0, broker.LinksOpened);
    }

    [Fact]
    public Task SubscriptionListenerSettlesOnlyTheSelectedLockedDeliveryOnItsOriginalConnection() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        main.Show();
        var broker = new Broker();
        var catalog = new SubscriptionCatalog();
        await ConnectAsync(main, broker, catalog);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        var orders = ExpandTopic(tree, "orders").Nodes["shared"];
        var refunds = ExpandTopic(tree, "refunds").Nodes["shared"];
        tree.SelectedNode = orders;
        typeof(TreeView).GetMethod("OnNodeMouseClick", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(tree, new object[] { new TreeNodeMouseClickEventArgs(refunds, MouseButtons.Right, 1, 0, 0) });
        refunds.ContextMenuStrip.Show(tree, refunds.Bounds.Location);
        refunds.ContextMenuStrip.Items[1].PerformClick();
        var window = Assert.Single(main.OwnedForms);
        Assert.Equal("Listener for refunds/Subscriptions/shared", window.Text);
        tree.SelectedNode = orders;
        var replacement = new Broker("next.servicebus.windows.net");
        await ConnectAsync(main, replacement);
        Find<Button>(window, "start").PerformClick();
        Assert.Equal(("refunds", "shared"), broker.ProcessorSubscription);
        Assert.Equal(ServiceBusReceiveMode.PeekLock, broker.ProcessorOptions.ReceiveMode);
        Assert.False(broker.ProcessorOptions.AutoCompleteMessages);
        var list = Find<ListBox>(window, "deliveries");
        var button = Find<Button>(window, "complete");
        var processor = broker.Processor;
        var wrong = new RecordingReceiver("orders/Subscriptions/shared");
        await Assert.ThrowsAsync<InvalidOperationException>(() => processor.DeliverAsync(wrong));
        Assert.Equal(0, wrong.Completions);
        Assert.Equal(2, broker.ProcessorOptions.MaxConcurrentCalls);
        Assert.Equal(TimeSpan.Zero, broker.ProcessorOptions.MaxAutoLockRenewalDuration);
        Assert.True(list.HorizontalScrollbar);
        var first = new RecordingReceiver("refunds/Subscriptions/shared", id: "alpha", sequence: 41);
        var selected = new RecordingReceiver("refunds/Subscriptions/shared", id: "beta", sequence: 42);
        var pending = processor.DeliverAsync(first);
        var completing = processor.DeliverAsync(selected);
        await list.InvokeAsync(() => { });
        Assert.Equal(new[] { "41   alpha", "42   beta" }, list.Items.Cast<object>().Select(row => row.ToString()));
        Assert.Equal(0, first.Completions);
        Assert.Equal(0, selected.Completions);
        list.SelectedIndex = 1;
        button.PerformClick();
        await completing;
        Assert.Same(selected.Message, selected.Completed);
        Assert.Equal(1, selected.Completions);
        Assert.Equal(0, first.Completions);

        // A fresh validation must reject the surviving delivery if its target changed.
        catalog.Lookup = (_, name) => Subscription("orders", name);
        list.SelectedIndex = 0;
        button.PerformClick();
        await pending;
        Assert.Contains("Delivery 41: not completed", Find<TextBox>(window, "outcomes").Text);
        Assert.Equal(0, first.Completions);

        var closing = processor.DeliverAsync(first);
        processor.Drain = closing;
        await list.InvokeAsync(() => { });
        Assert.Single(list.Items.Cast<object>());
        await CloseAsync(window);
        await closing;
        Assert.Equal(0, first.Completions);
        Assert.True(processor.Closed);
        Assert.False(broker.Disposed);
        await ConnectAsync(main, replacement);
        Assert.True(broker.Disposed);
        Assert.Equal(0, replacement.LinksOpened);
        await CloseAsync(main);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task FailedListenerStartRetriesOnlyAfterSuccessfulCleanup(bool cleanupFails) => OnDesktopThread(async () =>
    {
        var failed = new RecordingProcessor
        {
            Startup = Task.FromException(new InvalidOperationException("startup error")),
            FailNextClose = cleanupFails
        };
        var broker = new Broker { NextSubscriptionProcessor = failed };
        await using var connection = new DesktopServiceBusConnection(broker, new SubscriptionCatalog());
        using var window = new Form();
        var listener = new SubscriptionListener(connection, "orders", "shared");
        window.Controls.Add(listener);
        window.Show();
        var start = Find<Button>(window, "start");
        start.PerformClick();
        if (cleanupFails)
        {
            Assert.False(start.Enabled);
            var outcomes = Find<TextBox>(window, "outcomes").Text;
            Assert.Contains("startup error", outcomes);
            Assert.Contains("cleanup error", outcomes);
            Assert.Equal(1, failed.Stops);
            Assert.False(failed.Closed);
            var late = new RecordingReceiver("orders/Subscriptions/shared");
            await failed.DeliverAsync(late);
            Assert.Empty(Find<ListBox>(window, "deliveries").Items.Cast<object>());
            Assert.Equal(0, late.Completions);
            start.PerformClick();
            Assert.Equal(1, broker.LinksOpened);
        }
        else
        {
            Assert.True(failed.Closed);
            Assert.True(start.Enabled);
            Assert.Contains("startup error", Assert.Single(listener.Controls.OfType<Label>()).Text);
            start.PerformClick();
            Assert.Equal(2, broker.LinksOpened);
            Assert.NotSame(failed, broker.Processor);
        }
        await listener.ShutdownAsync();
        Assert.True(failed.Closed);
        Assert.True(broker.Processor.Closed);
        Assert.False(start.Enabled);
    });

    [Theory]
    [InlineData("unselected")]
    [InlineData("validation")]
    [InlineData("settlement")]
    [InlineData("already expired")]
    public Task LockExpiryStopsReceivingAndReportsRequestedOutcome(string phase) => OnDesktopThread(async () =>
    {
        var catalog = new SubscriptionCatalog();
        var broker = new Broker();
        await using var connection = new DesktopServiceBusConnection(broker, catalog);
        using var window = new Form();
        var listener = new SubscriptionListener(connection, "orders", "shared");
        window.Controls.Add(listener);
        window.Show();
        Find<Button>(window, "start").PerformClick();
        var processor = broker.Processor;
        var receiver = new RecordingReceiver("orders/Subscriptions/shared", sequence: 17,
            lockDuration: phase == "already expired" ? TimeSpan.FromSeconds(-1) : TimeSpan.FromSeconds(2));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (phase == "validation") catalog.ValidationGate = gate.Task;
        if (phase == "settlement") receiver.SettlementGate = gate.Task;
        var callback = processor.DeliverAsync(receiver);
        processor.Drain = callback;
        var list = Find<ListBox>(window, "deliveries");
        await list.InvokeAsync(() => { });
        if (phase != "already expired")
        {
            Assert.Equal("17   received-id", Assert.Single(list.Items.Cast<object>()).ToString());
            if (phase != "unselected")
            {
                list.SelectedIndex = 0;
                Find<Button>(window, "complete").PerformClick();
            }
        }
        await callback.WaitAsync(TimeSpan.FromSeconds(8));
        // The listener must have initiated the stop itself.
        Assert.Equal(1, processor.Stops);
        await listener.ShutdownAsync();
        Assert.True(processor.Closed);
        Assert.Empty(list.Items.Cast<object>());
        Assert.Equal(0, receiver.Completions);
        var outcome = Find<TextBox>(window, "outcomes").Text;
        if (phase == "validation") Assert.Contains("Delivery 17: not completed", outcome);
        else if (phase == "settlement") Assert.Contains("Delivery 17: completion unconfirmed", outcome);
        else Assert.Empty(outcome);
        await processor.DeliverAsync(receiver);
        Assert.Empty(list.Items.Cast<object>());
        Assert.Equal(0, receiver.Completions);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CloseDrainsOnlyTheAcceptedDeliveryEvenWithDuplicateIds(bool blockValidation) => OnDesktopThread(async () =>
    {
        var broker = new Broker();
        var catalog = new SubscriptionCatalog();
        await using var connection = new DesktopServiceBusConnection(broker, catalog);
        using var window = new Form();
        var listener = new SubscriptionListener(connection, "orders", "shared");
        window.Controls.Add(listener);
        window.Show();
        Find<Button>(window, "start").PerformClick();
        var processor = broker.Processor;
        var other = new RecordingReceiver("orders/Subscriptions/shared", sequence: 3);
        var chosen = new RecordingReceiver("orders/Subscriptions/shared", sequence: 4);
        var pending = processor.DeliverAsync(other);
        var settling = processor.DeliverAsync(chosen);
        processor.Drain = Task.WhenAll(pending, settling);
        var list = Find<ListBox>(window, "deliveries");
        await list.InvokeAsync(() => { });
        Assert.Equal(new[] { "3   received-id", "4   received-id" }, list.Items.Cast<object>().Select(row => row.ToString()));
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (blockValidation) catalog.ValidationGate = gate.Task;
        else chosen.SettlementGate = gate.Task;
        list.SelectedIndex = 1;
        Find<Button>(window, "complete").PerformClick();
        if (!blockValidation) await chosen.Settling.Task;
        var closing = listener.ShutdownAsync();
        await pending;
        Assert.False(closing.IsCompleted);
        Assert.False(processor.Closed);
        gate.SetResult();
        await closing;
        Assert.True(processor.Closed);
        Assert.Equal(0, other.Completions);
        Assert.Equal(1, chosen.Completions);
        Assert.Same(chosen.Message, chosen.Completed);
        Assert.Contains("Delivery 4: completed", Find<TextBox>(window, "outcomes").Text);
    });

    [Fact]
    public Task DashboardClicksSelectTheQueueEvenWhenTheTreeIsFiltered() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        main.Show();
        await ConnectAsync(main, new Broker());
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        var dashboard = Find<DashboardControl>(main, "dashboardControl");
        dashboard.ShowQueues(new[] { ServiceBusModelFactory.QueueRuntimeProperties("secondary") }, "");
        var grid = Assert.Single(dashboard.Controls.OfType<DataGridView>());
        var toolbar = Assert.Single(dashboard.Controls.OfType<Panel>(), panel => panel.Controls.OfType<CheckBox>().Any());
        Assert.Single(toolbar.Controls.OfType<CheckBox>(), check => check.Text == "Sync with treeview").Checked = false;
        Find<TextBox>(main, "filterTreeViewTextBox").Text = "primary";
        typeof(DataGridView).GetMethod("OnCellClick", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(grid, new object[] { new DataGridViewCellEventArgs(0, 0) });
        Assert.Equal("secondary", tree.SelectedNode.Tag);
        FindActions(main).DropDownItems[0].PerformClick();
        var composer = Assert.IsType<MessageForm>(Assert.Single(main.OwnedForms));
        Assert.Contains("secondary", composer.Text);
        composer.Close();
        dashboard.ShowQueues(new[] { ServiceBusModelFactory.QueueRuntimeProperties("removed") }, "");
        typeof(DataGridView).GetMethod("OnCellClick", BindingFlags.Instance | BindingFlags.NonPublic)
            .Invoke(grid, new object[] { new DataGridViewCellEventArgs(0, 0) });
        Assert.Null(tree.SelectedNode);
        Assert.False(FindActions(main).Enabled);
        await CloseAsync(main);
    });

    [Fact]
    public Task SwitchingConnectionsDoesNotCarrySelectionOrDisposeAPendingPeek() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var previous = new Broker();
        var peekStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishPeek = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        previous.Receiver.PeekGate = () => { peekStarted.SetResult(); return finishPeek.Task; };
        main.Show();
        await ConnectAsync(main, previous);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        var peek = main.PeekMessageAsync();
        await peekStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var switching = ConnectAsync(main, new Broker());
        Assert.False(previous.Disposed);
        Assert.False(FindActions(main).Enabled);
        Assert.Null(tree.SelectedNode?.Tag);
        finishPeek.SetResult();
        await Task.WhenAll(peek, switching).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(previous.Disposed);
        Assert.Empty(main.OwnedForms);
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        Assert.True(FindActions(main).Enabled);
        await CloseAsync(main);
    });

    [Fact]
    public Task SwitchingConnectionsClearsDashboardBeforeFailedStatistics() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        main.Show();
        await ConnectAsync(main, new Broker());
        var dashboard = Find<DashboardControl>(main, "dashboardControl");
        dashboard.ShowQueues(new[] { ServiceBusModelFactory.QueueRuntimeProperties("primary") }, "");
        var grid = Assert.Single(dashboard.Controls.OfType<DataGridView>());
        Assert.Single(grid.Rows.Cast<DataGridViewRow>());
        var statsStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stats = new TaskCompletionSource<AsyncPageable<QueueRuntimeProperties>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var catalog = new QueueCatalog { RuntimeProperties = () => { statsStarted.SetResult(); return stats.Task; } };
        var switching = main.ConnectAsync(() => new DesktopServiceBusConnection(new Broker(), catalog),
            (connection, token) => connection.GetQueuesAsync(token));
        await statsStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(grid.Rows.Cast<DataGridViewRow>());
        stats.SetException(new InvalidOperationException("statistics failed"));
        await switching;
        Assert.Empty(grid.Rows.Cast<DataGridViewRow>());
        await CloseAsync(main);
    });

    [Fact]
    public Task FilteredListenerTracksNewMessagesAndClear() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var broker = new Broker();
        main.Show();
        await ConnectAsync(main, broker);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        FindActions(main).DropDownItems[1].PerformClick();
        var window = Assert.Single(main.OwnedForms);
        var listener = Assert.IsType<ListenerControl>(Assert.Single(window.Controls));
        Find<Button>(listener, "btnStart").PerformClick();
        listener.mainTabControl.SelectedIndex = 1;
        var grid = Find<DataGridView>(listener, "messagesDataGridView");
        await broker.Processor.DeliverAsync(broker.Receiver);
        listener.ApplyPilotMessageFilter("received");
        Assert.Single(grid.Rows.Cast<DataGridViewRow>());
        var filteredView = Assert.IsType<BindingSource>(grid.DataSource).DataSource;
        await broker.Processor.DeliverAsync(broker.Receiver, "RECEIVED-next");
        await broker.Processor.DeliverAsync(broker.Receiver, "other");
        Assert.Equal(2, grid.Rows.Count);
        Assert.Same(filteredView, Assert.IsType<BindingSource>(grid.DataSource).DataSource);
        Find<Button>(listener, "btnClear").PerformClick();
        Assert.Empty(grid.Rows.Cast<DataGridViewRow>());
        await broker.Processor.DeliverAsync(broker.Receiver, "received-after-clear");
        Assert.Single(grid.Rows.Cast<DataGridViewRow>());
        listener.ApplyPilotMessageFilter("");
        Assert.Single(grid.Rows.Cast<DataGridViewRow>());
        await CloseAsync(window);
        await CloseAsync(main);
    });

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task NormalCloseWaitsForComposerValidationOrSend(bool pauseValidation) => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var broker = new Broker();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var catalog = new QueueCatalog();
        if (pauseValidation) catalog.QueueGate = () => { started.SetResult(); return gate.Task; };
        else broker.SendGate = () => { started.SetResult(); return gate.Task; };
        main.Show();
        await main.ConnectAsync(() => new DesktopServiceBusConnection(broker, catalog),
            (connection, token) => connection.GetQueuesAsync(token));
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        FindActions(main).DropDownItems[0].PerformClick();
        var composer = Assert.IsType<MessageForm>(Assert.Single(main.OwnedForms));
        Find<MessageBodyEditor>(composer, "txtMessageText").Text = "fresh";
        var send = composer.SendComposedMessageAsync();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        main.Close();
        Assert.False(main.IsDisposed);
        Assert.False(composer.IsDisposed);
        Assert.False(broker.Disposed);
        gate.SetResult();
        await send.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal("fresh", broker.Sent.Body.ToString());
        await CloseAsync(main);
        Assert.True(broker.Disposed);
    });

    [Fact]
    public Task ConnectWhileSwitchingReportsBusyWithoutStartingAnotherSwitch() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        main.Show();
        var discovery = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var switching = main.ConnectAsync(() => new DesktopServiceBusConnection(new Broker(), new QueueCatalog()),
            (_, _) => discovery.Task);
        string[] log;
        bool secondConnectionStarted = false;
        try
        {
            await main.ConnectAsync(() =>
            {
                secondConnectionStarted = true;
                return new DesktopServiceBusConnection(new Broker(), new QueueCatalog());
            }, (_, _) => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>()));
            log = Find<ListBox>(main, "lstLog").Items.Cast<string>().ToArray();
        }
        finally
        {
            discovery.TrySetResult(Array.Empty<string>());
            await switching.WaitAsync(TimeSpan.FromSeconds(5));
            await CloseAsync(main);
        }
        Assert.False(secondConnectionStarted);
        Assert.Contains("A connection change is already in progress. Wait for it to finish before connecting again.", log);
    });

    [Fact]
    public Task ComposerCannotStartSendingDuringOwnerShutdown() => OnDesktopThread(async () =>
    {
        using var main = new MainForm(null);
        var broker = new Broker();
        main.Show();
        await ConnectAsync(main, broker);
        var discovery = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var switching = main.ConnectAsync(() => new DesktopServiceBusConnection(new Broker(), new QueueCatalog()),
            (_, _) => discovery.Task);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        FindActions(main).DropDownItems[0].PerformClick();
        var composer = Assert.IsType<MessageForm>(Assert.Single(main.OwnedForms));
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        main.FormClosed += (_, _) => closed.TrySetResult();
        main.Close();
        Assert.False(Find<Button>(composer, "btnSubmit").Enabled);
        await composer.SendComposedMessageAsync();
        Assert.Null(broker.Sent);
        discovery.SetResult(Array.Empty<string>());
        await switching.WaitAsync(TimeSpan.FromSeconds(5));
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(broker.Disposed);
    });

    [Fact]
    public async Task QueueClientForcesPeekLockEvenWithAnUnsupportedCallerOption()
    {
        var broker = new Broker();
        await using var connection = new DesktopServiceBusConnection(broker, new QueueCatalog());
        await using var processor = await connection.CreateProcessorAsync("primary",
            new ServiceBusProcessorOptions { ReceiveMode = ServiceBusReceiveMode.ReceiveAndDelete }, default);
        Assert.Equal(ServiceBusReceiveMode.PeekLock, broker.ProcessorOptions.ReceiveMode);
    }

    private static T Find<T>(Control parent, string name) where T : Control =>
        Assert.IsType<T>(Assert.Single(parent.Controls.Find(name, true)));

    private static ToolStripMenuItem FindActions(Form form) =>
        Assert.IsType<ToolStripMenuItem>(Assert.Single(form.Controls.OfType<MenuStrip>()).Items["actionsToolStripMenuItem"]);

    private static Task ConnectAsync(MainForm main, Broker broker, QueueCatalog catalog = null) =>
        main.ConnectAsync(() => new DesktopServiceBusConnection(broker, catalog ?? new QueueCatalog()),
            (connection, token) => connection.GetQueuesAsync(token));

    private static async Task<(Form Window, ListenerControl Listener)> OpenListenerAsync(MainForm main, Broker broker)
    {
        main.Show();
        await ConnectAsync(main, broker);
        var tree = Find<TreeView>(main, "serviceBusTreeView");
        tree.SelectedNode = tree.Nodes[0].Nodes[0].Nodes["primary"];
        FindActions(main).DropDownItems[1].PerformClick();
        var window = Assert.Single(main.OwnedForms);
        return (window, Assert.IsType<ListenerControl>(Assert.Single(window.Controls)));
    }

    private static async Task CloseAsync(Form form)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        form.FormClosed += (_, _) => closed.TrySetResult();
        form.Close();
        await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    private static Task OnDesktopThread(Func<Task> action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            using var dispatcher = new Control();
            dispatcher.CreateControl();
            dispatcher.BeginInvoke(new Action(async () =>
            {
                try { await action(); completion.SetResult(); }
                catch (Exception error) { completion.SetException(error); }
                finally { Application.ExitThread(); }
            }));
            Application.Run();
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }

    private static SubscriptionProperties Subscription(string topic, string name, bool requiresSession = false) =>
        ServiceBusModelFactory.SubscriptionProperties(topic, name, TimeSpan.FromMinutes(1), requiresSession,
            TimeSpan.FromDays(1), TimeSpan.MaxValue, false, 10, true, EntityStatus.Active, null, null, "");

    private sealed class SubscriptionCatalog : QueueCatalog
    {
        internal Func<string, string, SubscriptionProperties> Lookup = (topic, name) => Subscription(topic, name);
        internal Task ValidationGate = Task.CompletedTask;
        internal Func<Task<AsyncPageable<SubscriptionProperties>>> Discovery;

        public override AsyncPageable<TopicProperties> GetTopicsAsync(CancellationToken cancellationToken = default) =>
            AsyncPageable<TopicProperties>.FromPages(new[]
            {
                Page<TopicProperties>.FromValues(new[] { Topic("orders") }, "next", null),
                Page<TopicProperties>.FromValues(new[] { Topic(SecondTopic) }, null, null)
            });

        internal string RequestedTopic;
        internal string SecondTopic = "refunds";

        public override Task<Response<TopicProperties>> GetTopicAsync(string topicName, CancellationToken cancellationToken = default)
        {
            RequestedTopic = topicName;
            if (topicName == "missing") throw new RequestFailedException(404, "Deleted");
            return Task.FromResult(Response.FromValue(Topic(topicName == "wrong-name" ? "other" : topicName), null));
        }

        private static TopicProperties Topic(string name) => ServiceBusModelFactory.TopicProperties(name, 1024, false,
            TimeSpan.FromDays(1), TimeSpan.MaxValue, TimeSpan.FromMinutes(10), true, EntityStatus.Active, false, 256);

        public override AsyncPageable<SubscriptionProperties> GetSubscriptionsAsync(string topicName,
            CancellationToken cancellationToken = default)
        {
            if (Discovery != null) return new DeferredPages<SubscriptionProperties>(Discovery);
            return AsyncPageable<SubscriptionProperties>.FromPages(new[]
            {
                Page<SubscriptionProperties>.FromValues(new[] { Subscription(topicName, "shared"),
                    Subscription(topicName, "session", requiresSession: true) }, "next", null),
                Page<SubscriptionProperties>.FromValues(new[] { Subscription("other", "unrelated"),
                    Subscription(topicName, "primary") }, null, null)
            });
        }

        public override async Task<Response<SubscriptionProperties>> GetSubscriptionAsync(string topicName,
            string subscriptionName, CancellationToken cancellationToken = default)
        {
            await ValidationGate.WaitAsync(cancellationToken);
            return Response.FromValue(Lookup(topicName, subscriptionName), null);
        }
    }

    private class QueueCatalog : ServiceBusAdministrationClient
    {
        internal int TopicRequests;
        public override AsyncPageable<TopicProperties> GetTopicsAsync(CancellationToken cancellationToken = default)
        {
            TopicRequests++;
            throw new RequestFailedException(403, "Forbidden");
        }

        internal Func<Task> QueueGate;
        internal Func<Task<AsyncPageable<QueueRuntimeProperties>>> RuntimeProperties;
        public override AsyncPageable<QueueProperties> GetQueuesAsync(CancellationToken cancellationToken = default) =>
            AsyncPageable<QueueProperties>.FromPages(new[] { Page<QueueProperties>.FromValues(
                new[] { Queue("primary"), Queue("session"), Queue("secondary") }, null, null) });

        public override AsyncPageable<QueueRuntimeProperties> GetQueuesRuntimePropertiesAsync(CancellationToken cancellationToken = default) =>
            RuntimeProperties == null
                ? AsyncPageable<QueueRuntimeProperties>.FromPages(Array.Empty<Page<QueueRuntimeProperties>>())
                : new DeferredPages<QueueRuntimeProperties>(RuntimeProperties);

        public override async Task<Response<QueueProperties>> GetQueueAsync(string name, CancellationToken cancellationToken = default)
        {
            if (QueueGate != null) await QueueGate();
            return name switch
            {
                "primary" or "secondary" or "session" => Response.FromValue(Queue(name), null),
                "blocked" => throw new RequestFailedException(403, "Forbidden"),
                _ => throw new RequestFailedException(404, "Unknown queue")
            };
        }

        protected sealed class DeferredPages<T>(Func<Task<AsyncPageable<T>>> getPages) : AsyncPageable<T>
        {
            public override async IAsyncEnumerable<Page<T>> AsPages(
                string continuationToken = null, int? pageSizeHint = null)
            {
                await foreach (var page in (await getPages()).AsPages(continuationToken, pageSizeHint))
                    yield return page;
            }
        }

        private static QueueProperties Queue(string name) => ServiceBusModelFactory.QueueProperties(name,
            TimeSpan.FromMinutes(1), 1024, false, name == "session", TimeSpan.FromDays(1), TimeSpan.MaxValue, false,
            TimeSpan.FromMinutes(10), 10, true, EntityStatus.Active, null, null, userMetadata: "", enablePartitioning: false);
    }

    private sealed class Broker(string host = "pilot.servicebus.windows.net") : ServiceBusClient
    {
        internal readonly RecordingReceiver Receiver = new();
        internal ServiceBusMessage Sent;
        internal string LastSenderQueue;
        internal string ProcessorQueue;
        internal (string Topic, string Subscription) ProcessorSubscription;
        internal ServiceBusProcessorOptions ProcessorOptions;
        internal RecordingProcessor Processor;
        internal int LinksOpened;
        internal bool Disposed;
        internal Func<Task> SendGate;

        internal readonly List<(string Topic, string Subscription)> Subscriptions = new();

        public override string FullyQualifiedNamespace => host;

        public override ServiceBusReceiver CreateReceiver(string topicName, string subscriptionName)
        {
            LinksOpened++;
            Subscriptions.Add((topicName, subscriptionName));
            return Receiver;
        }

        public override ServiceBusReceiver CreateReceiver(string queueName)
        {
            LinksOpened++;
            return Receiver;
        }

        public override ServiceBusSender CreateSender(string queueName)
        {
            LinksOpened++;
            LastSenderQueue = queueName;
            return new RecordingSender(async message =>
            {
                if (SendGate != null) await SendGate();
                Sent = message;
            });
        }

        internal RecordingProcessor NextSubscriptionProcessor;

        public override ServiceBusProcessor CreateProcessor(string topicName, string subscriptionName, ServiceBusProcessorOptions options = default)
        {
            LinksOpened++;
            ProcessorSubscription = (topicName, subscriptionName);
            ProcessorOptions = options;
            Processor = NextSubscriptionProcessor ?? new RecordingProcessor();
            NextSubscriptionProcessor = null;
            return Processor;
        }

        public override ServiceBusProcessor CreateProcessor(string queueName, ServiceBusProcessorOptions options = default)
        {
            LinksOpened++;
            ProcessorQueue = queueName;
            ProcessorOptions = options;
            return Processor = new RecordingProcessor();
        }

        public override ValueTask DisposeAsync()
        {
            Disposed = true;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RecordingSender(Func<ServiceBusMessage, Task> record) : ServiceBusSender
    {
        public override Task SendMessageAsync(ServiceBusMessage message, CancellationToken cancellationToken = default)
        {
            return record(message);
        }

        public override ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class RecordingReceiver(string path = "primary", string id = "received-id", long sequence = 0, TimeSpan? lockDuration = null) : ServiceBusReceiver
    {
        public override string EntityPath => path;
        public override string FullyQualifiedNamespace => "pilot.servicebus.windows.net";
        internal readonly ServiceBusReceivedMessage Message = ServiceBusModelFactory.ServiceBusReceivedMessage(
            body: BinaryData.FromString("already queued"), messageId: id, sequenceNumber: sequence, lockedUntil: DateTimeOffset.UtcNow.Add(lockDuration ?? TimeSpan.FromMinutes(1)), lockTokenGuid: Guid.NewGuid(),
            properties: new Dictionary<string, object> { ["fixture-property"] = "not for the composer" });
        internal Func<Task> PeekGate;
        internal int Peeks;
        internal int Disposals;
        internal int Completions;
        internal ServiceBusReceivedMessage Completed;

        public override async Task<ServiceBusReceivedMessage> PeekMessageAsync(long? fromSequenceNumber = null,
            CancellationToken cancellationToken = default)
        {
            Peeks++;
            if (PeekGate != null) await PeekGate();
            return Message;
        }

        internal Task SettlementGate = Task.CompletedTask;
        internal readonly TaskCompletionSource Settling = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public override async Task CompleteMessageAsync(ServiceBusReceivedMessage message, CancellationToken cancellationToken = default)
        {
            Settling.TrySetResult();
            await SettlementGate.WaitAsync(cancellationToken);
            Completions++;
            Completed = message;
        }

        public override ValueTask DisposeAsync()
        {
            Disposals++;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RecordingProcessor : ServiceBusProcessor
    {
        internal Task DeliverAsync(RecordingReceiver receiver) =>
            OnProcessMessageAsync(new ProcessMessageEventArgs(receiver.Message, receiver, default));

        internal Task DeliverAsync(RecordingReceiver receiver, string messageId) =>
            OnProcessMessageAsync(new ProcessMessageEventArgs(
                ServiceBusModelFactory.ServiceBusReceivedMessage(body: BinaryData.FromString("body"),
                    messageId: messageId, lockTokenGuid: Guid.NewGuid()), receiver, default));

        internal Task Startup = Task.CompletedTask;
        internal bool FailNextClose;
        public override Task StartProcessingAsync(CancellationToken cancellationToken = default) => Startup;
        internal Task Drain = Task.CompletedTask;
        internal int Stops;
        public override Task StopProcessingAsync(CancellationToken cancellationToken = default)
        {
            Stops++;
            return Drain;
        }
        internal bool Closed;
        public override Task CloseAsync(CancellationToken cancellationToken = default)
        {
            if (FailNextClose)
            {
                FailNextClose = false;
                return Task.FromException(new InvalidOperationException("cleanup error"));
            }
            Closed = true;
            return Task.CompletedTask;
        }
    }
}
