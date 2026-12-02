using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.ServiceBus.Messaging;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Enums;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.UIHelpers;
using ServiceBusExplorer.Utilities.Helpers;
using ServiceBusExplorer.WindowsAzure;
using Xunit;

namespace ServiceBusExplorer.Tests.Forms
{
    [Collection("Theme UI")]
    public class ConnectionLoadRegressionTests
    {
        [Fact]
        public void DashboardNewConnectionLoadsWhileOldQueryIsBlocked()
        {
            RunUi(async host =>
            {
                using (var dashboard = new DashboardControl())
                using (var release = new ManualResetEventSlim())
                {
                    host.Controls.Add(dashboard);
                    var started = new TaskCompletionSource<bool>();
                    var exited = new TaskCompletionSource<bool>();
                    var log = new List<string>();
                    var subscriptionCalls = 0;
                    dashboard.Initialize(() =>
                    {
                        started.SetResult(true);
                        try { release.Wait(); throw new InvalidOperationException("old connection failure"); }
                        finally { exited.SetResult(true); }
                    }, () => Array.Empty<TopicInfo>(), _ => Array.Empty<SubscriptionInfo>(), log.Add);
                    var oldLoad = dashboard.LoadDataAsync();
                    try
                    {
                        await started.Task;
                        dashboard.Initialize(() => new[] { new QueueInfo("new-queue") },
                            () => new[] { new TopicInfo("new-topic") }, topic =>
                            {
                                ++subscriptionCalls;
                                Assert.Equal("new-topic", topic);
                                return new[] { new SubscriptionInfo(topic, "new-subscription") };
                            }, log.Add);
                        await dashboard.LoadDataAsync();
                        // The superseded UI task finishes before the old SDK query does.
                        await oldLoad;
                        Assert.Equal(new[] { "new-queue", "new-topic / new-subscription" }, Names(dashboard));
                        Assert.Equal(1, subscriptionCalls);
                        var status = Field<Label>(dashboard, "statusLabel").Text;
                        release.Set();
                        await exited.Task;
                        await UiBarrier(host);
                        Assert.Equal(status, Field<Label>(dashboard, "statusLabel").Text);
                        Assert.Empty(log);
                        Assert.Equal(new[] { "new-queue", "new-topic / new-subscription" }, Names(dashboard));
                    }
                    finally { release.Set(); }
                }
            });
        }

        [Fact]
        public void DashboardDuplicateRefreshWaitsForTheSameQuery()
        {
            RunUi(async host =>
            {
                using (var dashboard = new DashboardControl())
                using (var release = new ManualResetEventSlim())
                {
                    host.Controls.Add(dashboard);
                    var started = new TaskCompletionSource<bool>();
                    var calls = 0;
                    dashboard.Initialize(() =>
                    {
                        Interlocked.Increment(ref calls);
                        started.SetResult(true);
                        release.Wait();
                        return new[] { new QueueInfo("queue") };
                    }, () => Array.Empty<TopicInfo>(), _ => Array.Empty<SubscriptionInfo>(), _ => { });
                    try
                    {
                        var first = dashboard.LoadDataAsync();
                        await started.Task;
                        var second = dashboard.LoadDataAsync();
                        Assert.Same(first, second);
                        Assert.False(second.IsCompleted);
                        release.Set();
                        await second;
                        Assert.Equal(1, calls);
                        Assert.Equal(new[] { "queue" }, Names(dashboard));
                    }
                    finally { release.Set(); }
                }
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DashboardInvalidationOrDisposalReleasesPendingUiLoad(bool dispose)
        {
            RunUi(async host =>
            {
                using (var dashboard = new DashboardControl())
                using (var release = new ManualResetEventSlim())
                {
                    host.Controls.Add(dashboard);
                    var started = new TaskCompletionSource<bool>();
                    var exited = new TaskCompletionSource<bool>();
                    var log = new List<string>();
                    dashboard.Initialize(() =>
                    {
                        started.SetResult(true);
                        release.Wait();
                        exited.SetResult(true);
                        return new[] { new QueueInfo("stale") };
                    }, () => Array.Empty<TopicInfo>(), _ => Array.Empty<SubscriptionInfo>(), log.Add);
                    try
                    {
                        var load = dashboard.LoadDataAsync();
                        await started.Task;
                        if (dispose) dashboard.Dispose();
                        else dashboard.InvalidateData();
                        await load;
                        if (!dispose)
                        {
                            Assert.Empty(Names(dashboard));
                            Assert.Equal("", Field<Label>(dashboard, "statusLabel").Text);
                        }
                        release.Set();
                        await exited.Task;
                        await UiBarrier(host);
                        Assert.Empty(log);
                        if (!dispose) Assert.Empty(Names(dashboard));
                    }
                    finally { release.Set(); }
                }
            });
        }

        [Theory]
        [InlineData(false, false, false)]
        [InlineData(false, true, false)]
        [InlineData(true, false, false)]
        [InlineData(true, true, false)]
        [InlineData(false, false, true)]
        [InlineData(true, true, true)]
        public void MainFormCategoryReloadCanPaintAndIgnoresLateEventHubResults(bool delete, bool fail, bool close)
        {
            RunUi(async host =>
            {
                using (var tree = new RecordingTree())
                using (var dashboard = new DashboardControl())
                using (var filter = new TextBox())
                using (var panel = new HeaderPanel())
                using (var closeCancellation = new CancellationTokenSource())
                {
                    host.Controls.Add(tree);
                    var root = tree.Nodes.Add("old-connection");
                    var category = root.Nodes.Add(Constants.EventHubEntities, Constants.EventHubEntities);
                    tree.SelectedNode = category;
                    var reader = new DelayedEventHubs();
                    var helper = new ServiceBusHelper(null) { NamespaceUri = new Uri("sb://test.servicebus.windows.net/") };
                    Set(helper, "serviceBusEventHub", reader);
                    var main = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
                    Set(main, "serviceBusHelper", helper);
                    Set(main, "serviceBusTreeView", tree);
                    Set(main, "rootNode", root);
                    Set(main, "dashboardControl", dashboard);
                    Set(main, "panelMain", panel);
                    Set(main, "filterTreeViewTextBox", filter);
                    Set(main, "treeViewFilterHelper", new TreeViewFilterHelper());
                    Set(main, "eventGridSubscriptionLoads", new EventGridSubscriptionLoads<TreeNode>());
                    Set(main, "cancellationTokenSource", closeCancellation);
                    typeof(MainForm).GetProperty(nameof(MainForm.SelectedEntities)).SetValue(main,
                        new List<string> { Constants.EventHubEntities });
                    Task reload = null;
                    try
                    {
                        if (delete) Invoke(main, "serviceBusHelper_OnDelete", new ServiceBusHelperEventArgs(null, EntityType.EventHub));
                        else reload = main.RefreshSelectedEntity();
                        await reader.Started.Task;
                        Assert.True(tree.RedrawEnabled);
                        if (close)
                        {
                            Set(main, "closeInProgress", true);
                            Invoke(main, "CancelOperationsOnClose");
                        }
                        else Invoke(main, "ResetEventGridConnection", true);
                        tree.Nodes.Clear();
                        var current = tree.Nodes.Add(close ? "Closing" : "Event Grid");
                        tree.SelectedNode = current;
                        if (reload != null) await reload;
                        await UiBarrier(host);
                        if (fail) reader.Result.SetException(new MessagingException("old Event Hub query"));
                        else reader.Result.SetResult(new[] { new EventHubDescription("stale") });
                        await UiBarrier(host);
                        Assert.Same(current, tree.SelectedNode);
                        Assert.Single(tree.Nodes.Cast<TreeNode>());
                        Assert.Empty(category.Nodes.Cast<TreeNode>());
                        Assert.True(tree.RedrawEnabled);
                    }
                    finally { reader.Result.TrySetResult(Array.Empty<EventHubDescription>()); }
                }
            });
        }

        private static string[] Names(DashboardControl dashboard) => Field<DataGridView>(dashboard, "dataGridView")
            .Rows.Cast<DataGridViewRow>().Select(row => row.Cells["Name"].Value as string)
            .Where(name => name != null && name != "TOTAL").ToArray();

        private static T Field<T>(object target, string name) => (T)target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);
        private static void Set(object target, string name, object value) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private static object Invoke(object target, string name, params object[] args) => target.GetType()
            .GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);

        private static Task UiBarrier(Control control)
        {
            var barrier = new TaskCompletionSource<bool>();
            control.BeginInvoke(new Action(() => barrier.SetResult(true)));
            return barrier.Task;
        }

        private static void RunUi(Func<Form, Task> test)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    Application.EnableVisualStyles();
                    using (var host = new Form())
                    using (var timeout = new System.Windows.Forms.Timer { Interval = 10000 })
                    {
                        timeout.Tick += (_, __) =>
                        {
                            failure = new TimeoutException("The connection load did not complete.");
                            host.Close();
                        };
                        host.Shown += async (_, __) =>
                        {
                            try { await test(host); }
                            catch (Exception ex) { failure = ex; }
                            finally { timeout.Stop(); host.Close(); }
                        };
                        timeout.Start();
                        Application.Run(host);
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(15000), "UI test thread did not exit.");
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private sealed class RecordingTree : TreeView
        {
            public bool RedrawEnabled { get; private set; } = true;
            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0xB) RedrawEnabled = message.WParam != IntPtr.Zero;
                base.WndProc(ref message);
            }
        }

        private sealed class DelayedEventHubs : IServiceBusEventHub
        {
            public TaskCompletionSource<bool> Started { get; } = new TaskCompletionSource<bool>();
            public TaskCompletionSource<IEnumerable<EventHubDescription>> Result { get; } = new TaskCompletionSource<IEnumerable<EventHubDescription>>();
            public Task<IEnumerable<EventHubDescription>> GetEventHubsAsync() { Started.SetResult(true); return Result.Task; }
            public Task<EventHubDescription> GetEventHubAsync(string path) => throw new NotSupportedException();
            public Task<EventHubDescription> UpdateEventHubAsync(EventHubDescription description) => throw new NotSupportedException();
            public EventHubDescription GetEventHub(string path) => throw new NotSupportedException();
            public EventHubDescription CreateEventHub(EventHubDescription description) => throw new NotSupportedException();
            public EventHubDescription UpdateEventHub(EventHubDescription description) => throw new NotSupportedException();
            public void DeleteEventHub(EventHubDescription description) => throw new NotSupportedException();
            public void DeleteEventHubs(IEnumerable<string> paths) => throw new NotSupportedException();
            public Uri GetEventHubUri(string path) => throw new NotSupportedException();
            public string Scheme { get; set; }
            public WriteToLogDelegate WriteToLog { get; set; }
            public event IServiceBusEntity.EventHandler OnCreate { add { } remove { } }
            public event IServiceBusEntity.EventHandler OnDelete { add { } remove { } }
        }
    }
}
