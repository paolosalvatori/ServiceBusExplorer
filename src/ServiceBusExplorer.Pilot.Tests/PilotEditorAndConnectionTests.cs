using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure;
using Azure.Core.Amqp;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.UIHelpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests;

[Collection(PilotDesktopCollection.Name)]
public sealed class PilotEditorAndConnectionTests
{
    [Fact]
    public Task EditingBodyPreservesAnUnchangedDateTimeOffsetApplicationProperty() => DesktopTestThread.Run(() =>
    {
        var original = new DesktopMessage(new ServiceBusMessage("first"));
        var timestamp = new DateTimeOffset(2025, 10, 30, 8, 15, 0, TimeSpan.Zero);
        original.Properties["when"] = timestamp;
        using var editor = new MessageForm(original, null, (_, _) => { });
        Assert.Single(editor.Controls.Find("txtMessageText", true)).Text = "second";
        var outgoing = editor.CreateMessageForSend();
        Assert.Equal(timestamp, Assert.IsType<DateTimeOffset>(outgoing.Properties["when"]));
        Assert.Equal("first", original.BodyText);
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RevertingTheEditorAfterASendAttemptRestoresTheDisplayedBody(bool firstSendFails) =>
        DesktopTestThread.Run(async () =>
        {
            await using var connection = CreateConnection("first");
            var original = new DesktopMessage(new ServiceBusMessage("A") { MessageId = "original" });
            original.Properties.Add("saved", true);
            using var form = new MessageForm(original, connection, (_, _) => { });
            var editor = Assert.Single(form.Controls.Find("txtMessageText", true));
            var newId = Assert.IsType<CheckBox>(Assert.Single(form.Controls.Find("chkNewMessageId", true)));
            newId.Checked = true;

            editor.Text = "B";
            var first = form.CreateMessageForSend();
            Assert.Equal("B", first.BodyText);
            Assert.NotEqual("original", first.MessageId);
            if (firstSendFails)
                await Assert.ThrowsAnyAsync<ArgumentException>(() => connection.SendAsync("", first));

            editor.Text = "A";
            var second = form.CreateMessageForSend();
            Assert.Equal("A", second.BodyText);
            Assert.Equal("B", first.BodyText);
            Assert.NotEqual(first.MessageId, second.MessageId);
            Assert.Equal("original", original.MessageId);
            Assert.Equal("A", original.BodyText);
            Assert.Equal(true, original.Properties["saved"]);
        });

    [Theory]
    [InlineData(AmqpMessageBodyType.Value)]
    [InlineData(AmqpMessageBodyType.Sequence)]
    public Task UneditedAndRestoredStructuredBodiesPreserveTheirAmqpEncoding(AmqpMessageBodyType kind) =>
        DesktopTestThread.Run(() =>
        {
            var body = kind == AmqpMessageBodyType.Value
                ? AmqpMessageBody.FromValue(new List<object> { "value", 42 })
                : AmqpMessageBody.FromSequence(new[] { (IList<object>)new List<object> { "sequence", 42 } });
            var original = new DesktopMessage(new ServiceBusMessage(new AmqpAnnotatedMessage(body)));
            using var form = new MessageForm(original, null, (_, _) => { });
            var editor = Assert.Single(form.Controls.Find("txtMessageText", true));
            var initial = editor.Text;
            var unedited = form.CreateMessageForSend();
            Assert.Equal(kind, unedited.ToServiceBusMessage().GetRawAmqpMessage().Body.BodyType);

            editor.Text = "replacement";
            Assert.Equal(AmqpMessageBodyType.Data, form.CreateMessageForSend().ToServiceBusMessage().GetRawAmqpMessage().Body.BodyType);
            editor.Text = initial;
            var restored = form.CreateMessageForSend();
            Assert.Equal(kind, restored.ToServiceBusMessage().GetRawAmqpMessage().Body.BodyType);
            Assert.Equal(original.BodyText, restored.BodyText);
            return Task.CompletedTask;
        });

    [Fact]
    public Task EditorAndCustomPropertyGridFillTheirGroupsAfterMovingBothSplitters() =>
        DesktopTestThread.Run(() =>
        {
            using var form = new MessageForm(new DesktopMessage(new ServiceBusMessage("A")), null, (_, _) => { });
            form.Show();
            var editor = Assert.Single(form.Controls.Find("txtMessageText", true));
            var grid = Assert.Single(form.Controls.Find("propertiesDataGridView", true));
            var legend = Assert.Single(form.Controls.Find("legend", true));
            var autoindent = Assert.Single(form.Controls.Find("chkAutoindent", true));
            var horizontal = Assert.IsType<SplitContainer>(Assert.Single(form.Controls.Find("messageListTextPropertiesSplitContainer", true)));
            var vertical = Assert.IsType<SplitContainer>(Assert.Single(form.Controls.Find("messagesSplitContainer", true)));

            void CheckLayout()
            {
                Assert.Equal(editor.Parent.DisplayRectangle, editor.Bounds);
                Assert.Equal(grid.Parent.DisplayRectangle.Left, grid.Left);
                Assert.Equal(grid.Parent.DisplayRectangle.Right, grid.Right);
                Assert.Equal(grid.Parent.DisplayRectangle.Top, grid.Top);
                Assert.Equal(legend.Top, grid.Bottom);
                Assert.Equal(editor.Parent.ClientSize.Width - form.LogicalToDeviceUnits(32), autoindent.Right);
            }

            CheckLayout();
            form.Width += 165;
            vertical.SplitterDistance += 80;
            horizontal.SplitterDistance -= 45;
            CheckLayout();
            return Task.CompletedTask;
        });

    [Fact]
    public Task OpeningAnEditorDuringDiscoveryKeepsItsConnectionAliveAndDisposesTheCandidate() =>
        DesktopTestThread.Run(async () =>
        {
            await using var original = CreateConnection("original");
            var candidate = CreateConnection("candidate");
            using var form = new MainForm("");
            var connectionField = typeof(MainForm).GetField("connection", BindingFlags.Instance | BindingFlags.NonPublic);
            connectionField.SetValue(form, original);
            var discovery = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var change = form.ConnectAsync(() => candidate, (_, _) => discovery.Task);

            using var editor = new MessageForm(new DesktopMessage(new ServiceBusMessage("A")), original, (_, _) => { });
            editor.Show(form);
            discovery.SetResult(new[] { "queue" });
            await change;
            Assert.Same(original, connectionField.GetValue(form));
            Assert.Contains(editor, form.OwnedForms);
            await using var processor = original.CreateProcessor("queue", new ServiceBusProcessorOptions());
            Assert.Throws<ObjectDisposedException>(() => candidate.CreateProcessor("queue", new ServiceBusProcessorOptions()));
        });

    [Fact]
    public Task ClosingDuringDiscoveryWaitsForCancellationAndDisposesTheCandidate() =>
        DesktopTestThread.Run(async () =>
        {
            var candidate = CreateConnection("closing");
            using var form = new MainForm("");
            form.Show();
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            form.FormClosed += (_, _) => closed.TrySetResult();
            var discovery = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationToken token = default;
            var change = form.ConnectAsync(() => candidate, (_, cancellation) =>
            {
                token = cancellation;
                return discovery.Task;
            });

            form.Close();
            form.Close();
            Assert.True(token.IsCancellationRequested);
            Assert.False(closed.Task.IsCompleted);
            discovery.SetCanceled(token);
            await change;
            await closed.Task;
            Assert.Throws<ObjectDisposedException>(() => candidate.CreateProcessor("queue", new ServiceBusProcessorOptions()));
        });

    [Theory]
    [InlineData(CloseReason.WindowsShutDown)]
    [InlineData(CloseReason.TaskManagerClosing)]
    public Task SystemCloseCancelsOperationsWithoutVetoingOrWaitingForListeners(CloseReason reason) =>
        DesktopTestThread.Run(() =>
        {
            using var form = new MainForm("");
            var lifetime = (CancellationTokenSource)typeof(MainForm)
                .GetField("lifetime", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(form);
            var listenerStopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var stopRequests = 0;
            Func<Task> stop = () =>
            {
                stopRequests++;
                return listenerStopped.Task;
            };
            ListenerShutdownCoordinator.Shared.Register(stop);
            try
            {
                var args = new FormClosingEventArgs(reason, false);
                typeof(Form).GetMethod("OnFormClosing", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(form, new object[] { args });

                Assert.False(args.Cancel);
                Assert.True(lifetime.IsCancellationRequested);
                Assert.Equal(1, stopRequests);
                Assert.False(listenerStopped.Task.IsCompleted);
                return Task.CompletedTask;
            }
            finally
            {
                ListenerShutdownCoordinator.Shared.Unregister(stop);
                listenerStopped.TrySetResult();
            }
        });

    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    public Task QueueListenerUsesSessionMetadataAndKeepsListenOnlyQueueFallback(
        bool requiresSession, bool metadataDenied, bool usesSessionProcessor) =>
        DesktopTestThread.Run(async () =>
        {
            await using var connection = CreateConnection("listener");
            var clientField = typeof(DesktopServiceBusConnection).GetField("client", BindingFlags.Instance | BindingFlags.NonPublic);
            await using var originalClient = (ServiceBusClient)clientField.GetValue(connection);
            var client = new RecordingListenerClient();
            clientField.SetValue(connection, client);
            var administration = new QueueSettingsClient(requiresSession, metadataDenied);
            typeof(DesktopServiceBusConnection).GetField("administration", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(connection, administration);

            var messages = new List<string>();
            using var listener = new ListenerControl((message, _) => messages.Add(message), null, null, connection, "queue");
            var start = typeof(ListenerControl).GetMethod("StartPilotQueueProcessorAsync", BindingFlags.Instance | BindingFlags.NonPublic);
            using var cancellation = new CancellationTokenSource();
            await (Task)start.Invoke(listener, new object[] { cancellation.Token });

            Assert.Equal("queue", administration.RequestedQueue);
            Assert.Equal(cancellation.Token, administration.RequestedToken);
            Assert.Equal(usesSessionProcessor, client.SessionStarted);
            Assert.Equal(!usesSessionProcessor, client.RegularStarted);
            Assert.Equal(metadataDenied, messages.Exists(message => message.Contains("Unable to read queue session settings")));
            await listener.ShutdownAsync();
        });

    private sealed class QueueSettingsClient(bool requiresSession, bool metadataDenied) : ServiceBusAdministrationClient
    {
        internal string RequestedQueue { get; private set; }
        internal CancellationToken RequestedToken { get; private set; }

        public override Task<Response<QueueProperties>> GetQueueAsync(string name, CancellationToken cancellationToken = default)
        {
            RequestedQueue = name;
            RequestedToken = cancellationToken;
            if (metadataDenied) return Task.FromException<Response<QueueProperties>>(new UnauthorizedAccessException());
            var settings = ServiceBusModelFactory.QueueProperties(name, TimeSpan.FromMinutes(1), 1024, false, requiresSession,
                TimeSpan.FromDays(1), TimeSpan.MaxValue, false, TimeSpan.FromMinutes(10), 10, true,
                EntityStatus.Active, null, null, userMetadata: "", enablePartitioning: false);
            return Task.FromResult(Response.FromValue(settings, null));
        }
    }

    private sealed class RecordingListenerClient() : ServiceBusClient(
        "Endpoint=sb://listener.servicebus.windows.net/;SharedAccessKeyName=offline;SharedAccessKey=b2ZmbGluZQ==")
    {
        internal bool SessionStarted { get; private set; }
        internal bool RegularStarted { get; private set; }

        public override ServiceBusProcessor CreateProcessor(string queueName, ServiceBusProcessorOptions options = default) =>
            new RecordingProcessor(() => RegularStarted = true);

        public override ServiceBusSessionProcessor CreateSessionProcessor(string queueName, ServiceBusSessionProcessorOptions options = default) =>
            new RecordingSessionProcessor(this, queueName, options, () => SessionStarted = true);
    }

    private sealed class RecordingProcessor(Action start) : ServiceBusProcessor
    {
        public override Task StartProcessingAsync(CancellationToken cancellationToken = default)
        {
            start();
            return Task.CompletedTask;
        }

        public override Task StopProcessingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public override Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private sealed class RecordingSessionProcessor(
        ServiceBusClient client, string queueName, ServiceBusSessionProcessorOptions options, Action start)
        : ServiceBusSessionProcessor(client, queueName, options)
    {
        public override Task StartProcessingAsync(CancellationToken cancellationToken = default)
        {
            start();
            return Task.CompletedTask;
        }

        public override Task StopProcessingAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public override Task CloseAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private static DesktopServiceBusConnection CreateConnection(string name) =>
        new($"Endpoint=sb://{name}.servicebus.windows.net/;SharedAccessKeyName=offline;SharedAccessKey=b2ZmbGluZQ==");
}
