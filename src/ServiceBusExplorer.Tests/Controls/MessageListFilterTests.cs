using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure.Messaging.ServiceBus;
using Microsoft.ServiceBus.Messaging;
using Newtonsoft.Json.Linq;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Tests.Controls
{
    [Collection("Session browser UI")]
    public class MessageListFilterTests
    {
        [Theory]
        [InlineData(false, false)]
        [InlineData(false, true)]
        [InlineData(true, false)]
        [InlineData(true, true)]
        public void PeekInlineDialogClearAndReload(bool subscription, bool deadletter)
        {
            RunUi(async host =>
            {
                var helper = new PeekHelper();
                var logs = new List<string>();
                void Log(string line, bool _) => logs.Add(line);
                using UserControl editor = subscription
                    ? new HandleSubscriptionControl(Log, helper, new SubscriptionWrapper(
                        new SubscriptionInfo("topic", "subscription"), new TopicInfo("topic")))
                    : new HandleQueueControl(Log, helper, new QueueInfo("queue"), "queue", false);
                editor.Dock = DockStyle.Fill;
                host.Controls.Add(editor);

                void Peek()
                {
                    WithDialog<ReceiveModeForm>(host, () =>
                    {
                        if (editor is HandleQueueControl queue)
                        {
                            if (deadletter) queue.GetDeadletterMessages(); else queue.GetMessages();
                        }
                        else
                        {
                            var sub = (HandleSubscriptionControl)editor;
                            if (deadletter) sub.GetDeadletterMessages(); else sub.GetMessages();
                        }
                    }, form => Find<Button>(form, "btnOk").PerformClick());
                }

                Peek();
                var group = Find<Control>(editor, deadletter ? "grouperDeadletterList" : "grouperMessageList");
                var grid = Find<DataGridView>(group, deadletter ? "deadletterDataGridView" : "messagesDataGridView");
                var inline = Find<TextBox>(group, "bodySearch");
                var icon = Find<PictureBox>(group, deadletter ? "pictFindDeadletter" : "pictFindMessages");
                string[] Ids() => grid.Rows.Cast<DataGridViewRow>().Select(r => ((BrokeredMessage)r.DataBoundItem).MessageId).ToArray();
                void Dialog(Action<BodyFilterForm> edit) => WithDialog(host, () => Click(icon), edit);

                Assert.Equal(new[] { "a1", "b1", "c1" }, Ids());
                Assert.Equal(deadletter ? SubQueue.DeadLetter : SubQueue.None, helper.Client.SubQueue);
                Assert.Equal(subscription ? "topic/subscription" : "queue", helper.Client.Entity);
                inline.Text = "BLUE";
                await Until(() => Ids().SequenceEqual(new[] { "b1", "c1" }));

                Dialog(form =>
                {
                    Assert.Equal("BLUE", Find<TextBox>(form, "freeText").Text);
                    Find<TextBox>(form, "freeText").Text = "blue";
                    Find<TextBox>(form, "propertyFilter").Text = "tier = 2";
                    Find<ComboBox>(form, "jsonPath").Text = "items[*]['a.b']";
                    Find<TextBox>(form, "jsonValue").Text = "late";
                    if (deadletter) Find<TextBox>(form, "deadLetterReason").Text = "expir";
                    Find<Button>(form, "apply").PerformClick();
                });
                Assert.Equal("blue", inline.Text);
                if (deadletter) Assert.Equal("expir", Find<TextBox>(group, "reasonSearch").Text);
                await Until(() => Ids().SequenceEqual(new[] { "b1" }));
                Assert.Equal(1, helper.Client.Peeks);

                Peek();
                await Until(() => Ids().SequenceEqual(new[] { "b2" }));
                Dialog(form =>
                {
                    Find<TextBox>(form, "freeText").Text = "discard this edit";
                    ((Button)form.CancelButton).PerformClick();
                });
                Assert.Equal("blue", inline.Text);
                Assert.Equal(new[] { "b2" }, Ids());
                Dialog(form => Find<Button>(form, "clear").PerformClick());
                Assert.Empty(inline.Text);
                Assert.Equal(new[] { "a2", "b2", "c2" }, Ids());
                if (deadletter)
                {
                    var reason = Find<TextBox>(group, "reasonSearch");
                    Assert.Empty(reason.Text);
                    reason.Text = "EXPIR";
                    await Until(() => Ids().SequenceEqual(new[] { "b2" }));
                }
                var dateIcon = Find<PictureBox>(group, deadletter ? "pictFindDeadletterByDate" : "pictFindMessagesByDate");
                WithDialog<DateTimeRangeForm>(host, () => Click(dateIcon), form =>
                {
                    var from = Find<DateTimePicker>(form, "dateFromTimePicker");
                    from.Value = new DateTime(2026, 1, 2);
                    from.Checked = true;
                    Find<Button>(form, "btnOk").PerformClick();
                });
                Assert.Equal(deadletter ? new[] { "b2" } : new[] { "b2", "c2" }, Ids());
                Assert.Equal(2, helper.Client.Peeks);
            });
        }

        [Fact]
        public void FilterDialogAppliesTypedPathAndSynchronizesInlineText()
        {
            RunUi(async host =>
            {
                using var header = new Panel();
                var date = new PictureBox();
                header.Controls.Add(date);
                var grid = new DataGridView { AutoGenerateColumns = false, AllowUserToAddRows = false };
                grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(BrokeredMessage.MessageId) });
                host.Controls.Add(grid);
                using var binding = new BindingSource();
                using var first = new BrokeredMessage { MessageId = "first" };
                using var second = new BrokeredMessage { MessageId = "second" };
                using var filter = new MessageListFilter(date, binding, grid, true,
                    (row, _) => new JObject { ["a.b"] = row.MessageId }.ToString(), (_, __) => { }, () => { });
                await filter.SetMessages(new[] { first, second });
                WithDialog<BodyFilterForm>(host, filter.EditCriteria, form =>
                {
                    Find<TextBox>(form, "freeText").Text = "SECOND";
                    Find<ComboBox>(form, "jsonPath").Text = "['a.b']";
                    Find<TextBox>(form, "jsonValue").Text = "cond";
                    Find<Button>(form, "apply").PerformClick();
                });
                await Until(() => binding.Count == 1 && binding[0] == second);
                Assert.Equal("SECOND", Find<TextBox>(header, "bodySearch").Text);
                WithDialog<BodyFilterForm>(host, filter.EditCriteria, form =>
                {
                    Assert.Equal("['a.b']", Find<ComboBox>(form, "jsonPath").Text);
                    Find<Button>(form, "clear").PerformClick();
                });
                Assert.Empty(Find<TextBox>(header, "bodySearch").Text);
                Assert.Equal(new[] { first, second }, binding.Cast<BrokeredMessage>().ToArray());
            });
        }

        [Fact]
        public void ReasonOnlySearchKeepsConfirmedRemovalsOutOfTheLoadedList()
        {
            RunUi(async host =>
            {
                using var header = new Panel();
                var date = new PictureBox();
                header.Controls.Add(date);
                var grid = new DataGridView { AutoGenerateColumns = false, AllowUserToAddRows = false };
                grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(BrokeredMessage.MessageId) });
                host.Controls.Add(grid);
                using var binding = new BindingSource();
                BrokeredMessage Row(long sequence, string reason) => ServiceBusReceivedMessageAdapter.ToBrokeredMessage(
                    ServiceBusModelFactory.ServiceBusReceivedMessage(body: BinaryData.FromString("payload"),
                        messageId: reason, sequenceNumber: sequence, lockTokenGuid: Guid.NewGuid(),
                        properties: new Dictionary<string, object> { ["DeadLetterReason"] = reason }));
                using var expired = Row(11, "Expired");
                using var other = Row(12, "Other");
                var reads = 0;
                using var filter = new MessageListFilter(date, binding, grid, true,
                    (_, __) => { reads++; return ""; }, (_, __) => { }, () => { });
                var search = Find<TextBox>(header, "reasonSearch");
                search.Text = "EXPIR";
                await filter.SetMessages(new[] { expired, other });
                Assert.Same(expired, Assert.Single(binding.Cast<BrokeredMessage>()));
                filter.RemoveMessages(new long[] { 11 });
                Assert.Empty(binding);
                search.Text = "";
                await Until(() => binding.Count == 1);
                Assert.Same(other, binding[0]);
                Assert.Equal(0, reads);
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void LateDecodeCannotReplaceReloadedRowsOrUpdateDisposedView(bool dispose)
        {
            RunUi(async host =>
            {
                var grid = new DataGridView { Dock = DockStyle.Bottom, AllowUserToAddRows = false, AutoGenerateColumns = false };
                grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(BrokeredMessage.MessageId) });
                var icon = new PictureBox();
                // The native cue banner is independent of the background scan lifecycle.
                using var header = new Panel();
                header.Controls.Add(icon);
                host.Controls.Add(grid);
                using var binding = new BindingSource();
                using var gate = new ManualResetEventSlim();
                var started = new TaskCompletionSource<bool>();
                using var old = new BrokeredMessage { MessageId = "old" };
                using var fresh = new BrokeredMessage { MessageId = "new" };
                var logs = new List<string>();
                string Decode(BrokeredMessage m, bool ascii)
                {
                    if (m == old)
                    {
                        started.SetResult(true);
                        if (!gate.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException();
                    }
                    return "match";
                }
                using var view = new MessageListFilter(icon, binding, grid, false, Decode, (line, _) => logs.Add(line), () => { });
                Find<TextBox>(header, "bodySearch").Text = "match";
                var pending = view.SetMessages(new[] { old });
                await Until(() => started.Task.IsCompleted);
                if (dispose) view.Dispose();
                else
                {
                    await view.SetMessages(new[] { fresh });
                    Assert.Same(fresh, binding[0]);
                }
                gate.Set();
                await pending;
                if (dispose) Assert.Empty(binding);
                else Assert.Same(fresh, binding[0]);
                Assert.Empty(logs);
            });
        }

        private static void Click(PictureBox icon) =>
            typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(icon, new object[] { EventArgs.Empty });

        private static T Find<T>(Control parent, string name) where T : Control =>
            (T)parent.Controls.Find(name, true).Single();

        private static async Task Until(Func<bool> condition)
        {
            var elapsed = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5), "Timed out waiting for the filter.");
                await Task.Delay(15);
            }
        }

        private static void WithDialog<T>(Form host, Action open, Action<T> edit) where T : Form
        {
            Exception failure = null;
            using var timer = new System.Windows.Forms.Timer { Interval = 10 };
            timer.Tick += (_, __) =>
            {
                var dialog = Application.OpenForms.OfType<T>().FirstOrDefault(f => f.Visible && f.Owner == host);
                // The receive-mode dialog uses ShowDialog() and relies on the active window.
                if (dialog == null) dialog = Application.OpenForms.OfType<T>().FirstOrDefault(f => f.Visible);
                if (dialog == null) return;
                timer.Stop();
                try { edit(dialog); }
                catch (Exception ex) { failure = ex; dialog.Close(); }
            };
            timer.Start();
            open();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private static void RunUi(Func<Form, Task> test)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                var singleton = typeof(MainForm).GetField("mainSingletonMainForm", BindingFlags.NonPublic | BindingFlags.Static);
                var previous = singleton.GetValue(null);
                try
                {
                    var main = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
                    main.TopCount = 3;
                    main.ReceiveTimeout = 1;
                    singleton.SetValue(null, main);
                    using var host = new Form { ClientSize = new Size(1100, 700) };
                    host.Shown += async (_, __) =>
                    {
                        try { await test(host); }
                        catch (Exception ex) { failure = ex; }
                        finally { host.Close(); }
                    };
                    Application.Run(host);
                }
                catch (Exception ex) { failure = ex; }
                finally { singleton.SetValue(null, previous); }
            }) { IsBackground = true };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "Message filter UI did not finish.");
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private sealed class PeekHelper : ServiceBusHelper
        {
            internal readonly PeekClient Client = new PeekClient();
            internal PeekHelper() : base((_, __) => { })
            {
                NamespaceUri = new Uri("sb://localhost/");
                BrokeredMessageInspectors = new Dictionary<string, Type>();
                typeof(ServiceBusHelper).GetProperty(nameof(ConnectionString)).SetValue(this,
                    "Endpoint=sb://localhost/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==;EntityPath=queue");
            }
            public override ServiceBusClient CreateServiceBusClient(bool enableCrossEntityTransactions = false) => Client;
        }

        private sealed class PeekClient : ServiceBusClient
        {
            internal int Peeks;
            internal SubQueue SubQueue;
            internal string Entity;

            public override ServiceBusReceiver CreateReceiver(string queueName, ServiceBusReceiverOptions options = null)
            {
                Entity = queueName;
                SubQueue = options.SubQueue;
                return new PeekReceiver(this);
            }

            public override ServiceBusReceiver CreateReceiver(string topicName, string subscriptionName, ServiceBusReceiverOptions options = null)
                => CreateReceiver(topicName + "/" + subscriptionName, options);
            public override ValueTask DisposeAsync() => default;
        }

        private sealed class PeekReceiver : ServiceBusReceiver
        {
            private readonly PeekClient client;
            internal PeekReceiver(PeekClient client) => this.client = client;
            public override Task<IReadOnlyList<ServiceBusReceivedMessage>> PeekMessagesAsync(int maxMessages,
                long? fromSequenceNumber = null, CancellationToken cancellationToken = default)
            {
                int batch = ++client.Peeks;
                ServiceBusReceivedMessage Message(string id, string color, int tier, string reason, long seq) =>
                    ServiceBusModelFactory.ServiceBusReceivedMessage(
                        body: BinaryData.FromString("{\"color\":\"" + color + "\",\"items\":[{\"a.b\":\"first\"},{\"a.b\":\"late\"}]}"),
                        messageId: id + batch, sequenceNumber: seq, lockTokenGuid: Guid.NewGuid(),
                        enqueuedTime: new DateTimeOffset(2026, 1, (int)seq, 12, 0, 0, TimeSpan.Zero),
                        properties: new Dictionary<string, object> { ["tier"] = tier, ["DeadLetterReason"] = reason });
                return Task.FromResult<IReadOnlyList<ServiceBusReceivedMessage>>(new[]
                {
                    Message("a", "red", 2, "other", 1), Message("b", "blue", 2, "expired", 2), Message("c", "blue", 1, "other", 3)
                });
            }
            public override ValueTask DisposeAsync() => default;
        }
    }
}
