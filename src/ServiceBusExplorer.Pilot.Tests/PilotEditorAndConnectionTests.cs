using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure.Core.Amqp;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests;

public sealed class PilotEditorAndConnectionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task RevertingTheEditorAfterASendAttemptRestoresTheDisplayedBody(bool firstSendFails) =>
        OnDesktopThread(async () =>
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
        OnDesktopThread(() =>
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
        OnDesktopThread(() =>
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
        OnDesktopThread(async () =>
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
        OnDesktopThread(async () =>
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

    private static DesktopServiceBusConnection CreateConnection(string name) =>
        new($"Endpoint=sb://{name}.servicebus.windows.net/;SharedAccessKeyName=offline;SharedAccessKey=b2ZmbGluZQ==");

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
}
