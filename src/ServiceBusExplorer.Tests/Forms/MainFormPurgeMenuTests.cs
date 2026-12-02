using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Forms;
using ServiceBusExplorer.Enums;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.ServiceBus.Helpers;
using Xunit;

namespace ServiceBusExplorer.Tests.Forms
{
    [Collection("Theme UI")]
    public class MainFormPurgeMenuTests
    {
        [Fact]
        public void ActionsPurgeCloneKeepsSubmenusAndExecutesTheOriginalClickHandlerOnce()
        {
            RunSta(() =>
            {
                using (var tree = new TreeView())
                using (var context = new ContextMenuStrip())
                using (var actions = new ToolStripMenuItem("Actions"))
                using (var renameQueue = new ToolStripMenuItem())
                using (var renameTopic = new ToolStripMenuItem())
                {
                    var root = tree.Nodes.Add("Connection");
                    var queues = root.Nodes.Add(Constants.QueueEntities, "Queues");
                    var main = CreateMain(tree, root);
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    typeof(MainForm).GetField("renameQueueMenuItem", flags).SetValue(main, renameQueue);
                    typeof(MainForm).GetField("renameTopicMenuItem", flags).SetValue(main, renameTopic);
                    typeof(MainForm).GetField("currentNode", flags).SetValue(main, queues);
                    typeof(MainForm).GetField("eventClickFieldInfo", flags).SetValue(main,
                        typeof(ToolStripItem).GetField("EventClick", BindingFlags.Static | BindingFlags.NonPublic));
                    typeof(MainForm).GetField("eventsPropertyInfo", flags).SetValue(main,
                        typeof(System.ComponentModel.Component).GetProperty("Events", flags));
                    var purge = new ToolStripMenuItem("Purge");
                    var messages = new ToolStripMenuItem("Messages");
                    var deadLetters = new ToolStripMenuItem("Dead-letter Queue Messages") { Enabled = false };
                    var all = new ToolStripMenuItem("All Messages");
                    var clicks = 0;
                    TreeNode clickedTarget = null;
                    all.Click += (sender, _) => { ++clicks; clickedTarget = main.GetBulkPurgeNode(sender); };
                    purge.DropDownItems.AddRange(new ToolStripItem[] { messages, deadLetters, new ToolStripSeparator(), all });
                    context.Items.Add(purge);
                    var clones = (List<ToolStripItem>)typeof(MainForm).GetMethod("CloneItems", flags)
                        .Invoke(main, new object[] { context.Items });
                    actions.DropDownItems.AddRange(clones.ToArray());
                    var clonedPurge = actions.DropDownItems.OfType<ToolStripMenuItem>().Single();
                    Assert.Equal(4, clonedPurge.DropDownItems.Count);
                    Assert.Equal(new[] { "Messages", "Dead-letter Queue Messages", "All Messages" },
                        clonedPurge.DropDownItems.OfType<ToolStripMenuItem>().Select(item => item.Text));
                    Assert.False(clonedPurge.DropDownItems[1].Enabled);
                    Assert.IsType<ToolStripSeparator>(clonedPurge.DropDownItems[2]);
                    Assert.Same(context, purge.Owner);
                    Assert.Same(purge.DropDown, all.Owner);
                    tree.SelectedNode = root;
                    clonedPurge.DropDownItems[3].PerformClick();
                    Assert.Equal(1, clicks);
                    Assert.Same(queues, clickedTarget);
                    Assert.Equal(4, purge.DropDownItems.Count);
                }
            });
        }

        [Fact]
        public void OpenPurgeMenuKeepsItsQueueTargetWhenLoadingSelectsTheRoot()
        {
            RunSta(() =>
            {
                using (var host = new Form())
                using (var tree = new TreeView())
                using (var menu = new ContextMenuStrip())
                {
                    host.Controls.Add(tree);
                    var root = tree.Nodes.Add("Connection");
                    var queues = root.Nodes.Add(Constants.QueueEntities, "1 Queues");
                    var queue = new QueueInfo("orders");
                    AddNode(queues, new TreeNode("orders") { Tag = queue });
                    tree.SelectedNode = queues;
                    var main = CreateMain(tree, root);
                    main.BindPurgeContextMenu(menu);
                    var purge = new ToolStripMenuItem("Purge");
                    var all = new ToolStripMenuItem("All Messages");
                    purge.DropDownItems.Add(all);
                    menu.Items.Add(purge);
                    menu.Show(host, Point.Empty);
                    try
                    {
                        tree.SelectedNode = root;
                        var target = main.GetBulkPurgeNode(all);
                        Assert.Same(queues, target);
                        var request = main.GetBulkPurgeTargets(target, PurgeStrategies.All);
                        Assert.Same(queue, Assert.Single(request.Queues));
                        Assert.Contains("all queues", request.Confirmation);
                    }
                    finally { menu.Close(); }
                }
            });
        }

        [Theory]
        [InlineData(PurgeStrategies.Messages)]
        [InlineData(PurgeStrategies.DeadletteredMessages)]
        [InlineData(PurgeStrategies.All)]
        public void SubscriptionListHasPurgeTargetsAndAConfirmation(PurgeStrategies strategy)
        {
            RunSta(() =>
            {
                using (var tree = new TreeView())
                {
                    var root = tree.Nodes.Add("Connection");
                    var topics = root.Nodes.Add(Constants.TopicEntities, "Topics");
                    var topic = new TopicInfo("events");
                    var node = AddNode(topics, new TreeNode("events") { Tag = topic });
                    var group = AddNode(node, new TreeNode("Filtered Subscriptions")
                    {
                        Tag = new SubscriptionWrapper(null, topic, "name eq 'worker'")
                    });
                    var subscription = new SubscriptionWrapper(new SubscriptionInfo("events", "worker"), topic);
                    AddNode(group, new TreeNode("worker") { Tag = subscription });
                    var request = CreateMain(tree, root).GetBulkPurgeTargets(group, strategy);
                    Assert.Same(subscription, Assert.Single(request.Subscriptions));
                    Assert.Empty(request.Queues);
                    Assert.Contains("all subscriptions of the topic events", request.Confirmation);
                    Assert.DoesNotContain("purge  from", request.Confirmation);
                }
            });
        }

        [Fact]
        public void PurgeQueueFolderKeepsTheFolderScope()
        {
            RunSta(() =>
            {
                using (var tree = new TreeView())
                {
                    var root = tree.Nodes.Add("Connection");
                    var queues = root.Nodes.Add(Constants.QueueEntities, "Queues");
                    AddNode(queues, new TreeNode("outside") { Tag = new QueueInfo("outside") });
                    var folder = AddNode(queues, new TreeNode("orders")
                    {
                        Tag = new UrlSegmentWrapper(EntityType.Queue, new Uri("sb://test.servicebus.windows.net/orders"))
                    });
                    var nested = AddNode(folder, new TreeNode("incoming")
                    {
                        Tag = new UrlSegmentWrapper(EntityType.Queue, new Uri("sb://test.servicebus.windows.net/orders/incoming"))
                    });
                    var queue = new QueueInfo("orders/incoming/worker");
                    AddNode(nested, new TreeNode("worker") { Tag = queue });
                    var request = CreateMain(tree, root).GetBulkPurgeTargets(folder, PurgeStrategies.All);
                    Assert.Same(queue, Assert.Single(request.Queues));
                    Assert.Empty(request.Subscriptions);
                    Assert.Contains("all queues in this folder", request.Confirmation);
                }
            });
        }

        [Fact]
        public void PurgeTopicsFindsSubscriptionGroupsWithoutDependingOnTheFirstChild()
        {
            RunSta(() =>
            {
                using (var tree = new TreeView())
                {
                    var root = tree.Nodes.Add("Connection");
                    var topics = root.Nodes.Add(Constants.TopicEntities, "Topics");
                    var folder = AddNode(topics, new TreeNode("orders")
                    {
                        Tag = new UrlSegmentWrapper(EntityType.Topic, new Uri("sb://test.servicebus.windows.net/orders"))
                    });
                    var first = AddTopic(folder, "orders/events", "worker-a");
                    var second = AddTopic(topics, "audit", "worker-b");
                    var main = CreateMain(tree, root);
                    var all = main.GetBulkPurgeTargets(topics, PurgeStrategies.All);
                    Assert.Equal(new[] { first, second }, all.Subscriptions);
                    Assert.Empty(all.Queues);
                    var scoped = main.GetBulkPurgeTargets(folder, PurgeStrategies.All);
                    Assert.Same(first, Assert.Single(scoped.Subscriptions));
                }
            });
        }

        [Fact]
        public void EmptySubscriptionListDoesNotCreateAnInvalidPurgeTarget()
        {
            RunSta(() =>
            {
                using (var tree = new TreeView())
                {
                    var root = tree.Nodes.Add("Connection");
                    var group = AddNode(root, new TreeNode("Subscriptions")
                    {
                        Tag = new SubscriptionWrapper(null, new TopicInfo("empty"))
                    });
                    group.Nodes.Add("placeholder");
                    var request = CreateMain(tree, root).GetBulkPurgeTargets(group, PurgeStrategies.All);
                    Assert.Empty(request.Subscriptions);
                    Assert.Empty(request.Queues);
                }
            });
        }

        private static TreeNode AddNode(TreeNode parent, TreeNode node)
        {
            parent.Nodes.Add(node);
            return node;
        }

        private static SubscriptionWrapper AddTopic(TreeNode parent, string name, string subscriptionName)
        {
            var topic = new TopicInfo(name);
            var node = AddNode(parent, new TreeNode(name) { Tag = topic });
            node.Nodes.Add("unrelated-child");
            var group = AddNode(node, new TreeNode("Subscriptions") { Tag = new SubscriptionWrapper(null, topic) });
            var subscription = new SubscriptionWrapper(new SubscriptionInfo(name, subscriptionName), topic);
            AddNode(group, new TreeNode(subscriptionName) { Tag = subscription });
            return subscription;
        }

        private static MainForm CreateMain(TreeView tree, TreeNode root)
        {
            var main = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(MainForm).GetField("serviceBusTreeView", flags).SetValue(main, tree);
            typeof(MainForm).GetField("rootNode", flags).SetValue(main, root);
            return main;
        }

        private static void RunSta(Action test)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { test(); }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(10000), "Purge menu test did not finish.");
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
