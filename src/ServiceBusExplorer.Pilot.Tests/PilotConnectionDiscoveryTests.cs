using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests;

[Collection(PilotDesktopCollection.Name)]
public sealed class PilotConnectionDiscoveryTests
{
    [Theory]
    [InlineData("sales/orders/Subscriptions/audit", "sales/orders", "audit", true)]
    [InlineData("sales/orders/Subscriptions/audit", "Sales/Orders", "AUDIT", true)]
    [InlineData("sales/orders", "sales/orders", "audit", true)]
    [InlineData(null, "sales/orders", "audit", true)]
    [InlineData("sales/orders/Subscriptions/audit", "sales/orders", "other", false)]
    [InlineData("sales/orders/Subscriptions/audit", "other/orders", "audit", false)]
    [InlineData(null, "sales//orders", "audit", false)]
    [InlineData(null, "sales/../orders", "audit", false)]
    [InlineData(null, "sales/orders", "audit/other", false)]
    [InlineData(null, "sales/orders", "", false)]
    public void ManualSubscriptionAllowsNestedTopicsWithoutEscapingTheScope(
        string scope, string topic, string subscription, bool expected)
    {
        Assert.Equal(expected, MainForm.IsSubscriptionWithinScope(scope, topic, subscription));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public Task CancelCurrentOperationUnblocksConnectionDuringEitherDiscoveryStage(bool cancelDuringTopics) =>
        DesktopTestThread.Run(async () =>
        {
            using var form = new MainForm("");
            await using var candidate = CreateConnection("candidate");
            var topicStarted = false;
            var statsStarted = false;
            CancellationToken queueToken = default;
            CancellationToken observedToken = default;
            var pendingTopics = new TaskCompletionSource<IReadOnlyList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
            var pendingStats = new TaskCompletionSource<IReadOnlyList<QueueRuntimeProperties>>(TaskCreationOptions.RunContinuationsAsynchronously);

            var change = form.ConnectAsync(() => candidate, (_, token) =>
            {
                queueToken = token;
                return Task.FromResult<IReadOnlyList<string>>(new[] { "queue" });
            }, (_, token) =>
            {
                topicStarted = true;
                if (!cancelDuringTopics) return Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>());
                observedToken = token;
                return pendingTopics.Task.WaitAsync(token);
            }, (_, token) =>
            {
                statsStarted = true;
                observedToken = token;
                return pendingStats.Task.WaitAsync(token);
            });

            Assert.True(topicStarted);
            Assert.Equal(!cancelDuringTopics, statsStarted);
            Assert.Equal(queueToken, observedToken);
            Assert.True(observedToken.CanBeCanceled);
            Assert.False(change.IsCompleted);
            var strip = Assert.Single(form.Controls.OfType<MenuStrip>());
            var actions = Assert.Single(strip.Items.OfType<ToolStripMenuItem>(), item => item.Name == "actionsToolStripMenuItem");
            var cancel = Assert.Single(actions.DropDownItems.OfType<ToolStripMenuItem>(), item => item.Text == "Cancel current operation");
            cancel.PerformClick();
            Assert.True(observedToken.IsCancellationRequested);
            await change;
            Assert.Equal(!cancelDuringTopics, statsStarted);

            await using var replacement = CreateConnection("scoped", "only");
            var startedAgain = false;
            await form.ConnectAsync(() => replacement, (_, _) =>
            {
                startedAgain = true;
                return Task.FromResult<IReadOnlyList<string>>(new[] { "only" });
            });
            Assert.True(startedAgain);
        });

    [Fact]
    public Task ScopedConnectionClearsPriorNamespaceDashboardRowsAndDoesNotRediscoverThemOnRefresh() =>
        DesktopTestThread.Run(async () =>
        {
            using var form = new MainForm("");
            await using var original = CreateConnection("original");
            var dashboard = Assert.IsType<DashboardControl>(Assert.Single(form.Controls.Find("dashboardControl", true)));
            var grid = Assert.Single(dashboard.Controls.OfType<DataGridView>());
            await form.ConnectAsync(() => original,
                (_, _) => Task.FromResult<IReadOnlyList<string>>(new[] { "previous" }),
                (_, _) => Task.FromResult<IReadOnlyList<string>>(Array.Empty<string>()),
                (_, _) => Task.FromResult<IReadOnlyList<QueueRuntimeProperties>>(
                    new[] { ServiceBusModelFactory.QueueRuntimeProperties("previous") }));
            Assert.Equal("previous", Assert.Single(grid.Rows.Cast<DataGridViewRow>()).Cells[0].Value);

            await using var scoped = CreateConnection("scoped", "sales/orders/Subscriptions/audit");
            await form.ConnectAsync(() => scoped, (connection, token) => connection.GetQueuesAsync(token));
            Assert.Empty(grid.Rows.Cast<DataGridViewRow>());
            await dashboard.OnRefreshRequested();
            Assert.Empty(grid.Rows.Cast<DataGridViewRow>());
        });

    private static DesktopServiceBusConnection CreateConnection(string name, string scope = null) =>
        new($"Endpoint=sb://{name}.servicebus.windows.net/;SharedAccessKeyName=offline;SharedAccessKey=b2ZmbGluZQ==" +
            (scope == null ? "" : $";EntityPath={scope}"));
}
