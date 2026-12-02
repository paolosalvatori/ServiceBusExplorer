#if NETFRAMEWORK
using RuleDescription = ServiceBusExplorer.Helpers.RuleInfo;
using MessageCountDetails = ServiceBusExplorer.Helpers.EntityMessageCounts;
using QueueDescription = ServiceBusExplorer.Helpers.QueueInfo;
using TopicDescription = ServiceBusExplorer.Helpers.TopicInfo;
using SubscriptionDescription = ServiceBusExplorer.Helpers.SubscriptionInfo;
#region Copyright
//=======================================================================================
// Microsoft Azure Customer Advisory Team
//
// This sample is supplemental to the technical guidance published on my personal
// blog at http://blogs.msdn.com/b/paolos/.
//
// Author: Paolo Salvatori
//=======================================================================================
// Copyright (c) Microsoft Corporation. All rights reserved.
//
// LICENSED UNDER THE APACHE LICENSE, VERSION 2.0 (THE "LICENSE"); YOU MAY NOT USE THESE
// FILES EXCEPT IN COMPLIANCE WITH THE LICENSE. YOU MAY OBTAIN A COPY OF THE LICENSE AT
// http://www.apache.org/licenses/LICENSE-2.0
// UNLESS REQUIRED BY APPLICABLE LAW OR AGREED TO IN WRITING, SOFTWARE DISTRIBUTED UNDER THE
// LICENSE IS DISTRIBUTED ON AN "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
// KIND, EITHER EXPRESS OR IMPLIED. SEE THE LICENSE FOR THE SPECIFIC LANGUAGE GOVERNING
// PERMISSIONS AND LIMITATIONS UNDER THE LICENSE.
//=======================================================================================
#endregion

#region Using Directives
using Azure;
using Azure.ResourceManager.EventGrid;
using EventGridExplorerLibrary;
using Microsoft.Azure.NotificationHubs;
using Microsoft.ServiceBus.Messaging;

using ServiceBusExplorer.Common.Entities;
using ServiceBusExplorer.Common.Helpers;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Enums;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.ServiceBus.Helpers;
using ServiceBusExplorer.UIHelpers;
using ServiceBusExplorer.Utilities.Helpers;
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ServiceBusExplorer.UIHelpers.Theming;
#endregion

#endif
namespace ServiceBusExplorer.Forms
{
    public partial class MainForm : ThemedForm
    {
#if NETFRAMEWORK
        #region Private Constants
        //***************************
        // Formats
        //***************************
        private const string DateFormat = "<{0,2:00}:{1,2:00}:{2,2:00}> {3}";
        private const string EntityFileNameFormat = "{0} {1} {2}.xml";
        private const string EntitiesFileNameFormat = "{0} {1}.xml";
        private const string UrlSegmentFormat = "{0}/{1}";
        private const string PartitionFormat = "{0,2:00}";
        private const string NamespaceTypeFormat = "{0} Namespace";

        //***************************
        // Messages
        //***************************
        private const string QueueRetrievedFormat = "The queue {0} has been successfully retrieved.";
        private const string TopicRetrievedFormat = "The topic {0} has been successfully retrieved.";
        private const string RelayRetrievedFormat = "The relay {0} has been successfully retrieved.";
        private const string SubscriptionRetrievedFormat = "The subscription {0} for the {1} topic has been successfully retrieved.";
        private const string RuleRetrievedFormat = "The rule {0} for the {1} subscription of the {2} topic has been successfully retrieved.";
        private const string EventHubRetrievedFormat = "The event hub {0} has been successfully retrieved.";
        private const string PartitionsRetrievedFormat = "{0} partitions for the event hub {1} have been successfully retrieved.";
        private const string ConsumerGroupsRetrievedFormat = "{0} consumer groups for the event hub {1} have been successfully retrieved.";
        private const string PartitionRetrievedFormat = "The partition {0} of the event hub {1} has been successfully retrieved.";
        private const string ConsumerGroupRetrievedFormat = "The consumer group {0} of the event hub {1} has been successfully retrieved.";
        private const string NotificationHubRetrievedFormat = "The notification hub {0} has been successfully retrieved.";
        private const string TestQueueFormat = "Test Queue: {0}";
        private const string TestTopicFormat = "Test Topic: {0}";
        private const string TestSubscriptionFormat = "Test Subscription: {0}";
        private const string CreateQueue = "Create Queue";
        private const string CreateTopic = "Create Topic";
        private const string CreateRelay = "Create Relay";
        private const string CreateSubscription = "Create Subscription";
        private const string CreateEventHub = "Create Event Hub";
        private const string CreateConsumerGroup = "Create Consumer Group";
        private const string CreateNotificationHub = "Create Notification Hub";
        private const string AddRule = "Add Rule";
        private const string DuplicateSubscriptionFormat = "Duplicate Subscription: {0}";
        private const string DuplicateQueueFormat = "Duplicate Queue: {0}";
        private const string ViewNamespaceFormat = "View Namespace: {0}";
        private const string ViewQueueFormat = "View Queue: {0}";
        private const string ViewTopicFormat = "View Topic: {0}";
        private const string ViewSubscriptionFormat = "View Subscription: {0}";
        private const string ViewRelayFormat = "View Relay: {0}";
        private const string ViewRuleFormat = "View Rule: {0}";
        private const string ViewEventHubFormat = "View Event Hub: {0}";
        private const string ViewPartitionFormat = "View Partition: {0}";
        private const string ViewConsumerGroupFormat = "View Consumer Group: {0}";
        private const string ViewNotificationHubFormat = "View Notification Hub: {0}";
        private const string TestRelayFormat = "Test Relay: {0}";
        private const string DeleteAllEntities = "All the entities will be permanently deleted.";
        private const string DeleteAllQueues = "All the queues will be permanently deleted.";
        private const string DeleteAllQueuesInPath = "All the queues in [{0}] will be permanently deleted.";
        private const string DeleteAllTopics = "All the topics will be permanently deleted.";
        private const string DeleteAllTopicsInPath = "All the topics in [{0}] will be permanently deleted.";
        private const string DeleteAllRelays = "All the relays will be permanently deleted.";
        private const string DeleteAllRelaysInPath = "All the relays in [{0}] will be permanently deleted.";
        private const string DeleteAllSubscriptions = "All the subscriptions will be permanently deleted.";
        private const string DeleteAllRules = "All the rules will be permanently deleted.";
        private const string DeleteAllEventHubs = "All the event hubs will be permanently deleted.";
        private const string DeleteAllConsumerGroups = "All the consumer groups of the event hub {0} will be permanently deleted with the exception of the $Default.";
        private const string DeleteAllNotificationHubs = "All the notification hubs will be permanently deleted.";
        private const string EntitiesExported = "Selected entities have been exported to {0}.";
        private const string EntitiesImported = "Entities have been imported from {0}.";
        private const string EnableTopic = "Enable Topic";
        private const string DisableTopic = "Disable Topic";
        private const string EnableSubscription = "Enable Subscription";
        private const string DisableSubscription = "Disable Subscription";
        private const string EnableEventHub = "Enable Event Hub";
        private const string DisableEventHub = "Disable Event Hub";
        private const string NoNamespaceWithKeyMessageFormat = "No namespace with key equal to [{0}] exists in the serviceBusNamespaces section of the configuration file.";
        private const string TopicCreatedFormat = "The topic {0} was successfully created.";
        private const string SubscriptionCreatedFormat = "The subscription {0} was successfully created.";
        private const string TopicDeletedFormat = "The topic {0} was successfully deleted.";
        private const string SubscriptionDeletedFormat = "The subscription {0} was successfully deleted.";
        private const string EventPublishedFormat = "The event was successfully published to topic {0}.";
        private const string EventsReceivedFormatPlural = "[{0}] events for the subscription {1} were received.";
        private const string EventsReceivedFormatSingular = "[{0}] event for the subscription {1} was received.";

        //***************************
        // Constants
        //***************************
        private const string ServiceBusNamespaces = "serviceBusNamespaces";
        private const string BrokeredMessageInspectors = "brokeredMessageInspectors";
        private const string EventDataInspectors = "eventDataInspectors";
        private const string BrokeredMessageGenerators = "brokeredMessageGenerators";
        private const string EventDataGenerators = "eventDataGenerators";
        private const string AllEntities = "Entities";
        private const string SubscriptionEntities = "Subscriptions";
        private const string PartitionEntities = "Partitions";
        private const string ConsumerGroupEntities = "Consumer Groups";
        private const string FilteredQueueEntities = "Queues (Filtered)";
        private const string FilteredTopicEntities = "Topics (Filtered)";
        private const string FilteredSubscriptionEntities = "Subscriptions (Filtered)";
        private const string RuleEntities = "Rules";
        private const string QueueEntity = "Queue";
        private const string TopicEntity = "Topic";
        private const string SubscriptionEntity = "Subscription";
        private const string RuleEntity = "Rule";
        private const string RelayEntity = "Relay";
        private const string EventHubEntity = "Event Hub";
        private const string ConsumerGroupEntity = "Consumer Group";
        private const string NotificationHubEntity = "Notification Hub";
        private const string Entity = "Entity";
        private const string SaveEntityAsTitle = "Save File As";
        private const string OpenEntityAsTitle = "Open File";
        private const string XmlExtension = "xml";
        private const string XmlFilter = "XML Files|*.xml";
        private const string ImportToolStripMenuItemName = "importEntityMenuItem2";
        private const string ImportToolStripMenuItemText = "Import Entities";
        private const string ImportToolStripMenuItemToolTipText = "Import entity definition from file.";
        private const string EventClick = "EventClick";
        private const string EventsProperty = "Events";
        private const string ScrollInternalMethod = "ScrollInternal";
        private const string ChangeStatusTopicMenuItem = "changeStatusTopicMenuItem";
        private const string ChangeStatusSubscriptionMenuItem = "changeStatusSubscriptionMenuItem";
        private const string ChangeStatusEventHubMenuItem = "changeStatusEventHubMenuItem";
        private const string DefaultConsumerGroupName = "$Default";
        private const string EventGridSubscriptionDeliveryMode = "Queue";
        private const int MaxEventsReceive = 100;

        //***************************
        // Icons
        //***************************
        private const int QueueListIconIndex = 0;
        private const int TopicListIconIndex = 1;
        private const int QueueIconIndex = 2;
        private const int TopicIconIndex = 3;
        private const int SubscriptionListIconIndex = 4;
        private const int SubscriptionIconIndex = 5;
        private const int RuleListIconIndex = 4;
        private const int RuleIconIndex = 6;
        private const int AzureIconIndex = 7;
        private const int RelayListIconIndex = 8;
        private const int RelayLeafIconIndex = 9;
        internal const int UrlSegmentIconIndex = 10;
        private const int GreyQueueIconIndex = 12;
        private const int GreyTopicIconIndex = 13;
        private const int GreySubscriptionIconIndex = 14;
        private const int NotificationHubListIconIndex = 15;
        private const int NotificationHubIconIndex = 16;
        private const int EventHubListIconIndex = 17;
        private const int EventHubIconIndex = 18;
        private const int GreyEventHubIconIndex = 19;
        private const int PartitionListIconIndex = 4;
        private const int PartitionIconIndex = 20;
        private const int ConsumerGroupListIconIndex = 4;
        private const int ConsumerGroupIconIndex = 21;
        private const int EventGridNamespaceIconIndex = 24;
        private const int EventGridTopicIconIndex = 25;
        private const int EventGridSubscriptionIconIndex = 26;
        private const int EventGridEntityIconIndex = 27;

        //***************************
        // Sizes
        //***************************
        #endregion

        #region Private Instance Fields
        private readonly ServiceBusHelper serviceBusHelper;
        private TreeNode rootNode;
        private TreeNode currentNode;
        private readonly FieldInfo eventClickFieldInfo;
        private readonly PropertyInfo eventsPropertyInfo;
        private readonly MethodInfo scrollInternalMethodInfo;
        private readonly MethodInfo scrollInternalByDeltaMethodInfo;
        private int savedConnectionsWheelDelta;
        private string messageFile;
        private bool importing;
        private ConfigFileUse configFileUse;
        private bool showMessageCount = true;
        private bool saveMessageToFile = true;
        private bool savePropertiesToFile = true;
        private bool saveCheckpointsToFile = true;
        private bool closeInProgress;
        private readonly List<Tuple<string, string>> fileNames = new List<Tuple<string, string>>();
        private readonly string argumentName;
        private readonly string argumentValue;
        private string messageBodyType = BodyType.Stream.ToString();
        private BlockingCollection<string> logCollection = new BlockingCollection<string>();
        private CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
        private Task logTask;
        private ServiceBusHelper discoveryHelper;
        private IReadOnlyList<string> activeEntities = Array.Empty<string>();
        private List<TreeNode> treeNodesToLazyLoad = new List<TreeNode>();
        private EventGridLibrary eventGridLibrary;
        private CancellationTokenSource eventGridRefresh;
        private readonly EventGridSubscriptionLoads<TreeNode> eventGridSubscriptionLoads = new EventGridSubscriptionLoads<TreeNode>();
        private readonly ContextMenuStrip eventGridRootContextMenuStrip;
        private NamespaceTopicEndpoint namespaceTopicEndpoint;
        private readonly System.Windows.Forms.Timer filterDebounceTimer;
        private readonly ServiceBusExplorer.Helpers.TreeViewFilterHelper treeViewFilterHelper = new ServiceBusExplorer.Helpers.TreeViewFilterHelper();
        private string _pendingSelectionName;
        private string _pendingSelectionType;
        #endregion

        #region Private Static Fields
        private static IWebProxy initialDefaultWebProxy;

        private static IDictionary<string, Func<MessageCountDetails, long>> messageCountRetriever = new Dictionary<string, Func<MessageCountDetails, long>>
        {
            { Constants.ActiveMessages, mcd => mcd.ActiveMessageCount },
            { Constants.DeadLetterMessages, mcd => mcd.DeadLetterMessageCount },
            { Constants.ScheduledMessages, mcd => mcd.ScheduledMessageCount },
            { Constants.TransferMessages, mcd => mcd.TransferMessageCount },
            { Constants.TransferDeadLetterMessages, mcd => mcd.TransferDeadLetterMessageCount },
        };
        #endregion

        #region Public Constructor
        /// <summary>
        /// Initializes a new instance of the MainForm class.
        /// </summary>
        public MainForm(string logMessage) : this()
        {
            BindFrameworkCommands();
            EntraWindowOwners.Register(this, mainWindow: true);
            queueContextMenuStrip.Opening += (_, __) => UpdateRenameAvailability();
            topicContextMenuStrip.Opening += (_, __) => UpdateRenameAvailability();
            eventGridRootContextMenuStrip = new ContextMenuStrip(components);
            eventGridRootContextMenuStrip.Items.Add("Refresh Event Grid Topics", null, async (sender, args) => await ShowEventGridEntities());
            logTask = Task.Factory.StartNew(AsyncWriteToLog).ContinueWith(t =>
            {
                if (t.IsFaulted && t.Exception != null)
                {
                    WriteToLog(t.Exception.Message);
                }
            });
            Trace.Listeners.Add(new LogTraceListener(MainForm.StaticWriteToLog));
            serviceBusHelper = new ServiceBusHelper(WriteToLog);
            serviceBusHelper.OnCreate += serviceBusHelper_OnCreate;
            serviceBusHelper.OnDelete += serviceBusHelper_OnDelete;
            serviceBusTreeView.TreeViewNodeSorter = new TreeViewHelper();
            filterDebounceTimer = new System.Windows.Forms.Timer(components) { Interval = 250 };
            filterDebounceTimer.Tick += (s, args) =>
            {
                filterDebounceTimer.Stop();
                ApplyTreeViewFilter(filterTreeViewTextBox.Text);
                if (_pendingSelectionName != null)
                {
                    SelectNodeInTree(_pendingSelectionName, _pendingSelectionType);
                    _pendingSelectionName = null;
                    _pendingSelectionType = null;
                }
            };
            UIHelpers.NativeMethods.SendMessage(filterTreeViewTextBox.Handle, UIHelpers.NativeMethods.EM_SETCUEBANNER, IntPtr.Zero, "Filter queues/topics...");
            eventClickFieldInfo = typeof(ToolStripItem).GetField(EventClick, BindingFlags.NonPublic | BindingFlags.Static);
            eventsPropertyInfo = typeof(Component).GetProperty(EventsProperty, BindingFlags.NonPublic | BindingFlags.Instance);
            // ToolStripDropDownMenu has no mouse wheel support; ScrollInternal(bool up) is what its scroll buttons call.
            scrollInternalMethodInfo = typeof(ToolStripDropDownMenu).GetMethod(ScrollInternalMethod, BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(bool) }, null);
            scrollInternalByDeltaMethodInfo = typeof(ToolStripDropDownMenu).GetMethod(ScrollInternalMethod, BindingFlags.NonPublic | BindingFlags.Instance, null, new[] { typeof(int) }, null);
            savedConnectionsToolStripMenuItem.DropDown.MouseWheel += SavedConnectionsDropDown_MouseWheel;
            savedConnectionsToolStripMenuItem.DropDown.Closed += SavedConnectionsDropDown_Closed;
            configFileUse = TwoFilesConfiguration.GetCurrentConfigFileUse();

            LoadSavedConnections(EnvironmentConnectionString);
            GetBrokeredMessageInspectorsFromConfiguration();
            GetEventDataInspectorsFromConfiguration();
            GetBrokeredMessageGeneratorsFromConfiguration();
            GetEventDataGeneratorsFromConfiguration();
            GetServiceBusNamespaceSettingsFromConfiguration();
            ThemeManager.RegisterComponents(components);
            ReadEventHubPartitionCheckpointFile();
            DisplayNewVersionInformation();
            InitializeDashboard();

            WriteToLog(logMessage);
        }

        private void BindFrameworkCommands()
        {
            this.connectUsingEntraToolStripMenuItem.Click += new System.EventHandler(this.connectUsingEntraToolStripMenuItem_Click);
            this.logOutFromEntraToolStripMenuItem.Click += new System.EventHandler(this.logOutFromEntraToolStripMenuItem_Click);
            this.manageArmEventHubMenuItem.Click += new System.EventHandler(this.manageArmEventHubMenuItem_Click);
            this.createIoTHubListenerMenuItem.Click += new System.EventHandler(this.createIoTHubListenerMenuItem_Click);
            this.createEventHubListenerMenuItem.Click += new System.EventHandler(this.createEventHubListenerMenuItem_Click);
            this.optionsToolStripMenuItem.Click += new System.EventHandler(this.optionsToolStripMenuItem_Click);
            this.deleteEntityMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.copyNamespaceUrlMenuItem.Click += new System.EventHandler(this.copyNamespaceUrlMenuItem_Click);
            this.copyConnectionStringMenuItem.Click += new System.EventHandler(this.copyConnectionStringMenuItem_Click);
            this.exportEntityMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.importEntityMenuItem.Click += new System.EventHandler(this.importEntity_Click);
            this.expandSubTreeMenuItem1.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem1.Click += new System.EventHandler(this.collapseEntity_Click);
            this.createQueueMenuItem.Click += new System.EventHandler(this.createEntity_Click);
            this.deleteQueuesMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.filterQueueMenuItem.Click += new System.EventHandler(this.filterEntity_Click);
            this.exportQueuesMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.expandSubTreeMenuItem2.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem2.Click += new System.EventHandler(this.collapseEntity_Click);
            this.messagesToolStripMenuItem1.Click += new System.EventHandler(this.bulkPurgeMessagesToolStripMenuItem_Click);
            this.deadletterQueueMessagesToolStripMenuItem1.Click += new System.EventHandler(this.bulkPurgeDeadletterQueueMessagesToolStripMenuItem_Click);
            this.allMessagesToolStripMenuItem1.Click += new System.EventHandler(this.bulkPurgeAllMessagesToolStripMenuItem_Click);
            this.removeRuleMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.addRuleMenuItem2.Click += new System.EventHandler(this.createEntity_Click);
            this.deleteRulesMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.addSubscriptionMenuItem2.Click += new System.EventHandler(this.createEntity_Click);
            this.deleteSubscriptionsMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.filterSubscriptionsMenuItem.Click += new System.EventHandler(this.filterEntity_Click);
            this.expandSubTreeMenuItem6.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem6.Click += new System.EventHandler(this.collapseEntity_Click);
            this.createEventGridSubscriptionMenuItem.Click += new System.EventHandler(this.createEntity_Click);
            this.removeSubscriptionMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.duplicateSubscriptionMenuItem.Click += new System.EventHandler(this.duplicateSubscriptionMenuItem_Click);
            this.changeStatusSubscriptionMenuItem.Click += new System.EventHandler(this.changeStatusEntity_Click);
            this.addRuleMenuItem1.Click += new System.EventHandler(this.createEntity_Click);
            this.copySubscriptionUrlMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.copySubscriptionDeadletterSubscriptionUrlMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.expandSubTreeMenuItem7.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem7.Click += new System.EventHandler(this.collapseEntity_Click);
            this.testSubscriptionSDIMenuItem.Click += new System.EventHandler(this.testEntityInSDIMode_Click);
            this.testSubscriptionMDIMenuItem.Click += new System.EventHandler(this.testEntityInMDIMode_Click);
            this.subReceiveMessagesMenuItem.Click += new System.EventHandler(this.receiveMessages_Click);
            this.subscriptionReceiveDeadletterQueueMessagesMenuItem.Click += new System.EventHandler(this.receiveMessages_Click);
            this.subscriptionPurgeMessagesMenuItem.Click += new System.EventHandler(this.purgeMessages_Click);
            this.subscriptionPurgeDeadletterQueueMessagesMenuItem.Click += new System.EventHandler(this.purgeDeadletterQueueMessages_Click);
            this.subscriptionPurgeAllMenuItem.Click += new System.EventHandler(this.purgeAllMenuItem_Click);
            this.getSubscriptionMessageSessionsMenuItem.Click += new System.EventHandler(this.getMessageSessions_Click);
            this.changeStatusTopicMenuItem.Click += new System.EventHandler(this.changeStatusEntity_Click);
            this.deleteTopicMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.renameTopicMenuItem.Click += new System.EventHandler(this.renameEntity_Click);
            this.exportTopicMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.addSubscriptionMenuItem1.Click += new System.EventHandler(this.createEntity_Click);
            this.deleteTopicSubscriptionsMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.copyTopicUrlMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.expandSubTreeMenuItem5.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem5.Click += new System.EventHandler(this.collapseEntity_Click);
            this.testTopicSDIMenuItem.Click += new System.EventHandler(this.testEntityInSDIMode_Click);
            this.testTopicMDIMenuItem.Click += new System.EventHandler(this.testEntityInMDIMode_Click);
            this.topicPurgeMessagesToolStripMenuItem.Click += new System.EventHandler(this.bulkPurgeMessagesToolStripMenuItem_Click);
            this.topicPurgeDeadletterQueueMessagesToolStripMenuItem.Click += new System.EventHandler(this.bulkPurgeDeadletterQueueMessagesToolStripMenuItem_Click);
            this.topicPurgeAllMessagesToolStripMenuItem.Click += new System.EventHandler(this.bulkPurgeAllMessagesToolStripMenuItem_Click);
            this.publishEventsTopicMenuItem.Click += new System.EventHandler(this.publishEvent_Click);
            this.deleteEventGridTopicMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.receiveEventsSubscriptionMenuItem.Click += new System.EventHandler(this.receiveEvent_Click);
            this.deleteEventGridSubscriptionMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.deleteQueueMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.renameQueueMenuItem.Click += new System.EventHandler(this.renameEntity_Click);
            this.duplicateQueueMenuItem.Click += new System.EventHandler(this.duplicateQueueMenuItem_Click);
            this.exportQueueMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.copyQueueUrlMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.copyQueueDeadletterQueueUrlMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.testQueueSDIMenuItem.Click += new System.EventHandler(this.testEntityInSDIMode_Click);
            this.testQueueMDIMenuItem.Click += new System.EventHandler(this.testEntityInMDIMode_Click);
            this.queueReceiveMessagesMenuItem.Click += new System.EventHandler(this.receiveMessages_Click);
            this.queueReceiveDeadletterQueueMessagesMenuItem.Click += new System.EventHandler(this.receiveMessages_Click);
            this.queueReceiveTransferDeadletterQueueMessagesMenuItem.Click += new System.EventHandler(this.receiveMessages_Click);
            this.queuePurgeMessagesMenuItem.Click += new System.EventHandler(this.purgeMessages_Click);
            this.queuePurgeDeadletterQueueMessagesMenuItem.Click += new System.EventHandler(this.purgeDeadletterQueueMessages_Click);
            this.queuePurgeAllMenuItem.Click += new System.EventHandler(this.purgeAllMenuItem_Click);
            this.getQueueMessageSessionsMenuItem.Click += new System.EventHandler(this.getMessageSessions_Click);
            this.createTopicMenuItem.Click += new System.EventHandler(this.createEntity_Click);
            this.deleteTopicsMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.filterTopicsMenuItem.Click += new System.EventHandler(this.filterEntity_Click);
            this.exportTopicsMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.expandSubTreeMenuItem3.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem3.Click += new System.EventHandler(this.collapseEntity_Click);
            this.messagesToolStripMenuItem.Click += new System.EventHandler(this.bulkPurgeMessagesToolStripMenuItem_Click);
            this.deadletterQueueMessagesToolStripMenuItem.Click += new System.EventHandler(this.bulkPurgeDeadletterQueueMessagesToolStripMenuItem_Click);
            this.allMessagesToolStripMenuItem.Click += new System.EventHandler(this.bulkPurgeAllMessagesToolStripMenuItem_Click);
            this.createEventGridTopicMenuItem.Click += new System.EventHandler(this.createEntity_Click);
            this.toolStripMenuItem15.Click += new System.EventHandler(this.createEntity_Click);
            this.toolStripMenuItem16.Click += new System.EventHandler(this.deleteEntity_Click);
            this.toolStripMenuItem21.Click += new System.EventHandler(this.exportEntity_Click);
            this.expandSubTreeMenuItem11.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem11.Click += new System.EventHandler(this.collapseEntity_Click);
            this.folderCreateQueueMenuItem.Click += new System.EventHandler(this.createEntity_Click);
            this.folderDeleteQueuesMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.folderExportQueuesMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.expandSubTreeMenuItem9.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem9.Click += new System.EventHandler(this.collapseEntity_Click);
            this.messagesToolStripMenuItem2.Click += new System.EventHandler(this.bulkPurgeMessagesToolStripMenuItem_Click);
            this.deadletterMessagesToolStripMenuItem.Click += new System.EventHandler(this.bulkPurgeDeadletterQueueMessagesToolStripMenuItem_Click);
            this.allToolStripMenuItem.Click += new System.EventHandler(this.bulkPurgeAllMessagesToolStripMenuItem_Click);
            this.folderCreateTopicMenuItem.Click += new System.EventHandler(this.createEntity_Click);
            this.folderDeleteTopicsMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.folderExportTopicsMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.expandSubTreeMenuItem10.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem10.Click += new System.EventHandler(this.collapseEntity_Click);
            this.messagesToolStripMenuItem3.Click += new System.EventHandler(this.bulkPurgeMessagesToolStripMenuItem_Click);
            this.deadletterQueueMessagesToolStripMenuItem2.Click += new System.EventHandler(this.bulkPurgeDeadletterQueueMessagesToolStripMenuItem_Click);
            this.allMessagesToolStripMenuItem2.Click += new System.EventHandler(this.bulkPurgeAllMessagesToolStripMenuItem_Click);
            this.expandSubTreeMenuItem12.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseSubTreeMenuItem12.Click += new System.EventHandler(this.collapseEntity_Click);
            this.deleteNotificationHubMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.exportNotificationHubMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.copyUrlNotificationHubMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.getRegistrationsNotificationHubMenuItem.Click += new System.EventHandler(this.getRegistrationsNotificationHubMenuItem_Click);
            this.createNotificationHubMenuItem.Click += new System.EventHandler(this.createEntity_Click);
            this.deleteNotificationHubsMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.exportNotificationHubsMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.expandNotificationHubMenuItem.Click += new System.EventHandler(this.expandEntity_Click);
            this.collapseNotificationHubMenuItem.Click += new System.EventHandler(this.collapseEntity_Click);
            this.changeStatusEventHubMenuItem.Click += new System.EventHandler(this.changeStatusEntity_Click);
            this.deleteEventHubMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.exportEventHubMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.createConsumerGroupMenuItem.Click += new System.EventHandler(this.createEntity_Click);
            this.deleteConsumerGroupsMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.copyEventHubUrlMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.toolStripMenuItem11.Click += new System.EventHandler(this.expandEntity_Click);
            this.toolStripMenuItem12.Click += new System.EventHandler(this.collapseEntity_Click);
            this.createEventHubMenuItem.Click += new System.EventHandler(this.createEntity_Click);
            this.deleteEventHubsMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.toolStripMenuItem4.Click += new System.EventHandler(this.exportEntity_Click);
            this.toolStripMenuItem5.Click += new System.EventHandler(this.expandEntity_Click);
            this.toolStripMenuItem6.Click += new System.EventHandler(this.collapseEntity_Click);
            this.createConsumerGroupMenuItem1.Click += new System.EventHandler(this.createEntity_Click);
            this.deleteConsumerGroupsMenuItem1.Click += new System.EventHandler(this.deleteEntity_Click);
            this.toolStripMenuItem10.Click += new System.EventHandler(this.expandEntity_Click);
            this.toolStripMenuItem13.Click += new System.EventHandler(this.collapseEntity_Click);
            this.copyPartitionUrlMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.toolStripMenuItem8.Click += new System.EventHandler(this.expandEntity_Click);
            this.toolStripMenuItem9.Click += new System.EventHandler(this.collapseEntity_Click);
            this.deleteConsumerGroupMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.getPartitionDataMenuItem.Click += new System.EventHandler(this.getPartitionDataMenuItem_Click);
            this.copyConsumerGroupUrlMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.toolStripMenuItem17.Click += new System.EventHandler(this.expandEntity_Click);
            this.toolStripMenuItem18.Click += new System.EventHandler(this.collapseEntity_Click);
            this.toolStripMenuItem1.Click += new System.EventHandler(this.createEntity_Click);
            this.toolStripMenuItem2.Click += new System.EventHandler(this.deleteEntity_Click);
            this.toolStripMenuItem3.Click += new System.EventHandler(this.exportEntity_Click);
            this.toolStripMenuItem7.Click += new System.EventHandler(this.expandEntity_Click);
            this.toolStripMenuItem14.Click += new System.EventHandler(this.collapseEntity_Click);
            this.deleteRelayMenuItem.Click += new System.EventHandler(this.deleteEntity_Click);
            this.exportRelayMenuItem.Click += new System.EventHandler(this.exportEntity_Click);
            this.copyRelayUrlMenuItem.Click += new System.EventHandler(this.copyEntityUrl_Click);
            this.toolStripMenuItem27.Click += new System.EventHandler(this.testEntityInSDIMode_Click);
            this.toolStripMenuItem28.Click += new System.EventHandler(this.testEntityInMDIMode_Click);
            this.linkLabelNewVersionAvailable.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.linkLabelNewVersionAvailable_LinkClicked);
            this.serviceBusTreeView.BeforeExpand += new System.Windows.Forms.TreeViewCancelEventHandler(this.serviceBusTreeView_BeforeExpand);
            this.serviceBusTreeView.KeyDown += new System.Windows.Forms.KeyEventHandler(this.serviceBusTreeView_KeyDown);
            this.lstLog.KeyDown += new System.Windows.Forms.KeyEventHandler(this.lstLog_KeyDown);
        }

        private void InitializeDashboard()
        {
            dashboardControl.Initialize(null, null, null, msg => WriteToLog(msg));
            dashboardControl.OnRowSelected = DashboardRowSelected;
            dashboardControl.OnRowDoubleClicked = (name, type) =>
            {
                // CellClick already fires first and calls DashboardRowSelected for tree sync.
                // Only switch tab here to avoid double invocation.
                mainTabControl.SelectedTab = tabPageExplorer;
            };
            dashboardControl.OnRefreshRowRequested = DashboardRefreshRowAsync;
            dashboardControl.OnRefreshRequested = async () => await ShowEntities(EntityType.All);
            dashboardControl.OnSyncWithTreeViewChanged = () => dashboardControl.ApplyFilter(filterTreeViewTextBox.Text);
        }

        private void SetDiscoveryConnection(ServiceBusHelper connection, IReadOnlyList<string> entities)
        {
            discoveryHelper = connection;
            activeEntities = entities;
            rootNode = null;
            currentNode = null;
            _pendingSelectionName = null;
            _pendingSelectionType = null;
            treeViewFilterHelper.Clear();
            var queues = connection != null && entities.Contains(Constants.QueueEntities);
            var topics = connection != null && entities.Contains(Constants.TopicEntities);
            dashboardControl.Initialize(
                queues ? () => connection.GetQueues(FilterExpressionHelper.QueueFilterExpression, ServerTimeout) : (Func<IEnumerable<QueueDescription>>)null,
                topics ? () => connection.GetTopics(FilterExpressionHelper.TopicFilterExpression, ServerTimeout) : (Func<IEnumerable<TopicDescription>>)null,
                topics ? connection.GetSubscriptions : (Func<string, IEnumerable<SubscriptionDescription>>)null,
                msg => WriteToLog(msg));
        }

        internal static string GetNamespaceServiceTitle(NamespaceService service)
        {
            switch (service)
            {
                case NamespaceService.ServiceBus: return "Service Bus";
                case NamespaceService.EventHubs: return "Event Hubs";
                case NamespaceService.NotificationHubs: return "Notification Hubs";
                case NamespaceService.Relay: return "Relay";
                case NamespaceService.Custom: return "Custom";
                default: throw new ArgumentOutOfRangeException(nameof(service));
            }
        }

        private async Task ActivateNamespace(ServiceBusNamespace profile)
        {
            // Entra's existing audience check completes during Connect. SAS only has explicit service metadata.
            var connection = new ServiceBusHelper(WriteToLog, serviceBusHelper);
            ResetEventGridConnection();
            SetDiscoveryConnection(connection, profile.GetDiscoveryEntities(connection.IsEventHubNamespace, connection.IsCloudNamespace));
            var service = GetNamespaceServiceTitle(profile.GetDiscoveryService(connection.IsEventHubNamespace));
            SetTitle(profile.Namespace, service);
            panelTreeView.HeaderText = string.Format(NamespaceTypeFormat, service);
            foreach (var control in panelMain.Controls.OfType<UserControl>().ToArray())
                control.Dispose();
            panelMain.Controls.Clear();
            SetEmptyMainPanelBackground(panelMain);
            await ShowEntities(EntityType.All);
        }

        private async Task OpenNamespace(string key, ServiceBusNamespace profile)
        {
            if (profile == null) return;
            if (!profile.IsEntra && profile.KnownSelection == null)
            {
                await OpenConnectDialog(key, profile.ConnectionString);
                return;
            }
            if (serviceBusHelper.Connect(profile)) await ActivateNamespace(profile);
        }

        internal static void SetEmptyMainPanelBackground(Control panel)
        {
            if (panel == null)
                throw new ArgumentNullException(nameof(panel));

            ThemeManager.SetHostedBackground(panel);
        }

        private void DashboardRowSelected(string name, string type)
        {
            if (rootNode == null) return;

            bool hasFilter = !string.IsNullOrEmpty(filterTreeViewTextBox.Text);
            if (hasFilter && !dashboardControl.SyncWithTreeView)
            {
                // Sync off: clear filter, then reselect after tree is restored by debounce timer
                _pendingSelectionName = name;
                _pendingSelectionType = type;
                filterTreeViewTextBox.Text = string.Empty;
                return;
            }

            // Sync on (or no filter): select directly — node is already visible in filtered tree
            SelectNodeInTree(name, type);
        }

        private void SelectNodeInTree(string name, string type)
        {
            if (rootNode == null) return;

            TreeNode targetNode = null;

            if (type == "Queue")
            {
                var queueListNode = FindNode(Constants.QueueEntities, rootNode);
                if (queueListNode != null)
                    targetNode = FindNode(name, queueListNode);
            }
            else if (type == "Subscription")
            {
                var parts = name.Split(new[] { " / " }, 2, StringSplitOptions.None);
                if (parts.Length == 2)
                {
                    var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                    if (topicListNode != null)
                    {
                        var topicNode = FindNode(parts[0], topicListNode);
                        if (topicNode != null)
                        {
                            EnsureNodeHasBeenLazyLoaded(topicNode);
                            if (topicNode.Nodes.ContainsKey(SubscriptionEntities))
                            {
                                var subscriptionsNode = topicNode.Nodes[SubscriptionEntities];
                                targetNode = FindNode(parts[1], subscriptionsNode);
                            }
                        }
                    }
                }
            }

            if (targetNode != null)
            {
                serviceBusTreeView.SelectedNode = targetNode;
                targetNode.EnsureVisible();
                HandleNodeMouseClick(targetNode);
            }
        }

        private async Task DashboardRefreshRowAsync(string name, string type)
        {
            DashboardRowSelected(name, type);
            await RefreshSelectedEntity();
        }

        void DisplayNewVersionInformation()
        {
#if DEBUG
            linkLabelNewVersionAvailable.Visible = true;
            linkLabelNewVersionAvailable.Text = "Debug Version";
            linkLabelNewVersionAvailable.LinkArea = new LinkArea(0, 0);
            linkLabelNewVersionAvailable.TabStop = false;
            ThemeManager.SetHeaderBrandText(linkLabelNewVersionAvailable);
#else
            var isLatest = VersionProvider.IsLatestVersion(out var releaseInfo, WriteToLog);
            if (!isLatest)
            {
                linkLabelNewVersionAvailable.Visible = true;
                linkLabelNewVersionAvailable.Text = $"New Version {releaseInfo.Version} is available";
            }
            else
            {
                linkLabelNewVersionAvailable.Visible = false;
            }
#endif
        }

        private void UpdateSavedConnectionsMenu()
        {
            savedConnectionsToolStripMenuItem.DropDownItems.Clear();
            savedConnectionsToolStripMenuItem.Enabled = false;

            List<Keys> allowedShortCutKeys = new List<Keys>()
            {
                Keys.Control | Keys.D1,
                Keys.Control | Keys.D2,
                Keys.Control | Keys.D3,
                Keys.Control | Keys.D4,
                Keys.Control | Keys.D5
            };

            foreach (var namespaceKey in serviceBusHelper.ServiceBusNamespaces.Keys.OrderBy(k => k))
            {
                if (serviceBusHelper.ServiceBusNamespaces[namespaceKey].UserCreated)
                {
                    var shortcutKey = allowedShortCutKeys.Count > 0 ? allowedShortCutKeys.First() : Keys.None;
                    if (allowedShortCutKeys.Count > 0) allowedShortCutKeys.RemoveAt(0);

                    var menuItem = new ToolStripMenuItem
                    {
                        Text = namespaceKey,
                        ShortcutKeys = shortcutKey,
                        Tag = namespaceKey
                    };
                    menuItem.Click += SavedConnectionToolStripMenuItem_Click;

                    savedConnectionsToolStripMenuItem.DropDownItems.Add(menuItem);
                }
            }

            if (savedConnectionsToolStripMenuItem.DropDownItems.Count > 0)
            {
                savedConnectionsToolStripMenuItem.Enabled = true;
            }
        }

        private void SavedConnectionsDropDown_Closed(object sender, ToolStripDropDownClosedEventArgs e)
        {
            savedConnectionsWheelDelta = 0;
        }

        private void SavedConnectionsDropDown_MouseWheel(object sender, MouseEventArgs e)
        {
            if (scrollInternalMethodInfo == null ||
                scrollInternalByDeltaMethodInfo == null ||
                !(sender is ToolStripDropDownMenu dropDownMenu) ||
                e.Delta == 0)
            {
                return;
            }

            if (dropDownMenu.Items.Count == 0)
            {
                return;
            }
            var firstItem = dropDownMenu.Items[0];
            var lastItem = dropDownMenu.Items[dropDownMenu.Items.Count - 1];

            // Touchpads and high-resolution wheels send deltas smaller than one notch, so accumulate them.
            if (savedConnectionsWheelDelta != 0 && Math.Sign(savedConnectionsWheelDelta) != Math.Sign(e.Delta))
            {
                savedConnectionsWheelDelta = 0;
            }
            savedConnectionsWheelDelta += e.Delta;

            var up = e.Delta > 0;
            var steps = Math.Abs(savedConnectionsWheelDelta) / SystemInformation.MouseWheelScrollDelta;
            if (steps == 0)
            {
                return;
            }
            savedConnectionsWheelDelta %= SystemInformation.MouseWheelScrollDelta;
            try
            {
                for (var i = 0; i < steps; i++)
                {
                    var displayRectangle = dropDownMenu.DisplayRectangle;
                    if (up ? firstItem.Bounds.Top >= displayRectangle.Top : lastItem.Bounds.Bottom <= displayRectangle.Bottom)
                    {
                        savedConnectionsWheelDelta = 0;
                        return;
                    }
                    scrollInternalMethodInfo.Invoke(dropDownMenu, new object[] { up });

                    // ScrollInternal(bool) scrolls a whole item and can pass the end; scroll back by the excess.
                    var excess = up ? firstItem.Bounds.Top - displayRectangle.Top : displayRectangle.Bottom - lastItem.Bounds.Bottom;
                    if (excess > 0)
                    {
                        scrollInternalByDeltaMethodInfo.Invoke(dropDownMenu, new object[] { up ? excess : -excess });
                    }
                }
            }
            catch (TargetInvocationException)
            {
                // A failed scroll is harmless and must not raise the unhandled exception dialog.
            }
        }

        private async void SavedConnectionToolStripMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                var key = (string)((ToolStripMenuItem)sender).Tag;
                await OpenNamespace(key, serviceBusHelper.ServiceBusNamespaces[key]);
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        /// <summary>
        /// Initializes a new instance of the MainForm class.
        /// </summary>
        /// <param name="argument">Argument type (n or c).</param>
        /// <param name="value">Argument value</param>
        public MainForm(string argument, string value, string logMessage)
            : this(logMessage)
        {
            argumentName = argument;
            argumentValue = value;
        }
#endregion

        #region Event Handlers
        private void duplicateSubscriptionMenuItem_Click(object sender, EventArgs e)
        {
            var subscriptionWrapper = serviceBusTreeView.SelectedNode.Tag as SubscriptionWrapper;
            panelMain.HeaderText = string.Format(DuplicateSubscriptionFormat, subscriptionWrapper.SubscriptionDescription.Name);
            ShowSubscription(subscriptionWrapper, true);
        }

        private void duplicateQueueMenuItem_Click(object sender, EventArgs e)
        {
            var queueWrappper = serviceBusTreeView.SelectedNode.Tag as QueueDescription;
            panelMain.HeaderText = string.Format(DuplicateQueueFormat, queueWrappper.Path);
            ShowQueue(queueWrappper, queueWrappper.Path, true);
        }

        internal bool ConnectWithSettings(Func<bool> connect, Microsoft.ServiceBus.ConnectivityMode connectivity,
            bool webSockets, List<string> selectedEntities,
            string queueFilter = null, string topicFilter = null, string subscriptionFilter = null)
        {
            if (!ConnectAndPublishSettings(connect, connectivity, webSockets, queueFilter, topicFilter, subscriptionFilter))
                return false;
            SelectedEntities = new List<string>(selectedEntities);
            return true;
        }

        internal static bool ConnectAndPublishSettings(Func<bool> connect, Microsoft.ServiceBus.ConnectivityMode connectivity,
            bool webSockets, string queueFilter, string topicFilter, string subscriptionFilter)
        {
            var previousConnectivity = ServiceBusHelper.ConnectivityMode;
            var previousWebSockets = ServiceBusHelper.UseAmqpWebSockets;
            var connected = false;
            try
            {
                ServiceBusHelper.ConnectivityMode = connectivity;
                ServiceBusHelper.UseAmqpWebSockets = webSockets;
                connected = connect();
                if (connected)
                {
                    FilterExpressionHelper.QueueFilterExpression = queueFilter;
                    FilterExpressionHelper.TopicFilterExpression = topicFilter;
                    FilterExpressionHelper.SubscriptionFilterExpression = subscriptionFilter;
                }
                return connected;
            }
            finally
            {
                if (!connected)
                {
                    ServiceBusHelper.ConnectivityMode = previousConnectivity;
                    ServiceBusHelper.UseAmqpWebSockets = previousWebSockets;
                }
            }
        }

        async void connectUsingSASToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await OpenConnectDialog();
        }

        private async Task OpenConnectDialog(string key = null, string rawConnection = null)
        {
            try
            {
                using (var connectForm = new ConnectForm(serviceBusHelper, configFileUse, EntraTenantIds))
                {
                    if (key != null || rawConnection != null) connectForm.SelectProfile(key, rawConnection);
                    if (connectForm.ShowDialog() != DialogResult.OK)
                    {
                        UpdateSavedConnectionsMenu();
                        return;
                    }
                    UpdateSavedConnectionsMenu();

                    if (!connectForm.TryConnectToNamespace(out var serviceBusNamespace)) return;
                    await ActivateNamespace(serviceBusNamespace);
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        internal bool CanOpenArmEventHub => !eventGridSelected &&
            (serviceBusHelper.NamespaceUri == null || serviceBusHelper.IsEntra);

        private void manageArmEventHubMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                if (!CanOpenArmEventHub)
                {
                    MessageBox.Show(this, "Open a new Explorer window or connect with Entra to manage an Event Hub via ARM.",
                        "Event Hubs management", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                var labels = new List<string> { "Event Hub resource ID (Azure public cloud)" };
                if (!serviceBusHelper.IsEntra) labels.Add("Microsoft Entra tenant ID");
                using (var input = new ParameterForm("Open Event Hub in Azure Resource Manager", labels,
                    labels.Select(_ => string.Empty).ToList(), labels.Select(_ => false).ToList()))
                {
                    if (input.ShowDialog(this) != DialogResult.OK) return;
                    var management = serviceBusHelper.OpenArmEventHub(input.ParameterValues[0], input.ParameterValues.ElementAtOrDefault(1));
                    using (var form = new EventHubArmForm(management))
                        form.ShowDialog(this);
                }
            }
            catch (Exception ex) { HandleException(ex); }
        }

        async void connectUsingEntraToolStripMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                using (var connectForm = new EventGridConnectForm())
                {
                    if (connectForm.ShowDialog() != DialogResult.OK)
                    {
                        UpdateSavedConnectionsMenu();
                        return;
                    }

                    ResetEventGridConnection(selectingEventGrid: true);
                    UpdateSavedConnectionsMenu();

                    NamespaceName = connectForm.NamespaceName;
                    ResourceGroupName = connectForm.ResourceGroup;

                    eventGridLibrary = new EventGridLibrary(
                        connectForm.SubscriptionId,
                        connectForm.RetryTimeout,
                        connectForm.CustomId,
                        WriteToLog);
                    SetDiscoveryConnection(null, connectForm.SelectedEntities.ToList().AsReadOnly());

                    SetTitle(connectForm.NamespaceName, "Event Grid");
                    panelTreeView.HeaderText = string.Format(NamespaceTypeFormat, "Event Grid");

                    foreach (var userControl in panelMain.Controls.OfType<UserControl>())
                    {
                        userControl.Dispose();
                    }

                    panelMain.Controls.Clear();
                    SetEmptyMainPanelBackground(panelMain);

                    serviceBusTreeView.Nodes.Clear();
                    rootNode = null;
                    namespaceTopicEndpoint = null;
                    await ShowEventGridEntities();
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }


        /// <summary>
        /// Opens the options dialog.
        /// </summary>
        /// <param name="sender">MainForm object</param>
        /// <param name="e">System.EventArgs parameter</param>
        private async void optionsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            var mainSettings = new MainSettings
            {
                ThemeMode = ThemeManager.Mode,
                LogFontSize = (decimal)lstLog.Font.Size,
                TreeViewFontSize = (decimal)serviceBusTreeView.Font.Size,
                RetryCount = RetryHelper.RetryCount,
                RetryTimeout = RetryHelper.RetryTimeout,
                ReceiveTimeout = ReceiveTimeout,
                ServerTimeout = ServerTimeout,
                PrefetchCount = PrefetchCount,
                TopCount = TopCount,
                SenderThinkTime = SenderThinkTime,
                ReceiverThinkTime = ReceiverThinkTime,
                MonitorRefreshInterval = MonitorRefreshInterval,

                ShowMessageCount = showMessageCount,
                UseAscii = UseAscii,
                SaveMessageToFile = saveMessageToFile,
                SavePropertiesToFile = savePropertiesToFile,
                SaveCheckpointsToFile = saveCheckpointsToFile,

                Label = Label,
                MessageFile = messageFile,
                MessageText = MessageText,
                MessageContentType = MessageContentType,

                SelectedEntities = SelectedEntities,
                SelectedMessageCounts = SelectedMessageCounts,
                MessageBodyType = messageBodyType,
                ConnectivityMode = ServiceBusHelper.ConnectivityMode,
                UseAmqpWebSockets = ServiceBusHelper.UseAmqpWebSockets,
                EncodingType = ServiceBusHelper.EncodingType,

                ProxyOverrideDefault = ProxyOverrideDefault,
                ProxyAddress = ProxyAddress,
                ProxyBypassList = ProxyBypassList,
                ProxyBypassOnLocal = ProxyBypassOnLocal,
                ProxyUseDefaultCredentials = ProxyUseDefaultCredentials,
                ProxyUserName = ProxyUserName,
                ProxyPassword = ProxyPassword,

                EntraSystemBrowserOnly = EntraCredentialFactory.UseSystemBrowserOnly,
                EntraTenantIds = EntraTenantIds,

                NodesColors = NodesColors
            };

            var configuration = TwoFilesConfiguration.Create(configFileUse, WriteToLog);

            mainSettings.DisableAccidentalDeletionPrevention = configuration.GetBoolValue(
                ConfigurationParameters.DisableAccidentalDeletionPrevention, defaultValue: false, WriteToLog);

            var lastConfigFileUse = configFileUse;

            using (var optionForm = new OptionForm(mainSettings, configFileUse))
            {
                if (optionForm.ShowDialog() != DialogResult.OK)
                {
                    return;
                }

                EntraCredentialFactory.UseSystemBrowserOnly = optionForm.MainSettings.EntraSystemBrowserOnly;
                configFileUse = optionForm.ConfigFileUse;

                if (lastConfigFileUse != configFileUse)
                {
                    LoadSavedConnections(EnvironmentConnectionString);
                }

                lstLog.Font = new Font(lstLog.Font.FontFamily, (float)optionForm.MainSettings.LogFontSize);
                serviceBusTreeView.Font = new Font(serviceBusTreeView.Font.FontFamily,
                    (float)optionForm.MainSettings.TreeViewFontSize);
                RetryHelper.RetryCount = optionForm.MainSettings.RetryCount;
                RetryHelper.RetryTimeout = optionForm.MainSettings.RetryTimeout;
                ReceiveTimeout = optionForm.MainSettings.ReceiveTimeout;
                ServerTimeout = optionForm.MainSettings.ServerTimeout;
                PrefetchCount = optionForm.MainSettings.PrefetchCount;
                TopCount = optionForm.MainSettings.TopCount;
                SenderThinkTime = optionForm.MainSettings.SenderThinkTime;
                ReceiverThinkTime = optionForm.MainSettings.ReceiverThinkTime;
                MonitorRefreshInterval = optionForm.MainSettings.MonitorRefreshInterval;

                var reloadEntities = false;
                if (showMessageCount != optionForm.MainSettings.ShowMessageCount)
                {
                    showMessageCount = optionForm.MainSettings.ShowMessageCount;
                    reloadEntities = true;
                }
                if (!SelectedMessageCounts.SequenceEqual(optionForm.MainSettings.SelectedMessageCounts))
                {
                    SelectedMessageCounts = optionForm.MainSettings.SelectedMessageCounts;
                    reloadEntities = true;
                }
                if (reloadEntities)
                {
                    await ShowEntities(EntityType.All);
                }

                UseAscii = optionForm.MainSettings.UseAscii;
                saveMessageToFile = optionForm.MainSettings.SaveMessageToFile;
                savePropertiesToFile = optionForm.MainSettings.SavePropertiesToFile;
                saveCheckpointsToFile = optionForm.MainSettings.SaveCheckpointsToFile;

                Label = optionForm.MainSettings.Label;
                messageFile = optionForm.MainSettings.MessageFile;
                MessageText = optionForm.MainSettings.MessageText;
                MessageContentType = optionForm.MainSettings.MessageContentType;

                SelectedEntities = optionForm.MainSettings.SelectedEntities;

                messageBodyType = optionForm.MainSettings.MessageBodyType;
                ServiceBusHelper.ConnectivityMode = optionForm.MainSettings.ConnectivityMode;
                ServiceBusHelper.UseAmqpWebSockets = optionForm.MainSettings.UseAmqpWebSockets;
                ServiceBusHelper.EncodingType = optionForm.MainSettings.EncodingType;

                SetProxy(optionForm.MainSettings);

                EntraTenantIds = optionForm.MainSettings.EntraTenantIds;

                NodesColors = optionForm.MainSettings.NodesColors;
            }

            ReapplyColors(rootNode);
        }

        /// <summary>
        /// Saves the log to a text file
        /// </summary>
        /// <param name="sender">MainForm object</param>
        /// <param name="e">System.EventArgs parameter</param>

        /// <summary>
        /// Handles cancel events raised by user defined controls.
        /// </summary>
        void MainForm_OnCancel()
        {
            foreach (var userControl in panelMain.Controls.OfType<UserControl>())
            {
                userControl.Dispose();
            }
            panelMain.Controls.Clear();
            SetEmptyMainPanelBackground(panelMain);
            panelMain.HeaderText = Entity;
            if (currentNode != null)
            {
                serviceBusTreeView.SelectedNode = currentNode;
                currentNode.EnsureVisible();
                HandleNodeMouseClick(currentNode);
            }
            else
            {
                serviceBusTreeView.SelectedNode = rootNode;
                rootNode.EnsureVisible();
                HandleNodeMouseClick(rootNode);
            }
        }

        /// <summary>
        /// Handles refresh events raised by user defined controls.
        /// </summary>
        async void MainForm_OnRefresh()
        {
            if (currentNode != null)
            {
                serviceBusTreeView.SelectedNode = currentNode;
                currentNode.EnsureVisible();
                await RefreshSelectedEntity();
            }
        }

        /// <summary>
        /// Handles refresh events raised by user defined controls.
        /// </summary>
        void MainForm_OnChangeStatus()
        {
            if (currentNode != null)
            {
                serviceBusTreeView.SelectedNode = currentNode;
                currentNode.EnsureVisible();
                changeStatusEntity_Click(null, null);
            }
        }

        /// <summary>
        /// Individuates and remove the node corresponding to the deleted entity.
        /// </summary>
        /// <param name="args">The ServiceBusHelperEventArgs object containing the reference to the deleted entity.</param>
        async void serviceBusHelper_OnDelete(ServiceBusHelperEventArgs args)
        {
            try
            {
                serviceBusTreeView.SuspendDrawing();
                serviceBusTreeView.SuspendLayout();
                foreach (var userControl in panelMain.Controls.OfType<UserControl>())
                {
                    userControl.Dispose();
                }
                panelMain.Controls.Clear();
                SetEmptyMainPanelBackground(panelMain);
                panelMain.HeaderText = Entity;
                serviceBusTreeView.SelectedNode = rootNode;
                rootNode.EnsureVisible();
                // QueueDescription Entity
                if (args.EntityType == EntityType.Queue)
                {
                    string queueName = null;
                    if (args.EntityInstance is string)
                    {
                        queueName = args.EntityInstance as string;
                    }
                    else
                    {
                        var queueDescription = args.EntityInstance as QueueDescription;
                        if (queueDescription != null)
                        {
                            queueName = queueDescription.Path;
                        }
                    }
                    var queueListNode = FindNode(Constants.QueueEntities, rootNode);
                    if (!string.IsNullOrWhiteSpace(queueName))
                    {
                        DeleteNode(queueName, queueListNode);
                        dashboardControl?.RemoveRow(queueName);
                    }
                    else
                    {
                        await ShowEntities(EntityType.Queue);
                    }
                    serviceBusTreeView.SelectedNode = queueListNode;
                    queueListNode.EnsureVisible();
                    HandleNodeMouseClick(queueListNode);
                    return;
                }
                // TopicDescription Entity
                if (args.EntityType == EntityType.Topic)
                {
                    string topicName = null;
                    if (args.EntityInstance is string)
                    {
                        topicName = args.EntityInstance as string;
                    }
                    else
                    {
                        var topicDescription = args.EntityInstance as TopicDescription;
                        if (topicDescription != null)
                        {
                            topicName = topicDescription.Path;
                        }
                    }
                    var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                    if (!string.IsNullOrWhiteSpace(topicName))
                    {
                        DeleteNode(topicName, topicListNode);
                        dashboardControl?.RemoveRowsWithPrefix(topicName);
                    }
                    else
                    {
                        await ShowEntities(EntityType.Topic);
                    }
                    serviceBusTreeView.SelectedNode = topicListNode;
                    topicListNode.EnsureVisible();
                    HandleNodeMouseClick(topicListNode);
                    return;
                }
                // RelayDescription Entity
                if (args.EntityType == EntityType.Relay)
                {
                    string relayName = null;
                    if (args.EntityInstance is string)
                    {
                        relayName = args.EntityInstance as string;
                    }
                    else
                    {
                        var relayDescription = args.EntityInstance as RelayDescription;
                        if (relayDescription != null)
                        {
                            relayName = relayDescription.Path;
                        }
                    }
                    var relayListNode = FindNode(Constants.RelayEntities, rootNode);
                    if (!string.IsNullOrWhiteSpace(relayName))
                    {
                        DeleteNode(relayName, relayListNode);
                    }
                    else
                    {
                        await ShowEntities(EntityType.Relay);
                    }
                    serviceBusTreeView.SelectedNode = relayListNode;
                    relayListNode.EnsureVisible();
                    HandleNodeMouseClick(relayListNode);
                    return;
                }
                // EventHubDescription Entity
                if (args.EntityType == EntityType.EventHub)
                {
                    string eventHubName = null;
                    if (args.EntityInstance is string)
                    {
                        eventHubName = args.EntityInstance as string;
                    }
                    else
                    {
                        var eventHubDescription = args.EntityInstance as EventHubDescription;
                        if (eventHubDescription != null)
                        {
                            eventHubName = eventHubDescription.Path;
                        }
                    }
                    var eventHubListNode = FindNode(Constants.EventHubEntities, rootNode);
                    if (!string.IsNullOrWhiteSpace(eventHubName))
                    {
                        DeleteNode(eventHubName, eventHubListNode);
                    }
                    else
                    {
                        await ShowEntities(EntityType.EventHub);
                    }
                    serviceBusTreeView.SelectedNode = eventHubListNode;
                    eventHubListNode.EnsureVisible();
                    HandleNodeMouseClick(eventHubListNode);
                    return;
                }
                // NotificationHubDescription Entity
                if (args.EntityType == EntityType.NotificationHub)
                {
                    string notificationHubName = null;
                    if (args.EntityInstance is string)
                    {
                        notificationHubName = args.EntityInstance as string;
                    }
                    else
                    {
                        var notificationHubDescription = args.EntityInstance as NotificationHubDescription;
                        if (notificationHubDescription != null)
                        {
                            notificationHubName = notificationHubDescription.Path;
                        }
                    }
                    var notificationHubListNode = FindNode(Constants.NotificationHubEntities, rootNode);
                    if (!string.IsNullOrWhiteSpace(notificationHubName))
                    {
                        DeleteNode(notificationHubName, notificationHubListNode);
                    }
                    else
                    {
                        await ShowEntities(EntityType.NotificationHub);
                    }
                    serviceBusTreeView.SelectedNode = notificationHubListNode;
                    notificationHubListNode.EnsureVisible();
                    HandleNodeMouseClick(notificationHubListNode);
                    return;
                }
                // SubscriptionDescription Entity
                if (args.EntityType == EntityType.Subscription)
                {
                    var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                    var subscription = args.EntityInstance as SubscriptionDescription;
                    if (subscription != null &&
                        !string.IsNullOrWhiteSpace(subscription.TopicPath))
                    {
                        var topicNode = FindNode(subscription.TopicPath, topicListNode);
                        if (topicNode == null)
                        {
                            await ShowEntities(EntityType.Topic);
                            return;
                        }
                        if (topicNode.Nodes.ContainsKey(SubscriptionEntities))
                        {
                            var subscriptionsNode = topicNode.Nodes[SubscriptionEntities];
                            if (subscriptionsNode.Nodes.ContainsKey(subscription.Name))
                            {
                                subscriptionsNode.Nodes.RemoveByKey(subscription.Name);
                                dashboardControl?.RemoveRow($"{subscription.TopicPath} / {subscription.Name}");
                                if (subscriptionsNode.Nodes.Count == 0)
                                {
                                    topicNode.Nodes.Clear();
                                    serviceBusTreeView.SelectedNode = topicNode;
                                    topicNode.EnsureVisible();
                                    HandleNodeMouseClick(topicNode);
                                }
                                else
                                {
                                    subscriptionsNode.Expand();
                                    serviceBusTreeView.SelectedNode = subscriptionsNode;
                                    subscriptionsNode.EnsureVisible();
                                    HandleNodeMouseClick(subscriptionsNode);
                                }
                            }
                            else
                            {
                                await ShowEntities(EntityType.Topic);
                                return;
                            }
                        }
                        else
                        {
                            await ShowEntities(EntityType.Topic);
                            return;
                        }
                    }
                    else
                    {
                        await ShowEntities(EntityType.Topic);
                        return;
                    }
                    serviceBusTreeView.SelectedNode = null;
                    return;
                }
                // RuleDescription Entity
                if (args.EntityType == EntityType.Rule)
                {
                    var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                    var wrapper = args.EntityInstance as RuleWrapper;
                    if (wrapper != null &&
                        wrapper.RuleDescription != null &&
                        wrapper.SubscriptionDescription != null &&
                        !string.IsNullOrWhiteSpace(wrapper.RuleDescription.Name) &&
                        !string.IsNullOrWhiteSpace(wrapper.SubscriptionDescription.TopicPath))
                    {
                        var topicNode = FindNode(wrapper.SubscriptionDescription.TopicPath, topicListNode);
                        if (topicNode == null)
                        {
                            await ShowEntities(EntityType.Topic);
                            return;
                        }
                        if (topicNode.Nodes.ContainsKey(SubscriptionEntities))
                        {
                            var subscriptionsNode = topicNode.Nodes[SubscriptionEntities];
                            if (subscriptionsNode.Nodes.ContainsKey(wrapper.SubscriptionDescription.Name))
                            {
                                var subscriptionNode = subscriptionsNode.Nodes[wrapper.SubscriptionDescription.Name];
                                if (subscriptionNode.Nodes.ContainsKey(RuleEntities))
                                {
                                    var rulesNode = subscriptionNode.Nodes[RuleEntities];
                                    if (rulesNode.Nodes.ContainsKey(wrapper.RuleDescription.Name))
                                    {
                                        rulesNode.Nodes.RemoveByKey(wrapper.RuleDescription.Name);
                                        if (rulesNode.Nodes.Count == 0)
                                        {
                                            subscriptionNode.Nodes.Clear();
                                            serviceBusTreeView.SelectedNode = subscriptionNode;
                                            subscriptionNode.EnsureVisible();
                                            HandleNodeMouseClick(subscriptionsNode);
                                        }
                                        else
                                        {
                                            rulesNode.Expand();
                                            serviceBusTreeView.SelectedNode = rulesNode;
                                            rulesNode.EnsureVisible();
                                            HandleNodeMouseClick(rulesNode);
                                        }
                                    }
                                }
                                else
                                {
                                    await ShowEntities(EntityType.Topic);
                                    return;
                                }
                            }
                            else
                            {
                                await ShowEntities(EntityType.Topic);
                                return;
                            }
                        }
                        else
                        {
                            await ShowEntities(EntityType.Topic);
                            return;
                        }
                    }
                    else
                    {
                        await ShowEntities(EntityType.Topic);
                        return;
                    }
                    serviceBusTreeView.SelectedNode = null;
                }
                // ConsumerGroupDescription Entity
                if (args.EntityType == EntityType.ConsumerGroup)
                {
                    var eventHubListNode = FindNode(Constants.EventHubEntities, rootNode);
                    var notificationHub = args.EntityInstance as ConsumerGroupDescription;
                    if (!string.IsNullOrWhiteSpace(notificationHub?.EventHubPath))
                    {
                        var eventHubNode = FindNode(notificationHub.EventHubPath, eventHubListNode);
                        if (eventHubNode == null)
                        {
                            await ShowEntities(EntityType.EventHub);
                            return;
                        }
                        if (eventHubNode.Nodes.ContainsKey(ConsumerGroupEntities))
                        {
                            var notificationHubsNode = eventHubNode.Nodes[ConsumerGroupEntities];
                            if (notificationHubsNode.Nodes.ContainsKey(notificationHub.Name))
                            {
                                notificationHubsNode.Nodes.RemoveByKey(notificationHub.Name);
                                if (notificationHubsNode.Nodes.Count == 0)
                                {
                                    eventHubNode.Nodes.Clear();
                                    serviceBusTreeView.SelectedNode = eventHubNode;
                                    eventHubNode.EnsureVisible();
                                    HandleNodeMouseClick(eventHubNode);
                                }
                                else
                                {
                                    notificationHubsNode.Expand();
                                    serviceBusTreeView.SelectedNode = notificationHubsNode;
                                    notificationHubsNode.EnsureVisible();
                                    HandleNodeMouseClick(notificationHubsNode);
                                }
                            }
                            else
                            {
                                await ShowEntities(EntityType.EventHub);
                                return;
                            }
                        }
                        else
                        {
                            await ShowEntities(EntityType.EventHub);
                            return;
                        }
                    }
                    else
                    {
                        await ShowEntities(EntityType.EventHub);
                        return;
                    }
                    serviceBusTreeView.SelectedNode = null;
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                InvalidateTreeViewFilter();
                serviceBusTreeView.ResumeDrawing();
                serviceBusTreeView.ResumeLayout();
            }
        }

        /// <summary>
        /// Adds a node to the treeview for the newly created entity.
        /// </summary>
        /// <param name="args">The ServiceBusHelperEventArgs object containing the reference to the newly created entity.</param>
        // ReSharper disable once FunctionComplexityOverflow
        void serviceBusHelper_OnCreate(ServiceBusHelperEventArgs args)
        {
            try
            {
                serviceBusTreeView.SuspendDrawing();
                serviceBusTreeView.SuspendLayout();

                // QueueDescription Entity
                if (args.EntityType == EntityType.Queue)
                {
                    var queue = args.EntityInstance as QueueDescription;
                    if (queue != null)
                    {
                        var queueListNode = FindNode(Constants.QueueEntities, rootNode);
                        var node = CreateNode(queue.Path, queue, queueListNode, false);
                        if (node == null)
                        {
                            return;
                        }
                        serviceBusTreeView.Sort();
                        dashboardControl?.AddRow(queue.Path, "Queue");
                        panelMain.HeaderText = string.Format(ViewQueueFormat, queue.Path);
                        if (!importing)
                        {
                            serviceBusTreeView.SelectedNode = node;
                            node.EnsureVisible();
                            HandleNodeMouseClick(serviceBusTreeView.SelectedNode);
                        }
                        else
                        {
                            queueListNode.Expand();
                        }
                    }
                    return;
                }

                // TopicDescription Entity
                if (args.EntityType == EntityType.Topic)
                {
                    var topic = args.EntityInstance as TopicDescription;
                    if (topic != null)
                    {
                        var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                        var node = CreateNode(topic.Path, topic, topicListNode, false);
                        if (node == null)
                        {
                            return;
                        }
                        serviceBusTreeView.Sort();
                        panelMain.HeaderText = string.Format(ViewTopicFormat, topic.Path);
                        if (!importing)
                        {
                            serviceBusTreeView.SelectedNode = node;
                            node.EnsureVisible();
                            HandleNodeMouseClick(serviceBusTreeView.SelectedNode);
                        }
                        else
                        {
                            topicListNode.Expand();
                        }
                    }
                    return;
                }

                // RelayDescription Entity
                if (args.EntityType == EntityType.Relay)
                {
                    var relay = args.EntityInstance as RelayDescription;
                    if (relay != null)
                    {
                        var relayListNode = FindNode(Constants.RelayEntities, rootNode);
                        var node = CreateNode(relay.Path, relay, relayListNode, false);
                        if (node == null)
                        {
                            return;
                        }
                        serviceBusTreeView.Sort();
                        panelMain.HeaderText = string.Format(ViewRelayFormat, relay.Path);
                        if (!importing)
                        {
                            serviceBusTreeView.SelectedNode = node;
                            node.EnsureVisible();
                            HandleNodeMouseClick(serviceBusTreeView.SelectedNode);
                        }
                        else
                        {
                            relayListNode.Expand();
                        }
                    }
                    return;
                }

                // EventHubDescription Entity
                if (args.EntityType == EntityType.EventHub)
                {
                    var eventHub = args.EntityInstance as EventHubDescription;
                    if (eventHub != null)
                    {
                        var eventHubListNode = FindNode(Constants.EventHubEntities, rootNode);
                        var node = CreateNode(eventHub.Path, eventHub, eventHubListNode, false);
                        if (node == null)
                        {
                            return;
                        }
                        serviceBusTreeView.Sort();
                        panelMain.HeaderText = string.Format(ViewEventHubFormat, eventHub.Path);
                        if (!importing)
                        {
                            serviceBusTreeView.SelectedNode = node;
                            node.EnsureVisible();
                            HandleNodeMouseClick(serviceBusTreeView.SelectedNode);
                        }
                        else
                        {
                            eventHubListNode.Expand();
                        }
                    }
                    return;
                }
                // NotificationHubDescription Entity
                if (args.EntityType == EntityType.NotificationHub)
                {
                    var notificationHub = args.EntityInstance as NotificationHubDescription;
                    if (notificationHub != null)
                    {
                        var notificationHubListNode = FindNode(Constants.NotificationHubEntities, rootNode);
                        var node = CreateNode(notificationHub.Path, notificationHub, notificationHubListNode, false);
                        if (node == null)
                        {
                            return;
                        }
                        serviceBusTreeView.Sort();
                        panelMain.HeaderText = string.Format(ViewNotificationHubFormat, notificationHub.Path);
                        if (!importing)
                        {
                            serviceBusTreeView.SelectedNode = node;
                            node.EnsureVisible();
                            HandleNodeMouseClick(serviceBusTreeView.SelectedNode);
                        }
                        else
                        {
                            notificationHubListNode.Expand();
                        }
                    }
                    return;
                }

                // SubscriptionDescription Entity
                if (args.EntityType == EntityType.Subscription)
                {
                    var wrapper = args.EntityInstance as SubscriptionWrapper;
                    if (wrapper == null ||
                        wrapper.TopicDescription == null ||
                        wrapper.SubscriptionDescription == null)
                    {
                        return;
                    }
                    var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                    var topicNode = FindNode(wrapper.TopicDescription.Path, topicListNode);
                    if (topicNode != null)
                    {
                        TreeNode subscriptionsNode;

                        if (topicNode.Nodes.ContainsKey(SubscriptionEntities))
                        {
                            subscriptionsNode = topicNode.Nodes[SubscriptionEntities];
                        }
                        else
                        {
                            subscriptionsNode = topicNode.Nodes.Add(SubscriptionEntities,
                                                                    SubscriptionEntities,
                                                                    wrapper.SubscriptionDescription.Status == EntityStatus.Active ? SubscriptionListIconIndex : GreySubscriptionIconIndex,
                                                                    wrapper.SubscriptionDescription.Status == EntityStatus.Active ? SubscriptionListIconIndex : GreySubscriptionIconIndex);
                            subscriptionsNode.ContextMenuStrip = subscriptionsContextMenuStrip;
                            subscriptionsNode.Tag = new SubscriptionWrapper(null, wrapper.TopicDescription, FilterExpressionHelper.SubscriptionFilterExpression);
                        }
                        var subscriptionNode = subscriptionsNode.Nodes.Add(wrapper.SubscriptionDescription.Name,
                                                                           GetNameAndMessageCountText(wrapper.SubscriptionDescription.Name, wrapper.SubscriptionDescription.MessageCountDetails),
                                                                           wrapper.SubscriptionDescription.Status == EntityStatus.Active ? SubscriptionIconIndex : GreySubscriptionIconIndex,
                                                                           wrapper.SubscriptionDescription.Status == EntityStatus.Active ? SubscriptionIconIndex : GreySubscriptionIconIndex);
                        subscriptionNode.ContextMenuStrip = subscriptionContextMenuStrip;
                        subscriptionNode.Tag = new SubscriptionWrapper(wrapper.SubscriptionDescription, wrapper.TopicDescription);
                        subscriptionsNode.Expand();
                        dashboardControl?.AddRow($"{wrapper.TopicDescription.Path} / {wrapper.SubscriptionDescription.Name}", "Subscription");
                        panelMain.HeaderText = string.Format(ViewSubscriptionFormat, wrapper.SubscriptionDescription.Name);
                        if (!importing)
                        {
                            serviceBusTreeView.SelectedNode = subscriptionsNode.Nodes[wrapper.SubscriptionDescription.Name];
                            serviceBusTreeView.SelectedNode.EnsureVisible();
                            HandleNodeMouseClick(serviceBusTreeView.SelectedNode);
                        }
                        var rules = serviceBusHelper.GetRules(wrapper.SubscriptionDescription);
                        var ruleDescriptions = rules as RuleDescription[] ?? rules.ToArray();
                        if (ruleDescriptions.Any())
                        {
                            subscriptionNode.Nodes.Clear();
                            var rulesNode = subscriptionNode.Nodes.Add(RuleEntities, RuleEntities, RuleListIconIndex, RuleListIconIndex);
                            rulesNode.ContextMenuStrip = rulesContextMenuStrip;
                            rulesNode.Tag = new RuleWrapper(null, wrapper.SubscriptionDescription);
                            foreach (var rule in ruleDescriptions)
                            {
                                var ruleNode = rulesNode.Nodes.Add(rule.Name, rule.Name, RuleIconIndex, RuleIconIndex);
                                ruleNode.ContextMenuStrip = ruleContextMenuStrip;
                                ruleNode.Tag = new RuleWrapper(rule, wrapper.SubscriptionDescription);
                            }
                        }
                    }
                    return;
                }

                // RuleDescription Entity
                if (args.EntityType == EntityType.Rule)
                {
                    var wrapper = args.EntityInstance as RuleWrapper;
                    if (wrapper?.SubscriptionDescription == null ||
                        wrapper?.RuleDescription == null)
                    {
                        return;
                    }
                    var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                    var topicNode = FindNode(wrapper.SubscriptionDescription.TopicPath, topicListNode);
                    if (topicNode != null)
                    {
                        if (topicNode.Nodes.ContainsKey(SubscriptionEntities))
                        {
                            var subscriptionsNode = topicNode.Nodes[SubscriptionEntities];
                            if (subscriptionsNode.Nodes.ContainsKey(wrapper.SubscriptionDescription.Name))
                            {
                                var subscriptionNode = subscriptionsNode.Nodes[wrapper.SubscriptionDescription.Name];
                                TreeNode rulesNode;
                                if (subscriptionNode.Nodes.ContainsKey(RuleEntities))
                                {
                                    rulesNode = subscriptionNode.Nodes[RuleEntities];
                                }
                                else
                                {
                                    rulesNode = subscriptionNode.Nodes.Add(RuleEntities, RuleEntities, RuleListIconIndex, RuleListIconIndex);
                                    rulesNode.ContextMenuStrip = rulesContextMenuStrip;
                                    rulesNode.Tag = new RuleWrapper(null, wrapper.SubscriptionDescription);
                                }
                                var ruleNode = rulesNode.Nodes.Add(wrapper.RuleDescription.Name, wrapper.RuleDescription.Name, RuleIconIndex, RuleIconIndex);
                                ruleNode.ContextMenuStrip = ruleContextMenuStrip;
                                ruleNode.Tag = wrapper;
                                rulesNode.Expand();
                                panelMain.HeaderText = string.Format(ViewRuleFormat, wrapper.RuleDescription.Name);
                                if (!importing)
                                {
                                    serviceBusTreeView.SelectedNode = rulesNode.Nodes[wrapper.RuleDescription.Name];
                                    serviceBusTreeView.SelectedNode.EnsureVisible();
                                }
                            }
                        }
                    }
                }
                // ConsumerGroupDescription Entity
                if (args.EntityType == EntityType.ConsumerGroup)
                {
                    var consumerGroupDescription = args.EntityInstance as ConsumerGroupDescription;
                    if (consumerGroupDescription == null)
                    {
                        return;
                    }
                    var eventHubListNode = FindNode(Constants.EventHubEntities, rootNode);
                    var eventHubNode = FindNode(consumerGroupDescription.EventHubPath, eventHubListNode);
                    if (eventHubNode != null)
                    {
                        TreeNode consumerGroupsNode;

                        if (eventHubNode.Nodes.ContainsKey(ConsumerGroupEntities))
                        {
                            consumerGroupsNode = eventHubNode.Nodes[ConsumerGroupEntities];
                        }
                        else
                        {
                            consumerGroupsNode = eventHubNode.Nodes.Add(ConsumerGroupEntities, ConsumerGroupEntities, ConsumerGroupListIconIndex, ConsumerGroupListIconIndex);
                            consumerGroupsNode.ContextMenuStrip = consumerGroupsContextMenuStrip;
                            consumerGroupsNode.Tag = eventHubNode.Tag;
                        }
                        var eventHubDescription = eventHubNode.Tag as EventHubDescription;
                        if (eventHubDescription == null)
                        {
                            return;
                        }

                        var partitions = GetPartitionsFromDefaultConsumerGroup(eventHubNode) ??
                                         GetPartitionsFromPartitionIds(eventHubDescription);
                        var partitionDescriptions = partitions as IList<PartitionDescription> ?? partitions.ToList();
                        var consumerGroupNode = CreateEventHubConsumerGroupNode(eventHubDescription, consumerGroupDescription, partitionDescriptions, consumerGroupsNode);
                        if (consumerGroupNode == null)
                        {
                            return;
                        }
                        consumerGroupNode.ContextMenuStrip = consumerGroupContextMenuStrip;
                        consumerGroupNode.Tag = consumerGroupDescription;
                        consumerGroupsNode.Expand();
                        panelMain.HeaderText = string.Format(ViewConsumerGroupFormat, consumerGroupDescription.Name);
                        if (!importing)
                        {
                            serviceBusTreeView.SelectedNode = consumerGroupsNode.Nodes[consumerGroupDescription.Name];
                            serviceBusTreeView.SelectedNode.EnsureVisible();
                            HandleNodeMouseClick(serviceBusTreeView.SelectedNode);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                InvalidateTreeViewFilter();
                serviceBusTreeView.ResumeDrawing();
                serviceBusTreeView.ResumeLayout();
            }
        }

        private IEnumerable<PartitionDescription> GetPartitionsFromDefaultConsumerGroup(TreeNode eventHubNode)
        {
            var consumerGroupsNode = FindNode(ConsumerGroupEntities, eventHubNode);
            if (consumerGroupsNode == null)
            {
                return null;
            }
            var defaultConsumerGroupNode = consumerGroupsNode.Nodes[DefaultConsumerGroupName];
            if (defaultConsumerGroupNode == null)
            {
                return null;
            }
            var partitionsNode = defaultConsumerGroupNode.Nodes[PartitionEntities];
            if (partitionsNode == null)
            {
                return null;
            }
            return partitionsNode.Nodes.Cast<TreeNode>().Select(n => n.Tag as PartitionDescription);
        }

        private IEnumerable<PartitionDescription> GetPartitionsFromConsumerGroup(TreeNode consumerGroupNode)
        {
            if (consumerGroupNode == null)
            {
                return null;
            }
            var partitionsNode = consumerGroupNode.Nodes[PartitionEntities];
            if (partitionsNode == null)
            {
                return null;
            }
            return partitionsNode.Nodes.Cast<TreeNode>().Select(n => n.Tag as PartitionDescription);
        }

        private IEnumerable<PartitionDescription> GetPartitionsFromPartitionIds(EventHubDescription eventHubDescription)
        {
            if (eventHubDescription == null)
            {
                yield break;
            }
            foreach (var partitionId in eventHubDescription.PartitionIds)
            {
                yield return new PartitionDescription(eventHubDescription.Path, partitionId);
            }
        }











        private void serviceBusTreeView_NodeMouseClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            if (serviceBusTreeView.SelectedNode != e.Node)
            {
                serviceBusTreeView.SelectedNode = e.Node;
                serviceBusTreeView.SelectedNode.EnsureVisible();
                HandleNodeMouseClick(e.Node);
                mainTabControl.SelectedTab = tabPageExplorer;
            }
        }

        private async void refreshEntityMenuItem_Click(object sender, EventArgs e)
        {
            Cursor.Current = Cursors.WaitCursor;
            await ShowEntities(EntityType.All);
            Cursor.Current = Cursors.Default;
        }

        private void expandEntity_Click(object sender, EventArgs e)
        {
            if (serviceBusTreeView.SelectedNode != null)
            {
                serviceBusTreeView.SelectedNode.ExpandAll();
                serviceBusTreeView.SelectedNode.EnsureVisible();
            }
        }

        private void collapseEntity_Click(object sender, EventArgs e)
        {
            if (serviceBusTreeView.SelectedNode != null)
            {
                serviceBusTreeView.SelectedNode.Collapse(false);
                serviceBusTreeView.SelectedNode.EnsureVisible();
            }
        }

        private void exportEntity_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusHelper == null)
                {
                    return;
                }
                Cursor.Current = Cursors.WaitCursor;
                var queueListNode = FindNode(Constants.QueueEntities, rootNode);
                var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                var relayListNode = FindNode(Constants.RelayEntities, rootNode);
                var eventHubListNode = FindNode(Constants.EventHubEntities, rootNode);
                var notificationHubListNode = FindNode(Constants.NotificationHubEntities, rootNode);

                // Root
                if (serviceBusTreeView.SelectedNode == rootNode)
                {
                    var queueList = new List<IExtensibleDataObject>();
                    var topicList = new List<IExtensibleDataObject>();
                    var relayList = new List<IExtensibleDataObject>();
                    var eventHubList = new List<IExtensibleDataObject>();
                    var notificationHubList = new List<IExtensibleDataObject>();

                    GetQueueList(queueList, queueListNode);
                    GetTopicList(topicList, topicListNode);
                    GetRelayList(relayList, relayListNode);
                    GetEventHubList(eventHubList, eventHubListNode);
                    GetNotificationHubList(notificationHubList, notificationHubListNode);
                    queueList.AddRange(topicList);
                    queueList.AddRange(relayList);
                    queueList.AddRange(eventHubList);
                    queueList.AddRange(notificationHubList);
                    ExportEntities(queueList, AllEntities, null);
                    return;
                }
                // Queues
                if (serviceBusTreeView.SelectedNode == queueListNode)
                {
                    var queueList = new List<IExtensibleDataObject>();
                    GetQueueList(queueList, queueListNode);
                    ExportEntities(queueList, Constants.QueueEntities, null);
                    return;
                }
                // Topics
                if (serviceBusTreeView.SelectedNode == topicListNode)
                {
                    var topicList = new List<IExtensibleDataObject>();
                    GetTopicList(topicList, topicListNode);
                    ExportEntities(topicList, Constants.TopicEntities, null);
                    return;
                }
                // Relays
                if (serviceBusTreeView.SelectedNode == relayListNode)
                {
                    var relayList = new List<IExtensibleDataObject>();
                    GetRelayList(relayList, relayListNode);
                    ExportEntities(relayList, Constants.RelayEntities, null);
                    return;
                }
                // EventHubs
                if (serviceBusTreeView.SelectedNode == eventHubListNode)
                {
                    var eventHubList = new List<IExtensibleDataObject>();
                    GetEventHubList(eventHubList, eventHubListNode);
                    ExportEntities(eventHubList, Constants.EventHubEntities, null);
                    return;
                }
                // NotificationHubs
                if (serviceBusTreeView.SelectedNode == notificationHubListNode)
                {
                    var notificationHubList = new List<IExtensibleDataObject>();
                    GetNotificationHubList(notificationHubList, notificationHubListNode);
                    ExportEntities(notificationHubList, Constants.NotificationHubEntities, null);
                    return;
                }
                // Check that serviceBusTreeView.SelectedNode.Tag is not null
                if (serviceBusTreeView.SelectedNode.Tag == null)
                {
                    return;
                }
                // Url Segment Node
                if (serviceBusTreeView.SelectedNode.Tag is UrlSegmentWrapper urlSegmentWrapper)
                {
                    if (urlSegmentWrapper.EntityType == EntityType.Queue)
                    {
                        var queueList = new List<IExtensibleDataObject>();
                        GetQueueList(queueList, serviceBusTreeView.SelectedNode);
                        ExportEntities(queueList,
                                       FormatAbsolutePathForExport(urlSegmentWrapper.Uri),
                                       Constants.QueueEntities);
                    }
                    else if (urlSegmentWrapper.EntityType == EntityType.Topic)
                    {
                        var topicList = new List<IExtensibleDataObject>();
                        GetTopicList(topicList, serviceBusTreeView.SelectedNode);
                        ExportEntities(topicList,
                                       FormatAbsolutePathForExport(urlSegmentWrapper.Uri),
                                       Constants.TopicEntities);
                    }
                    else
                    {
                        var relayList = new List<IExtensibleDataObject>();
                        GetRelayList(relayList, serviceBusTreeView.SelectedNode);
                        ExportEntities(relayList,
                                       FormatAbsolutePathForExport(urlSegmentWrapper.Uri),
                                       Constants.RelayEntities);
                    }
                    return;
                }

                // Queue Node
                if (serviceBusTreeView.SelectedNode.Tag is QueueDescription queueDescription)
                {
                    ExportEntities(new List<IExtensibleDataObject> { queueDescription },
                                   queueDescription.Path,
                                   QueueEntity);
                    return;
                }

                // Topic Node
                if (serviceBusTreeView.SelectedNode.Tag is TopicDescription topicDescription)
                {
                    ExportEntities(new List<IExtensibleDataObject> { topicDescription },
                                   topicDescription.Path,
                                   TopicEntity);
                }

                // Relay Node
                if (serviceBusTreeView.SelectedNode.Tag is RelayDescription relayDescription)
                {
                    ExportEntities(new List<IExtensibleDataObject> { relayDescription },
                                   relayDescription.Path,
                                   RelayEntity);
                    return;
                }

                // EventHub Node
                if (serviceBusTreeView.SelectedNode.Tag is EventHubDescription eventHubDescription)
                {
                    ExportEntities(new List<IExtensibleDataObject> { eventHubDescription },
                                   eventHubDescription.Path,
                                   EventHubEntity);
                }

                // NotificationHub Node
                if (serviceBusTreeView.SelectedNode.Tag is NotificationHubDescription notificationHubDescription)
                {
                    ExportEntities(new List<IExtensibleDataObject> { notificationHubDescription },
                                   notificationHubDescription.Path,
                                   NotificationHubEntity);
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }
        }

        private void importEntity_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusHelper == null)
                {
                    return;
                }
                Cursor.Current = Cursors.WaitCursor;
                var xml = LoadEntityFromFile(out string fileName);
                if (xml == null)
                {
                    return;
                }
                importing = true;
                serviceBusHelper.ImportEntities(xml);
                WriteToLog(string.Format(EntitiesImported, fileName));
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                importing = false;
                Cursor.Current = Cursors.Default;
            }
        }

        internal void UpdateRenameAvailability()
        {
            var supported = serviceBusHelper?.ManagementClient == null;
            renameQueueMenuItem.Enabled = supported;
            renameTopicMenuItem.Enabled = supported;
        }

        private void renameEntity_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusHelper == null || serviceBusHelper.ManagementClient != null)
                {
                    return;
                }

                Cursor.Current = Cursors.WaitCursor;

                // Queue Node
                if (serviceBusTreeView.SelectedNode.Tag is QueueDescription queueDescription)
                {
                    using (var parameterForm = new ParameterForm($"Enter a new name for the {queueDescription.Path} queue.",
                            new List<string> { "Name" },
                            new List<string> { queueDescription.Path },
                            new List<bool> { false }))
                    {
                        if (parameterForm.ShowDialog() != DialogResult.OK)
                        {
                            return;
                        }
                        serviceBusHelper.RenameQueue(queueDescription.Path, parameterForm.ParameterValues[0]);
                        return;
                    }
                }

                // Topic Node
                if (serviceBusTreeView.SelectedNode.Tag is TopicDescription topicDescription)
                {
                    using (var parameterForm = new ParameterForm($"Enter a new name for the {topicDescription.Path} topic.",
                            new List<string> { "Name" },
                            new List<string> { topicDescription.Path },
                            new List<bool> { false }))
                    {
                        if (parameterForm.ShowDialog() != DialogResult.OK)
                        {
                            return;
                        }
                        serviceBusHelper.RenameTopic(topicDescription.Path, parameterForm.ParameterValues[0]);
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }
        }

        // ReSharper disable once FunctionComplexityOverflow
        private async void refreshEntity_Click(object sender, EventArgs e)
        {
            await RefreshSelectedEntity();
        }

        private void RefreshIndividualSubscription(SubscriptionDescription subscriptionDescription, TreeNode subscriptionNode)
        {
            var rules = serviceBusHelper.GetRules(subscriptionDescription);
            var ruleDescriptions = rules as RuleDescription[] ?? rules.ToArray();
            if (!ruleDescriptions.Any())
            {
                subscriptionNode.Nodes.Clear();
                return;
            }
            var subscriptionNodeWasExpanded = subscriptionNode.IsExpanded;
            var rulesNodeWasExpanded = subscriptionNode.Nodes.Count > 0 && subscriptionNode.Nodes[0].IsExpanded;
            subscriptionNode.Nodes.Clear();
            var rulesNode = subscriptionNode.Nodes.Add(RuleEntities, RuleEntities, RuleListIconIndex, RuleListIconIndex);
            rulesNode.ContextMenuStrip = rulesContextMenuStrip;
            rulesNode.Tag = new RuleWrapper(null, subscriptionDescription);
            foreach (var rule in ruleDescriptions)
            {
                var ruleNode = rulesNode.Nodes.Add(rule.Name, rule.Name, RuleIconIndex, RuleIconIndex);
                ruleNode.ContextMenuStrip = ruleContextMenuStrip;
                ruleNode.Tag = new RuleWrapper(rule, subscriptionDescription);
                WriteToLog(string.Format(CultureInfo.CurrentCulture, RuleRetrievedFormat, rule.Name, subscriptionDescription.Name, subscriptionDescription.TopicPath), false);
            }
            if (rulesNodeWasExpanded)
                rulesNode.Expand();
            if (subscriptionNodeWasExpanded)
                subscriptionNode.Expand();
        }

        private void RefreshIndividualTopic(TreeNode selectedNode)
        {
            var wasTopicNodeExpanded = selectedNode.IsExpanded;
            var wasSubscriptionsNodeExpanded = false;

            var topicDescription = selectedNode.Tag as TopicDescription;

            var subscriptions = serviceBusHelper.GetSubscriptions(topicDescription, null);
            var subscriptionDescriptions = subscriptions as IList<SubscriptionDescription> ?? subscriptions.ToList();

            if (!subscriptionDescriptions.Any())
            {
                selectedNode.Nodes.Clear();
                return;
            }

            //record the original subscriptions node is expanded
            var originalSubscriptionsNode = selectedNode.Nodes.Find(SubscriptionEntities, false).FirstOrDefault();
            if (originalSubscriptionsNode != null)
            {
                wasSubscriptionsNodeExpanded = originalSubscriptionsNode.IsExpanded;
            }

            selectedNode.Nodes.Clear();
            var subscriptionsNode = selectedNode.Nodes.Add(SubscriptionEntities, SubscriptionEntities, SubscriptionListIconIndex, SubscriptionListIconIndex);
            subscriptionsNode.Text = string.IsNullOrWhiteSpace(FilterExpressionHelper.SubscriptionFilterExpression) ? SubscriptionEntities : FilteredSubscriptionEntities;
            subscriptionsNode.ContextMenuStrip = subscriptionsContextMenuStrip;
            subscriptionsNode.Tag = new SubscriptionWrapper(null, topicDescription, FilterExpressionHelper.SubscriptionFilterExpression);
            foreach (var subscriptionDescription in subscriptionDescriptions)
            {
                var subscriptionNode = subscriptionsNode.Nodes.Add(subscriptionDescription.Name,
                                                                   GetNameAndMessageCountText(subscriptionDescription.Name, subscriptionDescription.MessageCountDetails),
                                                                   subscriptionDescription.Status == EntityStatus.Active ? SubscriptionIconIndex : GreySubscriptionIconIndex,
                                                                   subscriptionDescription.Status == EntityStatus.Active ? SubscriptionIconIndex : GreySubscriptionIconIndex);
                subscriptionNode.ContextMenuStrip = subscriptionContextMenuStrip;
                subscriptionNode.Tag = new SubscriptionWrapper(subscriptionDescription, topicDescription);
                if (topicDescription != null)
                {
                    WriteToLog(string.Format(CultureInfo.CurrentCulture, SubscriptionRetrievedFormat, subscriptionDescription.Name, topicDescription.Path), false);
                }

                RefreshIndividualSubscription(subscriptionDescription, subscriptionNode);
            }

            if (wasTopicNodeExpanded)
                selectedNode.Expand();
            if (wasSubscriptionsNodeExpanded == true)
            {
                subscriptionsNode.Expand();
            }
        }

        private void createEntity_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode != null)
                {
                    // Queues Node (Create New QueueDescription)
                    if (serviceBusTreeView.SelectedNode.Name == Constants.QueueEntities)
                    {
                        panelMain.HeaderText = CreateQueue;
                        ShowQueue(null, null);
                        return;
                    }
                    // Topics Node (Create New TopicDescription)
                    if (serviceBusTreeView.SelectedNode.Name == Constants.TopicEntities)
                    {
                        panelMain.HeaderText = CreateTopic;

                        // Event Grid Topics Node
                        if (serviceBusTreeView.SelectedNode.Tag is NamespaceTopic)
                        {
                            CreateEventGridTopic();
                        }
                        else
                        {
                            ShowTopic(null, null);
                        }
                        return;
                    }
                    // Relays Node (Create New RelayDescription)
                    if (serviceBusTreeView.SelectedNode.Name == Constants.RelayEntities)
                    {
                        panelMain.HeaderText = CreateRelay;
                        ShowRelay(null, null);
                        return;
                    }
                    // EventHubs Node (Create New EventHubDescription)
                    if (serviceBusTreeView.SelectedNode.Name == Constants.EventHubEntities)
                    {
                        panelMain.HeaderText = CreateEventHub;
                        ShowEventHub(null);
                        return;
                    }
                    // ConsumerGroup Node (Create New ConsumerGroupDescription)
                    if (serviceBusTreeView.SelectedNode.Text == ConsumerGroupEntities)
                    {
                        var parent = serviceBusTreeView.SelectedNode.Parent;
                        if (parent?.Tag is EventHubDescription eventHubDescription)
                        {
                            panelMain.HeaderText = CreateConsumerGroup;
                            ShowConsumerGroup(null, eventHubDescription.Path);
                        }
                        return;
                    }

                    // NotificationHubs Node (Create New NotificationHubDescription)
                    if (serviceBusTreeView.SelectedNode.Text == Constants.NotificationHubEntities)
                    {
                        panelMain.HeaderText = CreateNotificationHub;
                        ShowNotificationHub(null);
                        return;
                    }
                    if (serviceBusTreeView.SelectedNode.Tag != null)
                    {
                        // UrlSegment Node
                        if (serviceBusTreeView.SelectedNode.Tag is UrlSegmentWrapper urlSegmentWrapper)
                        {
                            if (urlSegmentWrapper.EntityType == EntityType.Queue)
                            {
                                panelMain.HeaderText = CreateQueue;
                                ShowQueue(null, FormatAbsolutePathForEdit(urlSegmentWrapper.Uri));
                            }
                            else if (urlSegmentWrapper.EntityType == EntityType.Topic)
                            {
                                panelMain.HeaderText = CreateTopic;
                                ShowTopic(null, FormatAbsolutePathForEdit(urlSegmentWrapper.Uri));
                            }
                            else
                            {
                                panelMain.HeaderText = CreateRelay;
                                ShowRelay(null, FormatAbsolutePathForEdit(urlSegmentWrapper.Uri));
                            }
                            return;
                        }

                        // TopicDescription Node (Create New SubscriptionDescription)
                        if (serviceBusTreeView.SelectedNode.Tag is TopicDescription)
                        {
                            panelMain.HeaderText = CreateSubscription;
                            ShowSubscription(new SubscriptionWrapper(null, serviceBusTreeView.SelectedNode.Tag as TopicDescription));
                            return;
                        }

                        // EventHub Node (Create New ConsumerGroupDescription)
                        if (serviceBusTreeView.SelectedNode.Tag is EventHubDescription)
                        {
                            panelMain.HeaderText = CreateConsumerGroup;
                            ShowConsumerGroup(null, (serviceBusTreeView.SelectedNode.Tag as EventHubDescription).Path);
                            return;
                        }

                        // Subscriptions Node (Create New SubscriptionDescription)
                        if (serviceBusTreeView.SelectedNode.Text == SubscriptionEntities ||
                            serviceBusTreeView.SelectedNode.Text == FilteredSubscriptionEntities)
                        {
                            panelMain.HeaderText = CreateSubscription;

                            if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper subscriptionNewWrapper)
                            {
                                ShowSubscription(new SubscriptionWrapper(null, subscriptionNewWrapper.TopicDescription));
                            }
                            else if (serviceBusTreeView.SelectedNode.Tag is EventGridSubscriptionWrapper subscriptionWrapper)
                            {
                                // Event Grid Subscriptions Node
                                CreateEventGridSubscription(subscriptionWrapper);
                            }

                            return;
                        }

                        // SubscriptionDescription Node (Create New RuleDescription)
                        if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper subscriptionRuleWrapper)
                        {
                            panelMain.HeaderText = AddRule;
                            ShowRule(new RuleWrapper(null, subscriptionRuleWrapper.SubscriptionDescription), !serviceBusTreeView.SelectedNode.Nodes.ContainsKey(RuleEntities));
                            return;
                        }

                        // Rules Node (Create New RuleDescription)
                        if (serviceBusTreeView.SelectedNode.Text == RuleEntities)
                        {
                            panelMain.HeaderText = AddRule;
                            if (serviceBusTreeView.SelectedNode.Tag is RuleWrapper ruleWrapper)
                            {
                                ShowRule(new RuleWrapper(null, ruleWrapper.SubscriptionDescription), false);
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void CreateEventGridTopic()
        {
            try
            {
                using (var createTopicForm = new CreateEventGridTopicForm(WriteToLog))
                {
                    if (createTopicForm.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    var library = eventGridLibrary;
                    await library.CreateTopicAsync(ResourceGroupName, NamespaceName, createTopicForm.TopicName);
                    if (eventGridLibrary != library)
                    {
                        return;
                    }

                    WriteToLog(string.Format(CultureInfo.CurrentCulture, TopicCreatedFormat, createTopicForm.TopicName));

                    await ShowEventGridEntities();
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void CreateEventGridSubscription(EventGridSubscriptionWrapper subscription)
        {
            try
            {
                using (var createSubscriptionForm = new CreateEventGridSubscriptionForm(WriteToLog))
                {
                    if (createSubscriptionForm.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    var library = eventGridLibrary;
                    await library.CreateSubscriptionAsync(
                        ResourceGroupName,
                        NamespaceName,
                        subscription.TopicDescription.Data.Name,
                        createSubscriptionForm.SubscriptionName,
                        EventGridSubscriptionDeliveryMode,
                        createSubscriptionForm.filterList,
                        createSubscriptionForm.eventTypesList);

                    if (eventGridLibrary == library)
                    {
                        WriteToLog(string.Format(CultureInfo.CurrentCulture, SubscriptionCreatedFormat, createSubscriptionForm.SubscriptionName));
                        await RefreshEventGridEventSubscriptionsAsync(subscription.TopicDescription.Data.Name);
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void serviceBusTreeView_KeyDown(object sender, KeyEventArgs keyEventArgs)
        {
            if (keyEventArgs.Modifiers == (Keys.Alt | Keys.Control) && keyEventArgs.KeyCode == Keys.Delete) // ignore three-finger salute
            {
                return;
            }

            switch (keyEventArgs.KeyCode)
            {
                case Keys.Delete: // purge entity
                    if (keyEventArgs.Modifiers == Keys.Shift)
                    {
                        receiveMessages_Click(sender, keyEventArgs);
                    }
                    else // delete entity
                    {
                        deleteEntity_Click(sender, keyEventArgs);
                    }
                    break;

                case Keys.Enter: // select entity
                    HandleNodeMouseClick(serviceBusTreeView.SelectedNode);
                    break;
            }
        }

        private async void deleteEntity_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor.Current = Cursors.WaitCursor;
                if (serviceBusTreeView.SelectedNode != null)
                {
                    var queueListNode = FindNode(Constants.QueueEntities, rootNode);
                    var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                    var relayServiceListNode = FindNode(Constants.RelayEntities, rootNode);
                    var eventHubListNode = FindNode(Constants.EventHubEntities, rootNode);
                    var notificationHubListNode = FindNode(Constants.NotificationHubEntities, rootNode);

                    string serviceBusNamespaceLocalName = GetServiceBusNamespaceLocalName(rootNode.Text);

                    var configuration = TwoFilesConfiguration.Create(configFileUse, WriteToLog);

                    bool disableAccidentalDeletionPrevention = configuration.GetBoolValue(
                                                            ConfigurationParameters.DisableAccidentalDeletionPrevention,
                                                            defaultValue: false);

                    // Root Node
                    if (serviceBusTreeView.SelectedNode == rootNode)
                    {
                        using (var deleteForm = new DeleteForm(DeleteAllEntities))
                        {
                            deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "Everything in " + serviceBusNamespaceLocalName);

                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                var queueList = new List<string>();
                                var topicList = new List<string>();
                                GetQueueList(queueList, queueListNode);
                                GetTopicList(topicList, topicListNode);
                                await serviceBusHelper.DeleteQueues(queueList);
                                await serviceBusHelper.DeleteTopics(topicList);
                                await ShowEntities(EntityType.All);
                            }
                        }
                        return;
                    }

                    // Queues Node
                    if (serviceBusTreeView.SelectedNode == queueListNode)
                    {
                        using (var deleteForm = new DeleteForm(DeleteAllQueues))
                        {
                            deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "All queues in " + serviceBusNamespaceLocalName);

                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                var queueList = new List<string>();
                                GetQueueList(queueList, queueListNode);
                                await serviceBusHelper.DeleteQueues(queueList);
                                await ShowEntities(EntityType.Queue);
                            }
                        }
                        return;
                    }

                    // Topics Node
                    if (serviceBusTreeView.SelectedNode == topicListNode)
                    {
                        using (var deleteForm = new DeleteForm(DeleteAllTopics))
                        {
                            deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "All topics in " + serviceBusNamespaceLocalName);

                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                var topicList = new List<string>();
                                GetTopicList(topicList, topicListNode);
                                await serviceBusHelper.DeleteTopics(topicList);
                                await ShowEntities(EntityType.Topic);
                            }
                        }
                        return;
                    }

                    // Relays Node
                    if (serviceBusTreeView.SelectedNode == relayServiceListNode)
                    {
                        using (var deleteForm = new DeleteForm(DeleteAllRelays))
                        {
                            deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "All relays in " + serviceBusNamespaceLocalName);

                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                var relayServiceList = new List<string>();
                                GetRelayList(relayServiceList, relayServiceListNode);
                                await serviceBusHelper.DeleteRelays(relayServiceList);
                                await ShowEntities(EntityType.Relay);
                            }
                        }
                        return;
                    }

                    // EventHubs Node
                    if (serviceBusTreeView.SelectedNode == eventHubListNode)
                    {
                        using (var deleteForm = new DeleteForm(DeleteAllEventHubs))
                        {
                            deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "All event hubs in " + serviceBusNamespaceLocalName);

                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                var eventHubList = new List<string>();
                                GetEventHubList(eventHubList, eventHubListNode);
                                serviceBusHelper.DeleteEventHubs(eventHubList);
                                await ShowEntities(EntityType.EventHub);
                            }
                        }
                        return;
                    }

                    // ConsumerGroups Node
                    if (serviceBusTreeView.SelectedNode.Text == ConsumerGroupEntities)
                    {
                        var parent = serviceBusTreeView.SelectedNode.Parent;
                        if (parent?.Tag is EventHubDescription eventHubConsumerDescription)
                        {
                            using (var deleteForm = new DeleteForm(string.Format(DeleteAllConsumerGroups, eventHubConsumerDescription.Path)))
                            {
                                deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "All consumer groups in " + serviceBusNamespaceLocalName);

                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    var notificationHubList = new List<string>();
                                    GetConsumerGroupList(notificationHubList, serviceBusTreeView.SelectedNode);
                                    notificationHubList.Remove(DefaultConsumerGroupName);
                                    serviceBusHelper.DeleteConsumerGroups(eventHubConsumerDescription.Path, notificationHubList);
                                    await RefreshSelectedEntity();
                                }
                            }
                        }
                        return;
                    }

                    // NotificationHubs Node
                    if (serviceBusTreeView.SelectedNode == notificationHubListNode)
                    {
                        using (var deleteForm = new DeleteForm(DeleteAllNotificationHubs))
                        {
                            deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "All notification hubs in " + serviceBusNamespaceLocalName);

                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                var notificationHubList = new List<string>();
                                GetNotificationHubList(notificationHubList, notificationHubListNode);
                                await serviceBusHelper.DeleteNotificationHubs(notificationHubList);
                                await ShowEntities(EntityType.NotificationHub);
                            }
                        }
                        return;
                    }
                    // Check that serviceBusTreeView.SelectedNode.Tag is not null
                    if (serviceBusTreeView.SelectedNode.Tag == null)
                    {
                        return;
                    }

                    // Url Segment Node
                    if (serviceBusTreeView.SelectedNode.Tag is UrlSegmentWrapper urlSegmentWrapper)
                    {
                        if (urlSegmentWrapper.EntityType == EntityType.Queue)
                        {
                            using (var deleteForm = new DeleteForm(string.Format(DeleteAllQueuesInPath, FormatAbsolutePathForEdit(urlSegmentWrapper.Uri))))
                            {
                                deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "Queues in subpath of " + serviceBusNamespaceLocalName);

                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    var queueList = new List<string>();
                                    GetQueueList(queueList, serviceBusTreeView.SelectedNode);
                                    await serviceBusHelper.DeleteQueues(queueList);
                                }
                            }
                        }
                        else if (urlSegmentWrapper.EntityType == EntityType.Topic)
                        {
                            using (var deleteForm = new DeleteForm(string.Format(DeleteAllTopicsInPath, FormatAbsolutePathForEdit(urlSegmentWrapper.Uri))))
                            {
                                deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "Topics in subpath of " + serviceBusNamespaceLocalName);

                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    var topicList = new List<string>();
                                    GetTopicList(topicList, serviceBusTreeView.SelectedNode);
                                    await serviceBusHelper.DeleteTopics(topicList);
                                }
                            }
                        }
                        else
                        {
                            using (var deleteForm = new DeleteForm(string.Format(DeleteAllRelaysInPath, FormatAbsolutePathForEdit(urlSegmentWrapper.Uri))))
                            {
                                deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "Relays in subpath of " + serviceBusNamespaceLocalName);

                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    var relayServiceList = new List<string>();
                                    GetRelayList(relayServiceList, serviceBusTreeView.SelectedNode);
                                    await serviceBusHelper.DeleteRelays(relayServiceList);
                                }
                            }
                        }
                        return;
                    }

                    // Queue Node
                    if (serviceBusTreeView.SelectedNode.Tag is QueueDescription queueDescription)
                    {
                        using (var deleteForm = new DeleteForm(queueDescription.Path, QueueEntity.ToLower()))
                        {
                            if (!disableAccidentalDeletionPrevention)
                            {
                                deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, $"Delete {queueDescription.Path} {QueueEntity.ToLower()}");
                            }

                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                await serviceBusHelper.DeleteQueue(queueDescription);
                            }
                        }
                        return;
                    }

                    // Subscriptions Node
                    if (sender == deleteTopicSubscriptionsMenuItem)
                    {
                        if (serviceBusTreeView.SelectedNode.Nodes.Count == 0)
                        {
                            return;
                        }
                        var subscriptionsNode = serviceBusTreeView.SelectedNode.Nodes[0];
                        var subscriptionDescriptions = subscriptionsNode.
                                                            Nodes.
                                                            Cast<TreeNode>().
                                                            Select(n => ((SubscriptionWrapper)n.Tag).SubscriptionDescription).
                                                            ToList();
                        if (subscriptionDescriptions.Count > 0)
                        {
                            using (var deleteForm = new DeleteForm(DeleteAllSubscriptions))
                            {
                                if (!disableAccidentalDeletionPrevention)
                                {
                                    deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, $"Delete {subscriptionDescriptions.Count} subscriptions");
                                }

                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    await serviceBusHelper.DeleteSubscriptions(subscriptionDescriptions);
                                }
                            }
                        }
                        return;
                    }

                    // Topic Node
                    if (serviceBusTreeView.SelectedNode.Tag is TopicDescription topicDescription)
                    {
                        using (var deleteForm = new DeleteForm(topicDescription.Path, TopicEntity.ToLower()))
                        {
                            if (!disableAccidentalDeletionPrevention)
                            {
                                deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, $"Delete {TopicEntity.ToLower()} {topicDescription.Path}");
                            }

                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                await serviceBusHelper.DeleteTopic(topicDescription);
                            }
                        }
                        return;
                    }

                    // Event Grid Topic Node
                    if (serviceBusTreeView.SelectedNode.Tag is NamespaceTopicResource topic)
                    {
                        var library = eventGridLibrary;
                        await library.DeleteTopicAsync(ResourceGroupName, NamespaceName, topic.Data.Name);
                        if (eventGridLibrary != library)
                        {
                            return;
                        }

                        WriteToLog(string.Format(CultureInfo.CurrentCulture, TopicDeletedFormat, topic.Data.Name));

                        await ShowEventGridEntities();
                    }

                    // Relay Node
                    if (serviceBusTreeView.SelectedNode.Tag is RelayDescription relayDescription)
                    {
                        using (var deleteForm = new DeleteForm(relayDescription.Path, RelayEntity.ToLower()))
                        {
                            if (!disableAccidentalDeletionPrevention)
                            {
                                deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, $"Delete {RelayEntity.ToLower()} {relayDescription.Path}");
                            }

                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                await serviceBusHelper.DeleteRelay(relayDescription.Path);
                            }
                        }
                        return;
                    }

                    // EventHub Node: Delete Consumer Groups
                    if (sender == deleteConsumerGroupsMenuItem)
                    {
                        if (serviceBusTreeView.SelectedNode.Nodes.Count == 0)
                        {
                            return;
                        }

                        if (serviceBusTreeView.SelectedNode.Tag is EventHubDescription eventHubDeleteDescription)
                        {
                            using (var deleteForm = new DeleteForm(string.Format(DeleteAllConsumerGroups, eventHubDeleteDescription.Path)))
                            {
                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    var consumerGroups = new List<string>();
                                    GetConsumerGroupList(consumerGroups, serviceBusTreeView.SelectedNode);
                                    consumerGroups.Remove(DefaultConsumerGroupName);
                                    serviceBusHelper.DeleteConsumerGroups(eventHubDeleteDescription.Path, consumerGroups);
                                    await RefreshSelectedEntity();
                                }
                            }
                        }
                        return;
                    }

                    // EventHub Node
                    if (serviceBusTreeView.SelectedNode.Tag is EventHubDescription eventHubDescription)
                    {
                        using (var deleteForm = new DeleteForm(eventHubDescription.Path, EventHubEntity.ToLower()))
                        {
                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                serviceBusHelper.DeleteEventHub(eventHubDescription);
                            }
                        }
                        return;
                    }

                    // ConsumerGroup Node
                    if (serviceBusTreeView.SelectedNode.Tag is ConsumerGroupDescription consumerGroupDescription)
                    {
                        using (var deleteForm = new DeleteForm(consumerGroupDescription.Name, ConsumerGroupEntity.ToLower()))
                        {
                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                serviceBusHelper.DeleteConsumerGroup(consumerGroupDescription);
                            }
                        }
                        return;
                    }

                    // NotificationHub Node
                    if (serviceBusTreeView.SelectedNode.Tag is NotificationHubDescription notificationHubDescription)
                    {
                        using (var deleteForm = new DeleteForm(notificationHubDescription.Path, NotificationHubEntity.ToLower()))
                        {
                            if (deleteForm.ShowDialog() == DialogResult.OK)
                            {
                                await serviceBusHelper.DeleteNotificationHub(notificationHubDescription);
                            }
                        }
                        return;
                    }

                    // Subscriptions Node
                    if (serviceBusTreeView.SelectedNode.Text == SubscriptionEntities ||
                        serviceBusTreeView.SelectedNode.Text == FilteredSubscriptionEntities)
                    {
                        var subscriptionDescriptions = serviceBusTreeView.SelectedNode.
                                                            Nodes.
                                                            Cast<TreeNode>().
                                                            Select(n => ((SubscriptionWrapper)n.Tag).SubscriptionDescription).
                                                            ToList();
                        if (subscriptionDescriptions.Count > 0)
                        {
                            using (var deleteForm = new DeleteForm(DeleteAllSubscriptions))
                            {
                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    if (!disableAccidentalDeletionPrevention)
                                    {
                                        deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, $"Delete {subscriptionDescriptions.Count()} subscriptions");
                                    }

                                    await serviceBusHelper.DeleteSubscriptions(subscriptionDescriptions);
                                }
                            }
                        }
                        return;
                    }

                    // Subscription Node
                    if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper subscriptionWrapper)
                    {
                        if (subscriptionWrapper.TopicDescription != null &&
                            subscriptionWrapper.SubscriptionDescription != null)
                        {
                            using (var deleteForm = new DeleteForm(subscriptionWrapper.SubscriptionDescription.Name, SubscriptionEntity.ToLower()))
                            {
                                if (!disableAccidentalDeletionPrevention)
                                {
                                    deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, $"Delete {SubscriptionEntity.ToLower()} {subscriptionWrapper.SubscriptionDescription.Name}");
                                }

                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    await serviceBusHelper.DeleteSubscription(subscriptionWrapper.SubscriptionDescription);
                                }
                            }
                        }
                        return;
                    }

                    // Event Grid Subscription Node
                    if (serviceBusTreeView.SelectedNode.Tag is EventGridSubscriptionWrapper subscription)
                    {
                        var library = eventGridLibrary;
                        await library.DeleteSubscriptionAsync(
                            ResourceGroupName,
                            NamespaceName,
                            subscription.TopicDescription.Data.Name,
                            subscription.SubscriptionDescription.Data.Name);

                        if (eventGridLibrary == library)
                        {
                            WriteToLog(string.Format(CultureInfo.CurrentCulture, SubscriptionDeletedFormat, subscription.SubscriptionDescription.Data.Name));
                            await RefreshEventGridEventSubscriptionsAsync(subscription.TopicDescription.Data.Name);
                        }
                        return;
                    }

                    // Rules Node
                    if (serviceBusTreeView.SelectedNode.Text == RuleEntities)
                    {
                        var ruleWrappers = serviceBusTreeView.SelectedNode.
                                                            Nodes.
                                                            Cast<TreeNode>().
                                                            Select(n => (RuleWrapper)n.Tag).
                                                            ToList();
                        if (ruleWrappers.Count > 0)
                        {
                            using (var deleteForm = new DeleteForm(DeleteAllRules))
                            {
                                deleteForm.ShowAccidentalDeletionPreventionCheck(configuration, "All rules in " + serviceBusNamespaceLocalName);

                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    serviceBusHelper.RemoveRules(ruleWrappers);
                                }
                            }
                        }
                        return;
                    }

                    // Rule Node
                    if (serviceBusTreeView.SelectedNode.Tag is RuleWrapper ruleWrapper)
                    {
                        if (ruleWrapper.SubscriptionDescription != null &&
                            ruleWrapper.RuleDescription != null)
                        {
                            using (var deleteForm = new DeleteForm(ruleWrapper.RuleDescription.Name, RuleEntity.ToLower()))
                            {
                                if (deleteForm.ShowDialog() == DialogResult.OK)
                                {
                                    serviceBusHelper.RemoveRule(ruleWrapper.SubscriptionDescription, ruleWrapper.RuleDescription);
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }
        }

        private void changeStatusQueueMenuItem_DropDownOpening(object sender, EventArgs e)
        {
            try
            {
                var tag = serviceBusTreeView.SelectedNode.Tag as QueueDescription;
                if (tag != null)
                {
                    // Put a check against the item that reflects the current status of the queue
                    var queueDescription = serviceBusHelper.GetQueue(tag.Path);
                    var status = queueDescription.Status;
                    foreach (var dropDownItem in changeStatusQueueMenuItem.DropDownItems)
                    {
                        var dropDownMenuItem = dropDownItem as ToolStripMenuItem;
                        dropDownMenuItem.Checked = (EntityStatus)dropDownMenuItem.Tag == status;
                    }
                }
                else
                {
                    throw new NotSupportedException("Not supported for entity types other than queues.");
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void changeStatusQueue_Click(object sender, ToolStripItemClickedEventArgs e)
        {
            try
            {
                Cursor.Current = Cursors.WaitCursor;
                if (serviceBusHelper != null &&
                    serviceBusTreeView.SelectedNode != null)
                {
                    if (serviceBusTreeView.SelectedNode.Tag is QueueDescription queueDescription)
                    {
                        var desiredStatus = (EntityStatus)e.ClickedItem.Tag;
                        using (var changeStatusForm = new ChangeStatusForm(queueDescription.Path, QueueEntity.ToLower(), desiredStatus))
                        {
                            if (changeStatusForm.ShowDialog() == DialogResult.OK)
                            {
                                queueDescription.Status = (EntityStatus)e.ClickedItem.Tag;
                                serviceBusHelper.ManagementClient.UpdateQueue(queueDescription);
                                await RefreshSelectedEntity();
                            }
                        }
                    }
                    else
                    {
                        throw new NotSupportedException("Not supported for entity types other than queues.");
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }
        }

        private async void changeStatusEntity_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor.Current = Cursors.WaitCursor;
                if (serviceBusHelper != null &&
                    serviceBusTreeView.SelectedNode != null)
                {
                    // Queue Node
                    if (serviceBusTreeView.SelectedNode.Tag is QueueDescription queueDescription)
                    {
                        using (var changeQueueStatusForm = new ChangeQueueStatusForm(queueDescription.Status))
                        {
                            if (changeQueueStatusForm.ShowDialog() == DialogResult.OK)
                            {
                                queueDescription.Status = changeQueueStatusForm.EntityStatus;
                                await serviceBusHelper.ManagementClient.UpdateQueueAsync(queueDescription);
                                await RefreshSelectedEntity();
                            }
                        }
                        return;
                    }
                    // Topic Node
                    if (serviceBusTreeView.SelectedNode.Tag is TopicDescription topicDescription)
                    {
                        var desiredStatus = topicDescription.Status == EntityStatus.Active
                                                          ? EntityStatus.Disabled
                                                          : EntityStatus.Active;
                        using (var changeStatusForm = new ChangeStatusForm(topicDescription.Path, TopicEntity.ToLower(), desiredStatus))
                        {
                            if (changeStatusForm.ShowDialog() == DialogResult.OK)
                            {
                                topicDescription.Status = desiredStatus;
                                await serviceBusHelper.ManagementClient.UpdateTopicAsync(topicDescription);
                                await RefreshSelectedEntity();
                                changeStatusTopicMenuItem.Text = topicDescription.Status == EntityStatus.Active
                                                                     ? DisableTopic
                                                                     : EnableTopic;
                                var item = actionsToolStripMenuItem.DropDownItems[ChangeStatusTopicMenuItem];
                                if (item != null)
                                {
                                    item.Text = changeStatusTopicMenuItem.Text;
                                }
                            }
                        }
                        return;
                    }

                    // Subscription Node
                    if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper subscriptionWrapper)
                    {
                        if (subscriptionWrapper.TopicDescription != null &&
                            subscriptionWrapper.SubscriptionDescription != null)
                        {
                            var desiredStatus = subscriptionWrapper.SubscriptionDescription.Status = subscriptionWrapper.SubscriptionDescription.Status == EntityStatus.Active
                                                                             ? EntityStatus.Disabled
                                                                             : EntityStatus.Active;
                            using (var changeStatusForm = new ChangeStatusForm(subscriptionWrapper.SubscriptionDescription.Name, SubscriptionEntity.ToLower(), desiredStatus))
                            {
                                if (changeStatusForm.ShowDialog() == DialogResult.OK)
                                {
                                    subscriptionWrapper.SubscriptionDescription.Status = desiredStatus;
                                    await serviceBusHelper.ManagementClient.UpdateSubscriptionAsync(subscriptionWrapper.SubscriptionDescription);
                                    await RefreshSelectedEntity();
                                    changeStatusSubscriptionMenuItem.Text = subscriptionWrapper.SubscriptionDescription.Status == EntityStatus.Active
                                                                         ? DisableSubscription
                                                                         : EnableSubscription;
                                    var item = actionsToolStripMenuItem.DropDownItems[ChangeStatusSubscriptionMenuItem];
                                    if (item != null)
                                    {
                                        item.Text = changeStatusSubscriptionMenuItem.Text;
                                    }
                                }
                            }
                        }
                    }

                    // Event Hub
                    if (serviceBusTreeView.SelectedNode.Tag is EventHubDescription eventHubDescription)
                    {
                        var desiredStatus = eventHubDescription.Status = eventHubDescription.Status == EntityStatus.Active
                                                          ? EntityStatus.Disabled
                                                          : EntityStatus.Active;
                        using (var changeStatusForm = new ChangeStatusForm(eventHubDescription.Path, EventHubEntity.ToLower(), desiredStatus))
                        {
                            if (changeStatusForm.ShowDialog() == DialogResult.OK)
                            {
                                eventHubDescription.Status = desiredStatus;
                                await serviceBusHelper.UpdateEventHubStatusAsync(eventHubDescription);
                                await RefreshSelectedEntity();
                                changeStatusEventHubMenuItem.Text = eventHubDescription.Status == EntityStatus.Active
                                                                     ? DisableEventHub
                                                                     : EnableEventHub;
                                var item = actionsToolStripMenuItem.DropDownItems[ChangeStatusEventHubMenuItem];
                                if (item != null)
                                {
                                    item.Text = changeStatusEventHubMenuItem.Text;
                                }
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }
        }

        private void testEntityInSDIMode_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode == null)
                {
                    return;
                }
                if (serviceBusTreeView.SelectedNode.Tag == null)
                {
                    return;
                }
                // QueueDescription Node
                if (serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                {
                    var queue = serviceBusTreeView.SelectedNode.Tag as QueueDescription;
                    panelMain.HeaderText = string.Format(TestQueueFormat, queue.Path);
                    TestQueue(queue, true);
                    return;
                }
                // TopicDescription Node
                if (serviceBusTreeView.SelectedNode.Tag is TopicDescription)
                {
                    var topic = serviceBusTreeView.SelectedNode.Tag as TopicDescription;
                    var subscriptionList = new List<SubscriptionDescription>();
                    if (serviceBusTreeView.SelectedNode.Nodes.ContainsKey(SubscriptionEntities))
                    {
                        var subscriptionsNode = serviceBusTreeView.SelectedNode.Nodes[SubscriptionEntities];
                        if (subscriptionsNode != null &&
                            subscriptionsNode.Nodes.Count > 0)
                        {
                            for (var i = 0; i < subscriptionsNode.Nodes.Count; i++)
                            {
                                var wrapper = subscriptionsNode.Nodes[i].Tag as SubscriptionWrapper;
                                if (wrapper != null &&
                                    wrapper.SubscriptionDescription != null)
                                {
                                    subscriptionList.Add(wrapper.SubscriptionDescription);
                                }
                            }
                        }
                    }

                    panelMain.HeaderText = string.Format(TestTopicFormat, topic.Path);
                    TestTopic(topic, subscriptionList, true);
                    return;
                }

                // SubscriptionDescription Node
                if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                {
                    var subscriptionWrapper = serviceBusTreeView.SelectedNode.Tag as SubscriptionWrapper;
                    panelMain.HeaderText = string.Format(TestSubscriptionFormat, subscriptionWrapper.SubscriptionDescription.Name);
                    TestSubscription(subscriptionWrapper, true);
                }

                // RelayDescription Node
                if (serviceBusTreeView.SelectedNode.Tag is RelayDescription)
                {
                    var relay = serviceBusTreeView.SelectedNode.Tag as RelayDescription;
                    panelMain.HeaderText = string.Format(TestRelayFormat, relay.Path);
                    TestRelay(relay, true);
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void testEntityInMDIMode_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode != null)
                {
                    if (serviceBusTreeView.SelectedNode.Tag == null)
                    {
                        return;
                    }
                    // QueueDescription Node
                    if (serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                    {
                        var queue = serviceBusTreeView.SelectedNode.Tag as QueueDescription;
                        TestQueue(queue, false);
                        return;
                    }
                    // TopicDescription Node
                    if (serviceBusTreeView.SelectedNode.Tag is TopicDescription)
                    {
                        var topic = serviceBusTreeView.SelectedNode.Tag as TopicDescription;
                        var subscriptionList = new List<SubscriptionDescription>();
                        if (serviceBusTreeView.SelectedNode.Nodes.ContainsKey(SubscriptionEntities))
                        {
                            var subscriptionsNode = serviceBusTreeView.SelectedNode.Nodes[SubscriptionEntities];
                            if (subscriptionsNode != null &&
                                subscriptionsNode.Nodes.Count > 0)
                            {
                                for (var i = 0; i < subscriptionsNode.Nodes.Count; i++)
                                {
                                    var wrapper = subscriptionsNode.Nodes[i].Tag as SubscriptionWrapper;
                                    if (wrapper != null &&
                                        wrapper.SubscriptionDescription != null)
                                    {
                                        subscriptionList.Add(wrapper.SubscriptionDescription);
                                    }
                                }
                            }
                        }
                        TestTopic(topic, subscriptionList, false);
                        return;
                    }

                    // SubscriptionDescription Node
                    if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                    {
                        var subscriptionWrapper = serviceBusTreeView.SelectedNode.Tag as SubscriptionWrapper;
                        TestSubscription(subscriptionWrapper, false);
                    }

                    // RelayDescription Node
                    if (serviceBusTreeView.SelectedNode.Tag is RelayDescription)
                    {
                        var queue = serviceBusTreeView.SelectedNode.Tag as RelayDescription;
                        TestRelay(queue, false);
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void createEntityListenerMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode == null || ServiceBusTreeView.SelectedNode.Tag == null)
                {
                    return;
                }

                // QueueDescription Node
                if (serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                {
                    var queueDescription = serviceBusTreeView.SelectedNode.Tag as QueueDescription;
                    var form = new ContainerForm(serviceBusHelper, this, FormTypeEnum.Listener, queueDescription);
                    form.Show();
                    return;
                }

                // SubscriptionDescription Node
                if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                {
                    var subscriptionWrapper = serviceBusTreeView.SelectedNode.Tag as SubscriptionWrapper;
                    var form = new ContainerForm(serviceBusHelper, this, FormTypeEnum.Listener, subscriptionWrapper);
                    form.Show();
                }

                // ConsumerGroup Node
                if (serviceBusTreeView.SelectedNode.Tag is ConsumerGroupDescription)
                {
                    var consumerGroupPartition = serviceBusTreeView.SelectedNode.Tag as ConsumerGroupDescription;
                    var form = new ContainerForm(serviceBusHelper, this, consumerGroupPartition, GetPartitionsFromConsumerGroup(serviceBusTreeView.SelectedNode));
                    form.Show();
                }

                // PartitionDescription Node
                if (serviceBusTreeView.SelectedNode.Tag is PartitionDescription)
                {
                    var consumerGroupPartition = serviceBusTreeView.SelectedNode.Parent.Parent.Tag as ConsumerGroupDescription;
                    var partitionDescription = serviceBusTreeView.SelectedNode.Tag as PartitionDescription;
                    var form = new ContainerForm(serviceBusHelper, this, consumerGroupPartition, new[] { partitionDescription });
                    form.Show();
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void serviceBusTreeView_BeforeExpand(object sender, TreeViewCancelEventArgs e)
        {
            EnsureNodeHasBeenLazyLoaded(e.Node);
        }
        #endregion

        #region Public Methods

        public async Task RefreshSelectedEntity()
        {
            try
            {
                serviceBusTreeView.SuspendDrawing();
                serviceBusTreeView.SuspendLayout();
                serviceBusTreeView.BeginUpdate();
                var queueListNode = FindNode(Constants.QueueEntities, rootNode);
                var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                var eventHubListNode = FindNode(Constants.EventHubEntities, rootNode);
                var notificationHubListNode = FindNode(Constants.NotificationHubEntities, rootNode);
                var relayServiceListNode = FindNode(Constants.RelayEntities, rootNode);
                if (serviceBusTreeView.SelectedNode != null)
                {
                    // Queues
                    if (serviceBusTreeView.SelectedNode == queueListNode)
                    {
                        await ShowEntities(EntityType.Queue);
                        return;
                    }

                    // Topics
                    if (serviceBusTreeView.SelectedNode == topicListNode)
                    {
                        await ShowEntities(EntityType.Topic);
                        return;
                    }

                    // Event Hubs
                    if (serviceBusTreeView.SelectedNode == eventHubListNode)
                    {
                        await ShowEntities(EntityType.EventHub);
                        return;
                    }

                    // Notification Hubs
                    if (serviceBusTreeView.SelectedNode == notificationHubListNode)
                    {
                        await ShowEntities(EntityType.NotificationHub);
                        return;
                    }

                    // Relays
                    if (serviceBusTreeView.SelectedNode == relayServiceListNode)
                    {
                        await ShowEntities(EntityType.Relay);
                        return;
                    }

                    if (serviceBusTreeView.SelectedNode.Tag == null)
                    {
                        return;
                    }

                    // Queue Node
                    var tag = serviceBusTreeView.SelectedNode.Tag as QueueDescription;
                    if (tag != null)
                    {
                        var queueDescription = serviceBusHelper.GetQueue(tag.Path);
                        RefreshQueueNode(serviceBusTreeView.SelectedNode, queueDescription);

                        // Update the right view
                        var control = panelMain.Controls[0] as HandleQueueControl;
                        if (control != null)
                        {
                            control.RefreshData(queueDescription);
                            WriteToLog(string.Format(QueueRetrievedFormat, queueDescription.Path), false);
                        }

                        // Update dashboard row
                        var details = queueDescription.MessageCountDetails;
                        if (details != null)
                        {
                            dashboardControl.UpdateRow(queueDescription.Path,
                                details.ActiveMessageCount, details.DeadLetterMessageCount, details.ScheduledMessageCount);
                        }

                        return;
                    }

                    // Individual Topic Node
                    var selectedNodeTag = serviceBusTreeView.SelectedNode.Tag as TopicDescription;
                    if (selectedNodeTag != null)
                    {
                        var topicDescription = serviceBusHelper.GetTopic(selectedNodeTag.Path);
                        RefreshTopicNode(serviceBusTreeView.SelectedNode, topicDescription);

                        var control = panelMain.Controls[0] as HandleTopicControl;
                        if (control != null)
                        {
                            control.RefreshData(topicDescription);
                            WriteToLog(string.Format(TopicRetrievedFormat, topicDescription.Path), false);
                        }

                        return;
                    }

                    // Relay Node
                    var nodeTag = serviceBusTreeView.SelectedNode.Tag as RelayDescription;
                    if (nodeTag != null)
                    {
                        var description = nodeTag;
                        if (description.IsDynamic)
                        {
                            var relayCollection = serviceBusHelper.GetRelays(MainForm.SingletonMainForm.ServerTimeout);
                            var relayDescriptions = relayCollection as IList<RelayDescription> ?? relayCollection.ToList();
                            if (relayDescriptions.Any())
                            {
                                var relayDescription = relayDescriptions.First(r => string.Compare(r.Path,
                                                                                                   description.Path,
                                                                                                   StringComparison.InvariantCultureIgnoreCase) == 0);
                                if (relayDescription != null)
                                {
                                    var control = panelMain.Controls[0] as HandleRelayControl;
                                    if (control != null)
                                    {
                                        control.RefreshData(relayDescription);
                                        WriteToLog(string.Format(RelayRetrievedFormat, relayDescription.Path), false);
                                    }
                                }
                            }
                        }
                        else
                        {
                            var relayDescription = serviceBusHelper.GetRelay(description.Path);
                            serviceBusTreeView.SelectedNode.ImageIndex = RelayLeafIconIndex;
                            serviceBusTreeView.SelectedNode.SelectedImageIndex = RelayLeafIconIndex;
                            serviceBusTreeView.SelectedNode.Tag = relayDescription;
                            var control = panelMain.Controls[0] as HandleRelayControl;
                            if (control != null)
                            {
                                control.RefreshData(relayDescription);
                                WriteToLog(string.Format(RelayRetrievedFormat, relayDescription.Path), false);
                            }
                        }
                        return;
                    }

                    // Partitions Node
                    if (serviceBusTreeView.SelectedNode.Text == PartitionEntities)
                    {
                        var isExpanded = serviceBusTreeView.SelectedNode.IsExpanded;
                        var eventHubDescription = serviceBusTreeView.SelectedNode.Tag as EventHubDescription;
                        if (eventHubDescription == null)
                        {
                            return;
                        }
                        serviceBusTreeView.SelectedNode.Nodes.Clear();
                        var parent = serviceBusTreeView.SelectedNode.Parent;
                        CreateEventHubPartitions(eventHubDescription, parent);
                        var partitionsNode = parent.Nodes.Cast<TreeNode>().First(n => n.Name == PartitionEntities);
                        if (partitionsNode == null)
                        {
                            return;
                        }
                        serviceBusTreeView.SelectedNode = partitionsNode;
                        if (isExpanded)
                        {
                            partitionsNode.Expand();
                        }
                        return;
                    }
                    // Consumer Groups Node
                    if (serviceBusTreeView.SelectedNode.Text == ConsumerGroupEntities)
                    {
                        var isExpanded = serviceBusTreeView.SelectedNode.IsExpanded;
                        var eventHubDescription = serviceBusTreeView.SelectedNode.Tag as EventHubDescription;
                        if (eventHubDescription == null)
                        {
                            return;
                        }
                        serviceBusTreeView.SelectedNode.Nodes.Clear();
                        var parent = serviceBusTreeView.SelectedNode.Parent;
                        var partitions = GetPartitionsFromPartitionIds(eventHubDescription);
                        var partitionDescriptions = partitions as IList<PartitionDescription> ?? partitions.ToList();
                        CreateEventHubConsumerGroups(eventHubDescription, parent, partitionDescriptions);
                        var consumerGroupsNode = parent.Nodes.Cast<TreeNode>().First(n => n.Name == ConsumerGroupEntities);
                        if (consumerGroupsNode == null)
                        {
                            return;
                        }
                        serviceBusTreeView.SelectedNode = consumerGroupsNode;
                        if (isExpanded)
                        {
                            consumerGroupsNode.Expand();
                        }
                        return;
                    }

                    // Event Hub Node
                    if (serviceBusTreeView.SelectedNode.Tag is EventHubDescription)
                    {
                        var eventHubDescription = serviceBusHelper.GetEventHub(((EventHubDescription)serviceBusTreeView.SelectedNode.Tag).Path);
                        if (eventHubDescription.Status == EntityStatus.Active)
                        {
                            serviceBusTreeView.SelectedNode.ImageIndex = EventHubIconIndex;
                            serviceBusTreeView.SelectedNode.SelectedImageIndex = EventHubIconIndex;
                        }
                        else
                        {
                            serviceBusTreeView.SelectedNode.ImageIndex = GreyEventHubIconIndex;
                            serviceBusTreeView.SelectedNode.SelectedImageIndex = GreyEventHubIconIndex;
                        }
                        serviceBusTreeView.SelectedNode.Tag = eventHubDescription;
                        var control = panelMain.Controls[0] as HandleEventHubControl;
                        if (control != null)
                        {
                            control.RefreshData(eventHubDescription);
                            WriteToLog(string.Format(EventHubRetrievedFormat, eventHubDescription.Path), false);
                        }
                        return;
                    }

                    // Partition Node
                    if (serviceBusTreeView.SelectedNode.Tag is PartitionDescription)
                    {
                        var partition = ReadPartitionNode(serviceBusTreeView.SelectedNode, serviceBusHelper.GetPartition);
                        if (partition != null)
                        {
                            var control = panelMain.Controls[0] as HandlePartitionControl;
                            if (control != null)
                            {
                                control.RefreshData(partition);
                                WriteToLog(string.Format(PartitionRetrievedFormat, partition.PartitionId, partition.EventHubPath), false);
                            }
                        }
                        return;
                    }
                    // Consumer Group Node
                    if (serviceBusTreeView.SelectedNode.Tag is ConsumerGroupDescription consumerGroupDescription)
                    {
                        consumerGroupDescription = serviceBusHelper.GetConsumerGroup(consumerGroupDescription.EventHubPath, consumerGroupDescription.Name);
                        serviceBusTreeView.SelectedNode.Tag = consumerGroupDescription;
                        var control = panelMain.Controls[0] as HandleConsumerGroupControl;
                        if (control != null)
                        {
                            control.RefreshData(consumerGroupDescription);
                            WriteToLog(string.Format(ConsumerGroupRetrievedFormat, consumerGroupDescription.Name, consumerGroupDescription.EventHubPath), false);
                        }
                        return;
                    }

                    // Notification Hub Node
                    if (serviceBusTreeView.SelectedNode.Tag is NotificationHubDescription)
                    {
                        var notificationHubDescription = serviceBusHelper.GetNotificationHub(((NotificationHubDescription)serviceBusTreeView.SelectedNode.Tag).Path);
                        serviceBusTreeView.SelectedNode.ImageIndex = NotificationHubIconIndex;
                        serviceBusTreeView.SelectedNode.SelectedImageIndex = NotificationHubIconIndex;
                        serviceBusTreeView.SelectedNode.Tag = notificationHubDescription;
                        var control = panelMain.Controls[0] as HandleNotificationHubControl;
                        if (control != null)
                        {
                            control.RefreshData(notificationHubDescription);
                            WriteToLog(string.Format(NotificationHubRetrievedFormat, notificationHubDescription.Path), false);
                        }
                        return;
                    }
                    // Subscriptions Node
                    if (serviceBusTreeView.SelectedNode.Text == SubscriptionEntities ||
                        serviceBusTreeView.SelectedNode.Text == FilteredSubscriptionEntities)
                    {
                        var wrapper = serviceBusTreeView.SelectedNode.Tag as SubscriptionWrapper;
                        if (wrapper == null)
                        {
                            return;
                        }
                        var subscriptions = serviceBusHelper.GetSubscriptions(wrapper.TopicDescription, wrapper.Filter);
                        var subscriptionDescriptions = subscriptions as IList<SubscriptionDescription> ?? subscriptions.ToList();
                        if ((subscriptionDescriptions.Any()) ||
                            !string.IsNullOrWhiteSpace(wrapper.Filter))
                        {
                            var subscriptionsNode = serviceBusTreeView.SelectedNode;
                            subscriptionsNode.Text = string.IsNullOrWhiteSpace(wrapper.Filter) ?
                                                                 SubscriptionEntities :
                                                                 FilteredSubscriptionEntities;
                            subscriptionsNode.Nodes.Clear();
                            foreach (var subscription in subscriptionDescriptions)
                            {
                                var subscriptionNode = subscriptionsNode.Nodes.Add(subscription.Name,
                                                                                   GetNameAndMessageCountText(subscription.Name, subscription.MessageCountDetails),
                                                                                   subscription.Status == EntityStatus.Active ? SubscriptionIconIndex : GreySubscriptionIconIndex,
                                                                                   subscription.Status == EntityStatus.Active ? SubscriptionIconIndex : GreySubscriptionIconIndex);
                                subscriptionNode.ContextMenuStrip = subscriptionContextMenuStrip;
                                subscriptionNode.Tag = new SubscriptionWrapper(subscription, wrapper.TopicDescription);
                                WriteToLog(string.Format(CultureInfo.CurrentCulture, SubscriptionRetrievedFormat, subscription.Name, wrapper.TopicDescription.Path), false);
                                var rules = serviceBusHelper.GetRules(subscription);
                                var ruleDescriptions = rules as RuleDescription[] ?? rules.ToArray();
                                if (ruleDescriptions.Any())
                                {
                                    subscriptionNode.Nodes.Clear();
                                    var rulesNode = subscriptionNode.Nodes.Add(RuleEntities, RuleEntities, RuleListIconIndex, RuleListIconIndex);
                                    rulesNode.ContextMenuStrip = rulesContextMenuStrip;
                                    rulesNode.Tag = new RuleWrapper(null, subscription);
                                    foreach (var rule in ruleDescriptions)
                                    {
                                        var ruleNode = rulesNode.Nodes.Add(rule.Name, rule.Name, RuleIconIndex, RuleIconIndex);
                                        ruleNode.ContextMenuStrip = ruleContextMenuStrip;
                                        ruleNode.Tag = new RuleWrapper(rule, subscription);
                                        WriteToLog(string.Format(CultureInfo.CurrentCulture, RuleRetrievedFormat, rule.Name, subscription.Name, wrapper.TopicDescription.Path), false);
                                    }
                                }
                            }
                        }
                        return;
                    }
                    // Rules Node
                    if (serviceBusTreeView.SelectedNode.Text == RuleEntities)
                    {
                        var wrapper = serviceBusTreeView.SelectedNode.Tag as RuleWrapper;
                        if (wrapper == null)
                        {
                            return;
                        }
                        var rules = serviceBusHelper.GetRules(wrapper.SubscriptionDescription);
                        var ruleDescriptions = rules as RuleDescription[] ?? rules.ToArray();
                        if (ruleDescriptions.Any())
                        {
                            var rulesNode = serviceBusTreeView.SelectedNode;
                            rulesNode.Nodes.Clear();
                            foreach (var rule in ruleDescriptions)
                            {
                                var ruleNode = rulesNode.Nodes.Add(rule.Name, rule.Name, RuleIconIndex, RuleIconIndex);
                                ruleNode.ContextMenuStrip = ruleContextMenuStrip;
                                ruleNode.Tag = new RuleWrapper(rule, wrapper.SubscriptionDescription);
                                WriteToLog(string.Format(CultureInfo.CurrentCulture, RuleRetrievedFormat, rule.Name, wrapper.SubscriptionDescription.Name, wrapper.SubscriptionDescription.TopicPath), false);
                            }
                        }
                        return;
                    }

                    // Individual Subscription Node
                    if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper subWrapper)
                    {
                        var subscriptionDescription = serviceBusHelper.GetSubscription(subWrapper.SubscriptionDescription.TopicPath, subWrapper.SubscriptionDescription.Name);
                        subWrapper = new SubscriptionWrapper(subscriptionDescription, subWrapper.TopicDescription);
                        if (subscriptionDescription.Status == EntityStatus.Active)
                        {
                            serviceBusTreeView.SelectedNode.ImageIndex = SubscriptionIconIndex;
                            serviceBusTreeView.SelectedNode.SelectedImageIndex = SubscriptionIconIndex;
                        }
                        else
                        {
                            serviceBusTreeView.SelectedNode.ImageIndex = GreySubscriptionIconIndex;
                            serviceBusTreeView.SelectedNode.SelectedImageIndex = GreySubscriptionIconIndex;
                        }
                        serviceBusTreeView.SelectedNode.Tag = subWrapper;

                        if (panelMain.Controls[0] is HandleSubscriptionControl control)
                        {
                            control.RefreshData(subWrapper);
                            WriteToLog(string.Format(SubscriptionRetrievedFormat,
                                                     subWrapper.SubscriptionDescription.Name,
                                                     subWrapper.SubscriptionDescription.TopicPath),
                                       false);
                        }
                        serviceBusTreeView.SelectedNode.Text = GetNameAndMessageCountText(serviceBusTreeView.SelectedNode.Name, subscriptionDescription.MessageCountDetails);
                        ApplyColor(serviceBusTreeView.SelectedNode);

                        // Update dashboard row
                        var subDetails = subscriptionDescription.MessageCountDetails;
                        if (subDetails != null)
                        {
                            var dashboardName = $"{subWrapper.SubscriptionDescription.TopicPath} / {subWrapper.SubscriptionDescription.Name}";
                            dashboardControl.UpdateRow(dashboardName,
                                subDetails.ActiveMessageCount, subDetails.DeadLetterMessageCount, subDetails.ScheduledMessageCount);
                        }

                        RefreshIndividualSubscription(subscriptionDescription, serviceBusTreeView.SelectedNode);
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                serviceBusTreeView.ResumeDrawing();
                serviceBusTreeView.ResumeLayout();
                serviceBusTreeView.EndUpdate();
            }
        }

        public async Task RefreshQueues()
        {
            await ShowEntities(EntityType.Queue);
        }

        public async Task RefreshTopics()
        {
            await ShowEntities(EntityType.Topic);
        }

        public async Task RefreshServiceBusEntityNode(string path)
        {
            var connection = discoveryHelper;
            if (connection == null) return;
            var queues = activeEntities.Contains(Constants.QueueEntities);
            var topics = activeEntities.Contains(Constants.TopicEntities);
            if (!queues && !topics) return;
            var serviceBusHelper2 = connection.GetServiceBusHelper2();

            if (queues && await serviceBusHelper2.IsQueue(path))
            {
                if (connection != discoveryHelper) return;
                var queueDescription = connection.GetQueue(path);
                var queueListNode = FindNode(Constants.QueueEntities, rootNode);
                var queueNode = FindNode(path, queueListNode);

                RefreshQueueNode(queueNode, queueDescription);
                return;
            }

            if (connection != discoveryHelper) return;
            if (topics && await serviceBusHelper2.IsTopic(path))
            {
                if (connection != discoveryHelper) return;
                var topicDescription = connection.GetTopic(path);
                var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                var topicNode = FindNode(path, topicListNode);

                RefreshTopicNode(topicNode, topicDescription);
                return;
            }

            if (connection == discoveryHelper) WriteToLog($"No selected queue or topic matched {path}.");
        }
        #endregion

        #region Private Methods
        private Task StopLog()
        {
            cancellationTokenSource.Cancel();
            return logTask;
        }

        private void StartLog()
        {
            if (logCollection != null)
            {
                logCollection.Dispose();
            }
            logCollection = new BlockingCollection<string>();
            cancellationTokenSource = new CancellationTokenSource();
            logTask = Task.Factory.StartNew(AsyncWriteToLog).ContinueWith(t =>
            {
                if (t.IsFaulted && t.Exception != null)
                {
                    WriteToLog(t.Exception.Message);
                }
            });
        }

        private async void AsyncWriteToLog()
        {
            try
            {
                var count = 1;
                while (!cancellationTokenSource.IsCancellationRequested)
                {
                    string message;
                    var ok = logCollection.TryTake(out message, 100);
                    if (!ok)
                    {
                        continue;
                    }
                    count = (count + 1) % 10;
                    if (count == 0)
                    {
                        await Task.Delay(TimeSpan.FromMilliseconds(5));
                    }
                    if (InvokeRequired)
                    {
                        Invoke(new Action<string>(InternalWriteToLog), message);
                    }
                    else
                    {
                        InternalWriteToLog(message);
                    }
                }
            }
            // ReSharper disable once EmptyGeneralCatchClause
            catch
            {
            }
            // ReSharper disable FunctionNeverReturns
        }
        // ReSharper restore FunctionNeverReturns


        private void WriteToLog(string message, bool async = true)
        {
            if (async)
            {
                logCollection.Add(message);
            }
            else
            {
                if (InvokeRequired)
                {
                    Invoke(new Action<string>(InternalWriteToLog), new object[] { message });
                }
                else
                {
                    InternalWriteToLog(message);
                }
            }
        }

        private void InternalWriteToLog(string message)
        {
            lock (this)
            {
                if (string.IsNullOrWhiteSpace(message))
                {
                    return;
                }
                var lines = message.Split('\n');
                var objNow = DateTime.Now;
                var space = new string(' ', 11);

                for (var i = 0; i < lines.Length; i++)
                {
                    if (i == 0)
                    {
                        var line = string.Format(DateFormat,
                                                    objNow.Hour,
                                                    objNow.Minute,
                                                    objNow.Second,
                                                    lines[i]);
                        lstLog.Items.Add(line);
                    }
                    else
                    {
                        lstLog.Items.Add(space + lines[i]);
                    }
                }
                lstLog.SelectedIndex = lstLog.Items.Count - 1;
                lstLog.SelectedIndex = -1;
            }
        }

        private void HandleNodeMouseClick(TreeNode node)
        {
            try
            {
                if (node == null)
                {
                    return;
                }
                currentNode = node;
                serviceBusTreeView.SuspendDrawing();
                serviceBusTreeView.SuspendLayout();
                serviceBusTreeView.BeginUpdate();
                var queueListNode = FindNode(Constants.QueueEntities, rootNode);
                var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                var eventHubListNode = FindNode(Constants.EventHubEntities, rootNode);
                var notificationHubListNode = FindNode(Constants.NotificationHubEntities, rootNode);
                var relayServiceListNode = FindNode(Constants.RelayEntities, rootNode);
                actionsToolStripMenuItem.DropDownItems.Clear();
                actionsToolStripMenuItem.DropDownItems.Add(createIoTHubListenerMenuItem);
                actionsToolStripMenuItem.DropDownItems.Add(createEventHubListenerMenuItem);

                // Ensure that the node has loaded its children
                EnsureNodeHasBeenLazyLoaded(node);

                // Root Node
                if (node == rootNode)
                {
                    var list = CloneItems((node.Tag is EventGridNamespaceResource
                        ? eventGridRootContextMenuStrip : rootContextMenuStrip).Items);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());

                    if (node.Tag != null && node.Tag is EventGridNamespaceResource eventGridNamespace)
                    {
                        panelMain.HeaderText = string.Format(ViewNamespaceFormat, eventGridNamespace.Data.Name);
                        ShowEventGridNamespace(eventGridNamespace);
                    }

                    return;
                }
                // Queues Node
                if (node == queueListNode)
                {
                    var list = CloneItems(queuesContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    return;
                }
                // Topics Node
                if (node == topicListNode)
                {
                    var list = new List<ToolStripItem>();

                    if (topicListNode.Tag != null && topicListNode.Tag is NamespaceTopic)
                    {
                        list = CloneItems(eventGridTopicsContextMenuStrip.Items);
                    }
                    else
                    {
                        list = CloneItems(topicsContextMenuStrip.Items);
                    }

                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    return;
                }
                // EventHubs Node
                if (node == eventHubListNode)
                {
                    var list = CloneItems(eventHubsContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    return;
                }
                // NotificationHubs Node
                if (node == notificationHubListNode)
                {
                    var list = CloneItems(notificationHubsContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    return;
                }
                // Relays Node
                if (node == relayServiceListNode)
                {
                    var list = CloneItems(relayServicesContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    return;
                }
                // Subscriptions Node
                if (node.Text == SubscriptionEntities ||
                    node.Text == FilteredSubscriptionEntities)
                {
                    var list = CloneItems(subscriptionsContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    return;
                }
                // Rules Node
                if (node.Text == RuleEntities)
                {
                    var list = CloneItems(rulesContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    return;
                }
                // Partitions Node
                if (node.Text == PartitionEntities)
                {
                    var list = CloneItems(partitionsContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    return;
                }
                // Consumer Groups Node
                if (node.Text == ConsumerGroupEntities)
                {
                    var list = CloneItems(notificationHubsContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    return;
                }

                if (node.Tag == null)
                {
                    return;
                }

                // Url Segment Node
                if (node.Tag is UrlSegmentWrapper urlSegmentWrapper)
                {
                    if (urlSegmentWrapper.EntityType == EntityType.Queue)
                    {
                        var list = CloneItems(queueFolderContextMenuStrip.Items);
                        AddImportAndSeparatorMenuItems(list);
                        actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    }
                    else
                    {
                        var list = CloneItems(topicFolderContextMenuStrip.Items);
                        AddImportAndSeparatorMenuItems(list);
                        actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    }
                    return;
                }

                // Queue Node
                if (node.Tag is QueueDescription queueDescription)
                {
                    getQueueMessageSessionsMenuItem.Visible = queueDescription.RequiresSession;
                    getQueueMessageSessionsSeparator.Visible = queueDescription.RequiresSession;
                    queueReceiveMessagesMenuItem.Visible = string.IsNullOrWhiteSpace(queueDescription.ForwardTo);
                    queueReceiveToolStripSeparator.Visible = string.IsNullOrWhiteSpace(queueDescription.ForwardTo);
                    var list = CloneItems(queueContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewQueueFormat, queueDescription.Path);
                    ShowQueue(queueDescription, null);
                    return;
                }

                // Topic Node
                if (node.Tag is TopicDescription topicDescription)
                {
                    changeStatusTopicMenuItem.Text = topicDescription.Status == EntityStatus.Active ? DisableTopic : EnableTopic;
                    var list = CloneItems(topicContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewTopicFormat, topicDescription.Path);
                    ShowTopic(topicDescription, null);
                    return;
                }

                // Event Grid Topic Node
                if (node.Tag is NamespaceTopicResource topic)
                {
                    var list = CloneItems(eventGridTopicContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewTopicFormat, topic.Data.Name);
                    ShowEventGridTopic(topic, null);
                    return;
                }

                // Relay Node
                if (node.Tag is RelayDescription relayDescription)
                {
                    deleteRelayMenuItem.Visible = !relayDescription.IsDynamic;
                    exportRelayMenuItem.Visible = !relayDescription.IsDynamic;
                    relayToolStripSeparator1.Visible = !relayDescription.IsDynamic;
                    relayToolStripSeparator2.Visible = !relayDescription.IsDynamic;
                    var list = CloneItems(relayContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewRelayFormat, relayDescription.Path);
                    ShowRelay(relayDescription, null);
                    return;
                }

                // EventHub Node
                if (node.Tag is EventHubDescription eventHubDescription)
                {
                    changeStatusEventHubMenuItem.Text = eventHubDescription.Status == EntityStatus.Active ? DisableEventHub : EnableEventHub;
                    var list = CloneItems(eventHubContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewEventHubFormat, eventHubDescription.Path);
                    ShowEventHub(eventHubDescription);
                    return;
                }

                // Partition Node
                if (node.Tag is PartitionDescription partitionDescription)
                {
                    var list = CloneItems(partitionContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewPartitionFormat, partitionDescription.PartitionId);
                    var partition = ReadPartitionNode(node, serviceBusHelper.GetPartition);
                    if (partition != null)
                        ShowPartition(partition);
                    return;
                }

                // Consumer Group
                if (node.Tag is ConsumerGroupDescription consumerGroupDescription)
                {
                    var list = CloneItems(notificationHubContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewConsumerGroupFormat, consumerGroupDescription.Name);
                    ShowConsumerGroup(consumerGroupDescription, consumerGroupDescription.EventHubPath);
                    return;
                }

                // NotificationHub Node
                if (node.Tag is NotificationHubDescription notificationHubDescription)
                {
                    var list = CloneItems(notificationHubContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewNotificationHubFormat, notificationHubDescription.Path);
                    ShowNotificationHub(notificationHubDescription);
                    return;
                }

                // Subscription Node
                if (node.Tag is SubscriptionWrapper subscriptionWrapper)
                {
                    changeStatusSubscriptionMenuItem.Text = subscriptionWrapper.SubscriptionDescription.Status == EntityStatus.Active ? DisableSubscription : EnableSubscription;
                    getSubscriptionMessageSessionsMenuItem.Visible = subscriptionWrapper.SubscriptionDescription.RequiresSession;
                    getSubscriptionMessageSessionsSeparator.Visible = subscriptionWrapper.SubscriptionDescription.RequiresSession;
                    subReceiveMessagesMenuItem.Visible = string.IsNullOrWhiteSpace(subscriptionWrapper.SubscriptionDescription.ForwardTo);
                    subReceiveToolStripSeparator.Visible = string.IsNullOrWhiteSpace(subscriptionWrapper.SubscriptionDescription.ForwardTo);
                    var list = CloneItems(subscriptionContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewSubscriptionFormat, subscriptionWrapper.SubscriptionDescription.Name);
                    ShowSubscription(subscriptionWrapper);
                    return;
                }

                // Event Grid Subscription Node
                if (node.Tag is EventGridSubscriptionWrapper subscription)
                {
                    var list = CloneItems(subscriptionContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewSubscriptionFormat, subscription.SubscriptionDescription.Data.Name);
                    ShowEventGridSubscription(subscription);
                    return;
                }

                // RuleDescription Node
                if (node.Tag is RuleWrapper ruleWrapper)
                {
                    var list = CloneItems(ruleContextMenuStrip.Items);
                    AddImportAndSeparatorMenuItems(list);
                    actionsToolStripMenuItem.DropDownItems.AddRange(list.ToArray());
                    panelMain.HeaderText = string.Format(ViewRuleFormat, ruleWrapper.RuleDescription.Name);
                    ShowRule(ruleWrapper, null);
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                serviceBusTreeView.ResumeDrawing();
                serviceBusTreeView.ResumeLayout();
                serviceBusTreeView.EndUpdate();
            }
        }

        internal void LoadSavedConnections(string environmentConnectionString)
        {
            try
            {
                var configuration = TwoFilesConfiguration.Create(configFileUse, WriteToLog);
                serviceBusHelper.ServiceBusNamespaces =
                    ServiceBusNamespace.GetMessagingNamespaces(configuration, WriteToLog, environmentConnectionString);
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            UpdateSavedConnectionsMenu();
        }

        private static string EnvironmentConnectionString =>
            Environment.GetEnvironmentVariable("AzureServiceBus.ConnectionString", EnvironmentVariableTarget.User);

        private void GetBrokeredMessageInspectorsFromConfiguration()
        {
            try
            {
                if (serviceBusHelper == null)
                {
                    return;
                }
                var hashtable = ConfigurationManager.GetSection(BrokeredMessageInspectors) as Hashtable;

                if (hashtable == null || hashtable.Count == 0)
                {
                    return;
                }
                serviceBusHelper.BrokeredMessageInspectors = new Dictionary<string, Type>();
                var e = hashtable.GetEnumerator();

                while (e.MoveNext())
                {
                    if (!(e.Key is string) || !(e.Value is string))
                    {
                        continue;
                    }
                    try
                    {
                        var type = Type.GetType((string)e.Value);
                        if (type != null && type.GetInterfaces().Contains(typeof(IBrokeredMessageInspector)))
                        {
                            if (type.GetConstructor(BindingFlags.Instance |
                                                    BindingFlags.Public |
                                                    BindingFlags.NonPublic,
                                                    null,
                                                    Type.EmptyTypes,
                                                    null) != null)
                            {
                                serviceBusHelper.BrokeredMessageInspectors.Add(e.Key as string, type);
                            }
                        }
                    }
                    // ReSharper disable once EmptyGeneralCatchClause
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void GetEventDataInspectorsFromConfiguration()
        {
            try
            {
                if (serviceBusHelper == null)
                {
                    return;
                }
                var hashtable = ConfigurationManager.GetSection(EventDataInspectors) as Hashtable;

                if (hashtable == null || hashtable.Count == 0)
                {
                    return;
                }
                serviceBusHelper.EventDataInspectors = new Dictionary<string, Type>();
                var e = hashtable.GetEnumerator();

                while (e.MoveNext())
                {
                    if (!(e.Key is string) || !(e.Value is string))
                    {
                        continue;
                    }
                    try
                    {
                        var type = Type.GetType((string)e.Value);
                        if (type != null && type.GetInterfaces().Contains(typeof(IEventDataInspector)))
                        {
                            if (type.GetConstructor(BindingFlags.Instance |
                                                    BindingFlags.Public |
                                                    BindingFlags.NonPublic,
                                                    null,
                                                    Type.EmptyTypes,
                                                    null) != null)
                            {
                                serviceBusHelper.EventDataInspectors.Add(e.Key as string, type);
                            }
                        }
                    }
                    // ReSharper disable once EmptyGeneralCatchClause
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void GetBrokeredMessageGeneratorsFromConfiguration()
        {
            try
            {
                if (serviceBusHelper == null)
                {
                    return;
                }
                var hashtable = ConfigurationManager.GetSection(BrokeredMessageGenerators) as Hashtable;

                if (hashtable == null || hashtable.Count == 0)
                {
                    return;
                }
                serviceBusHelper.BrokeredMessageGenerators = new Dictionary<string, Type>();
                var e = hashtable.GetEnumerator();

                while (e.MoveNext())
                {
                    if (!(e.Key is string) || !(e.Value is string))
                    {
                        continue;
                    }
                    try
                    {
                        var type = Type.GetType((string)e.Value);
                        if (type != null && type.GetInterfaces().Contains(typeof(IBrokeredMessageGenerator)))
                        {
                            if (type.GetConstructor(BindingFlags.Instance |
                                                    BindingFlags.Public |
                                                    BindingFlags.NonPublic,
                                                    null,
                                                    Type.EmptyTypes,
                                                    null) != null)
                            {
                                serviceBusHelper.BrokeredMessageGenerators.Add(e.Key as string, type);
                            }
                        }
                    }
                    // ReSharper disable once EmptyGeneralCatchClause
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void GetEventDataGeneratorsFromConfiguration()
        {
            try
            {
                if (serviceBusHelper == null)
                {
                    return;
                }
                var hashtable = ConfigurationManager.GetSection(EventDataGenerators) as Hashtable;

                if (hashtable == null || hashtable.Count == 0)
                {
                    return;
                }
                serviceBusHelper.EventDataGenerators = new Dictionary<string, Type>();
                var e = hashtable.GetEnumerator();

                while (e.MoveNext())
                {
                    if (!(e.Key is string) || !(e.Value is string))
                    {
                        continue;
                    }
                    try
                    {
                        var type = Type.GetType((string)e.Value);
                        if (type != null && type.GetInterfaces().Contains(typeof(IEventDataGenerator)))
                        {
                            if (type.GetConstructor(BindingFlags.Instance |
                                                    BindingFlags.Public |
                                                    BindingFlags.NonPublic,
                                                    null,
                                                    Type.EmptyTypes,
                                                    null) != null)
                            {
                                serviceBusHelper.EventDataGenerators.Add(e.Key as string, type);
                            }
                        }
                    }
                    // ReSharper disable once EmptyGeneralCatchClause
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        void GetServiceBusNamespaceSettingsFromConfiguration()
        {
            if (serviceBusHelper == null)
            {
                return;
            }

            var currentSettings = new MainSettings
            {
                ThemeMode = ThemeManager.Mode,
                LogFontSize = logFontSize,
                TreeViewFontSize = treeViewFontSize,
                RetryCount = RetryHelper.RetryCount,
                RetryTimeout = RetryHelper.RetryTimeout,
                ReceiveTimeout = ReceiveTimeout,
                ServerTimeout = ServerTimeout,
                PrefetchCount = PrefetchCount,
                TopCount = TopCount,
                SenderThinkTime = SenderThinkTime,
                ReceiverThinkTime = ReceiverThinkTime,
                MonitorRefreshInterval = MonitorRefreshInterval,
                ShowMessageCount = showMessageCount,
                UseAscii = UseAscii,
                SaveMessageToFile = saveMessageToFile,
                SavePropertiesToFile = savePropertiesToFile,
                SaveCheckpointsToFile = saveCheckpointsToFile,
                Label = Label,
                MessageFile = messageFile,
                MessageText = MessageText,
                MessageContentType = MessageContentType,
                SelectedEntities = SelectedEntities,
                SelectedMessageCounts = SelectedMessageCounts,
                MessageBodyType = messageBodyType,
                ConnectivityMode = ServiceBusHelper.ConnectivityMode,
                UseAmqpWebSockets = ServiceBusHelper.UseAmqpWebSockets,
                ProxyOverrideDefault = ProxyOverrideDefault,
                ProxyAddress = ProxyAddress,
                ProxyBypassList = ProxyBypassList,
                ProxyBypassOnLocal = ProxyBypassOnLocal,
                ProxyUseDefaultCredentials = ProxyUseDefaultCredentials,
                ProxyUserName = ProxyUserName,
                ProxyPassword = ProxyPassword,
                EntraTenantIds = EntraTenantIds,
                NodesColors = NodesColors
            };

            var readSettings = ConfigurationHelper.GetMainProperties(configFileUse, currentSettings, WriteToLog);
            ThemeManager.SetThemeMode(readSettings.ThemeMode);

            var tempLogFontSize = readSettings.LogFontSize;
            if (tempLogFontSize != logFontSize)
            {
                logFontSize = tempLogFontSize;
                lstLog.Font = new Font(lstLog.Font.FontFamily, (float)logFontSize);
            }

            var tempTreeViewFontSize = readSettings.TreeViewFontSize;
            if (tempTreeViewFontSize != treeViewFontSize)
            {
                treeViewFontSize = tempTreeViewFontSize;
                serviceBusTreeView.Font = new Font(serviceBusTreeView.Font.FontFamily, (float)treeViewFontSize);
            }

            RetryHelper.RetryCount = readSettings.RetryCount;
            RetryHelper.RetryTimeout = readSettings.RetryTimeout;

            var tempReceiveTimeout = readSettings.ReceiveTimeout;
            if (tempReceiveTimeout >= 0)
            {
                ReceiveTimeout = tempReceiveTimeout;
            }

            var tempServerTimeout = readSettings.ServerTimeout;
            if (tempServerTimeout >= 0)
            {
                ServerTimeout = tempServerTimeout;
            }

            var tempPrefetchCount = readSettings.PrefetchCount;
            if (tempPrefetchCount >= 0)
            {
                PrefetchCount = tempPrefetchCount;
            }

            var tempTopValue = readSettings.TopCount;
            if (tempTopValue > 0)
            {
                TopCount = tempTopValue;
            }

            var tempSenderThinkTime = readSettings.SenderThinkTime;
            if (tempSenderThinkTime >= 0)
            {
                SenderThinkTime = tempSenderThinkTime;
            }

            var tempReceiverThinkTime = readSettings.ReceiverThinkTime;
            if (tempReceiverThinkTime >= 0)
            {
                ReceiverThinkTime = tempReceiverThinkTime;
            }

            var tempMonitorRefreshIntervalValue = readSettings.MonitorRefreshInterval;
            if (tempMonitorRefreshIntervalValue >= 0)
            {
                MonitorRefreshInterval = tempMonitorRefreshIntervalValue;
            }

            showMessageCount = readSettings.ShowMessageCount;
            UseAscii = readSettings.UseAscii;
            saveMessageToFile = readSettings.SaveMessageToFile;
            savePropertiesToFile = readSettings.SavePropertiesToFile;
            saveCheckpointsToFile = readSettings.SaveCheckpointsToFile;

            Label = readSettings.Label;

            MessageText = readSettings.MessageText;
            MessageContentType = readSettings.MessageContentType;
            messageFile = readSettings.MessageFile;

            SelectedEntities = readSettings.SelectedEntities;
            SelectedMessageCounts = readSettings.SelectedMessageCounts;
            messageBodyType = readSettings.MessageBodyType;
            ServiceBusHelper.ConnectivityMode = readSettings.ConnectivityMode;
            ServiceBusHelper.UseAmqpWebSockets = readSettings.UseAmqpWebSockets;
            ServiceBusHelper.EncodingType = readSettings.EncodingType;

            // Get values for settings that are not part of MainSettings
            // configFileUse = TwoFilesConfiguration.GetCurrentConfigFileUse();

            var configuration = TwoFilesConfiguration.Create(configFileUse, WriteToLog);

            serviceBusHelper.TraceEnabled =
                configuration.GetBoolValue(ConfigurationParameters.DebugFlagParameter,
                    serviceBusHelper.TraceEnabled);

            serviceBusHelper.Scheme = configuration.GetStringValue(ConfigurationParameters.SchemeParameter,
                serviceBusHelper.Scheme);

            var messageDeferProvider = configuration.GetStringValue(ConfigurationParameters.MessageDeferProviderParameter);

            if (!string.IsNullOrWhiteSpace(messageDeferProvider))
            {
                try
                {
                    var type = Type.GetType(messageDeferProvider);
                    if (type != null &&
                        type.GetInterfaces().Contains(typeof(IMessageDeferProvider)))
                    {
                        serviceBusHelper.MessageDeferProviderType = type;
                    }
                }
                catch (Exception)
                {
                    // Comment to avoid ReSharper warning
                }
            }

            SetProxy(readSettings);

            EntraCredentialFactory.UseSystemBrowserOnly = readSettings.EntraSystemBrowserOnly;
            EntraTenantIds = readSettings.EntraTenantIds;
            NodesColors = readSettings.NodesColors;
        }

        private void SetProxy(MainSettings settings)
        {
            if (initialDefaultWebProxy == null)
            {
                initialDefaultWebProxy = WebRequest.DefaultWebProxy;
            }

            ProxyOverrideDefault = settings.ProxyOverrideDefault;
            ProxyAddress = settings.ProxyAddress;
            ProxyBypassList = settings.ProxyBypassList;
            ProxyBypassOnLocal = settings.ProxyBypassOnLocal;
            ProxyUseDefaultCredentials = settings.ProxyUseDefaultCredentials;
            ProxyUserName = settings.ProxyUserName;
            ProxyPassword = settings.ProxyPassword;

            if (settings.ProxyOverrideDefault && !string.IsNullOrWhiteSpace(settings.ProxyAddress))
            {
                var credentials = settings.ProxyUseDefaultCredentials
                    ? CredentialCache.DefaultNetworkCredentials
                    : new NetworkCredential(settings.ProxyUserName, settings.ProxyPassword);
                var proxy = new WebProxy(settings.ProxyAddress, settings.ProxyBypassOnLocal, settings.ProxyBypassList.Split(';'), credentials);
                WebRequest.DefaultWebProxy = proxy;
            }
            else
            {
                WebRequest.DefaultWebProxy = initialDefaultWebProxy;
            }
        }

        private void ReadEventHubPartitionCheckpointFile()
        {
            if (saveCheckpointsToFile)
            {
                EventProcessorCheckpointHelper.ReadCheckpoints();
            }
        }

        private void RefreshQueueNode(TreeNode node, QueueDescription queueDescription)
        {
            if (queueDescription.Status == EntityStatus.Active)
            {
                node.ImageIndex = QueueIconIndex;
                node.SelectedImageIndex = QueueIconIndex;
            }
            else
            {
                node.ImageIndex = GreyQueueIconIndex;
                node.SelectedImageIndex = GreyQueueIconIndex;
            }

            node.Tag = queueDescription;
            node.Text = GetNameAndMessageCountText(node.Name, queueDescription.MessageCountDetails);
            ApplyColor(node);
        }

        private void RefreshTopicNode(TreeNode node, TopicDescription topicDescription)
        {
            if (topicDescription.Status == EntityStatus.Active)
            {
                node.ImageIndex = TopicIconIndex;
                node.SelectedImageIndex = TopicIconIndex;
            }
            else
            {
                node.ImageIndex = GreyTopicIconIndex;
                node.SelectedImageIndex = GreyTopicIconIndex;
            }

            node.Tag = topicDescription;
            RefreshIndividualTopic(node);
        }



        #endregion

        #region Public Static Methods
        #endregion

        #region Private Static Methods
        private static string GetServiceBusNamespaceLocalName(string text)
        {
            if (Uri.TryCreate(text, UriKind.Absolute, out var serviceBusNamespaceUri))
            {
                string hostNameQualified = serviceBusNamespaceUri.Host;

                int separator = hostNameQualified.IndexOf('.');

                if (separator < 0)
                {
                    return hostNameQualified;
                }

                return hostNameQualified.Substring(0, separator);
            }

            return text;
        }
        #endregion

        #region Public Properties
        public List<Tuple<string, string>> FileNames
        {
            get { return fileNames; }
        }

        public TreeView ServiceBusTreeView
        {
            get
            {
                return serviceBusTreeView;
            }
        }

        public string MessageText { get; set; }

        public string MessageContentType { get; set; }

        public string Label { get; set; }

        public int ReceiveTimeout { get; set; } = 1;

        public int ServerTimeout { get; set; } = 5;

        public int PrefetchCount { get; set; }

        public int TopCount { get; set; } = 10;

        public int SenderThinkTime { get; set; } = 100;

        public int ReceiverThinkTime { get; set; } = 100;

        public int MonitorRefreshInterval { get; set; } = 30;

        public bool UseAscii { get; set; } = true;

        public List<string> SelectedEntities { get; private set; } = new List<string>();
        public List<string> SelectedMessageCounts { get; private set; } = new List<string>();
        public bool ProxyOverrideDefault { get; set; }
        public string ProxyAddress { get; set; }
        public string ProxyBypassList { get; set; }
        public bool ProxyBypassOnLocal { get; set; }
        public bool ProxyUseDefaultCredentials { get; set; }
        public string ProxyUserName { get; set; }
        public string ProxyPassword { get; set; }

        public string NamespaceName { get; set; }
        public string ResourceGroupName { get; set; }
        public string TopicName { get; set; }
        public List<Dictionary<string, List<string>>> Filters { get; set; }

        public List<EntraTenantIdItem> EntraTenantIds { get; set; } = new List<EntraTenantIdItem>();

        public List<NodeColorInfo> NodesColors { get; set; } = new List<NodeColorInfo>();

        public BodyType MessageBodyType
        {
            get
            {
                if (!Enum.TryParse<BodyType>(messageBodyType, out var bodyType))
                {
                    bodyType = BodyType.Stream;
                }
                return bodyType;
            }
        }

        #endregion

        #region Public Static Properties
        public static MainForm SingletonMainForm => mainSingletonMainForm;

        #endregion

        #region Private Methods
        /// <summary>
        /// Saves an entity to a file.
        /// </summary>
        /// <param name="text">The text to save.</param>
        /// <param name="fileName">The file name.</param>
        /// <returns>The file path.</returns>
        private string SaveEntityToFile(string text, string fileName)
        {
            if (string.IsNullOrWhiteSpace(text) ||
                string.IsNullOrWhiteSpace(fileName))
            {
                return null;
            }
            saveFileDialog.Title = SaveEntityAsTitle;
            saveFileDialog.DefaultExt = XmlExtension;
            saveFileDialog.Filter = XmlFilter;
            saveFileDialog.FileName = fileName;
            if (saveFileDialog.ShowDialog() != DialogResult.OK ||
                string.IsNullOrWhiteSpace(saveFileDialog.FileName))
            {
                return null;
            }
            WriteExportAtomically(saveFileDialog.FileName, text);
            return saveFileDialog.FileName;
        }

        /// <summary>
        /// Loads an entity from a file.
        /// </summary>
        /// <param name="fileName">The input file containing entities.</param>
        /// <returns>The entity xml.</returns>
        private string LoadEntityFromFile(out string fileName)
        {
            fileName = null;
            openFileDialog.Title = OpenEntityAsTitle;
            openFileDialog.DefaultExt = XmlExtension;
            openFileDialog.Filter = XmlFilter;
            if (openFileDialog.ShowDialog() != DialogResult.OK ||
                string.IsNullOrWhiteSpace(openFileDialog.FileName))
            {
                return null;
            }
            if (File.Exists(openFileDialog.FileName))
            {
                fileName = openFileDialog.FileName;
                using (var reader = new StreamReader(openFileDialog.FileName))
                {
                    return reader.ReadToEnd();
                }
            }
            return null;
        }

        // ReSharper disable once FunctionComplexityOverflow
        private async Task ShowEntities(EntityType entityType)
        {
            var connection = discoveryHelper;
            var updating = false;

            try
            {
                if (connection != null && connection.NamespaceUri != null)
                {
                    var all = entityType == EntityType.All;
                    var loadQueues = (all || entityType == EntityType.Queue) && activeEntities.Contains(Constants.QueueEntities);
                    var loadTopics = (all || entityType == EntityType.Topic) && activeEntities.Contains(Constants.TopicEntities);
                    var loadEventHubs = (all || entityType == EntityType.EventHub) && activeEntities.Contains(Constants.EventHubEntities);
                    var loadNotificationHubs = (all || entityType == EntityType.NotificationHub) && activeEntities.Contains(Constants.NotificationHubEntities);
                    var loadRelays = (all || entityType == EntityType.Relay) && activeEntities.Contains(Constants.RelayEntities);
                    var loadCloudEntities = loadEventHubs || loadNotificationHubs || loadRelays;
                    if (!all && !loadQueues && !loadTopics && !loadCloudEntities) return;

                    Cursor.Current = Cursors.WaitCursor;
                    treeNodesToLazyLoad = new List<TreeNode>();
                    var queueListNode = FindNode(Constants.QueueEntities, rootNode);
                    var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                    var eventHubListNode = FindNode(Constants.EventHubEntities, rootNode);
                    var notificationHubListNode = FindNode(Constants.NotificationHubEntities, rootNode);
                    var relayServiceListNode = FindNode(Constants.RelayEntities, rootNode);
                    if (all)
                    {
                        serviceBusTreeView.Nodes.Clear();
                        rootNode = serviceBusTreeView.Nodes.Add(connection.NamespaceUri.AbsoluteUri, connection.NamespaceUri.AbsoluteUri, AzureIconIndex, AzureIconIndex);
                        rootNode.ContextMenuStrip = rootContextMenuStrip;
                        if (loadQueues)
                        {
                            queueListNode = rootNode.Nodes.Add(Constants.QueueEntities, Constants.QueueEntities, QueueListIconIndex, QueueListIconIndex);
                            queueListNode.ContextMenuStrip = queuesContextMenuStrip;
                        }
                        if (loadTopics)
                        {
                            topicListNode = rootNode.Nodes.Add(Constants.TopicEntities, Constants.TopicEntities, TopicListIconIndex, TopicListIconIndex);
                            topicListNode.ContextMenuStrip = topicsContextMenuStrip;
                        }

                        if (loadCloudEntities)
                        {
                            if (loadEventHubs)
                            {
                                eventHubListNode = rootNode.Nodes.Add(Constants.EventHubEntities, Constants.EventHubEntities, EventHubListIconIndex, EventHubListIconIndex);
                                eventHubListNode.ContextMenuStrip = eventHubsContextMenuStrip;
                            }
                            if (loadNotificationHubs)
                            {
                                notificationHubListNode = rootNode.Nodes.Add(Constants.NotificationHubEntities, Constants.NotificationHubEntities, NotificationHubListIconIndex, NotificationHubListIconIndex);
                                notificationHubListNode.ContextMenuStrip = notificationHubsContextMenuStrip;
                            }
                            if (loadRelays)
                            {
                                relayServiceListNode = rootNode.Nodes.Add(Constants.RelayEntities, Constants.RelayEntities, RelayListIconIndex, RelayListIconIndex);
                                relayServiceListNode.ContextMenuStrip = relayServicesContextMenuStrip;
                            }
                        }
                    }
                    if (loadCloudEntities)
                    {
                        if (loadEventHubs)
                        {
                            try
                            {
                                var eventHubs = await connection.ListEventHubsForDiscoveryAsync();
                                if (connection != discoveryHelper) return;
                                Cursor.Current = Cursors.WaitCursor;
                                eventHubListNode.Nodes.Clear();
                                if (eventHubs != null)
                                {
                                    foreach (var eventHub in eventHubs)
                                    {
                                        if (string.IsNullOrWhiteSpace(eventHub.Path))
                                        {
                                            continue;
                                        }
                                        CreateNode(eventHub.Path, eventHub, eventHubListNode, true);
                                        Cursor.Current = Cursors.WaitCursor;
                                    }
                                }
                                if (entityType == EntityType.EventHub)
                                {
                                    serviceBusTreeView.SelectedNode = eventHubListNode;
                                    serviceBusTreeView.SelectedNode.EnsureVisible();
                                    HandleNodeMouseClick(eventHubListNode);
                                }
                            }
                            catch (Exception ex) when (IsEntityCategoryFailure(ex))
                            {
                                if (connection != discoveryHelper) return;
                                if (ex is AggregateException)
                                {
                                    ex = ((AggregateException)ex).InnerExceptions.First();
                                }
                                WriteToLog($"Failed to retrieve EventHub entities. Exception: {ex}");
                                serviceBusTreeView.Nodes.Remove(eventHubListNode);
                            }
                        }
                        if (loadNotificationHubs)
                        {
                            if (connection.NotificationHubNamespaceManager != null)
                            {
                                try
                                {
                                    var notificationHubs = await connection.NotificationHubNamespaceManager.GetNotificationHubsAsync();
                                    if (connection != discoveryHelper) return;
                                    notificationHubListNode.Nodes.Clear();
                                    if (notificationHubs != null)
                                    {
                                        foreach (var notificationHub in notificationHubs)
                                        {
                                            if (string.IsNullOrWhiteSpace(notificationHub.Path))
                                            {
                                                continue;
                                            }
                                            CreateNode(notificationHub.Path, notificationHub, notificationHubListNode, true);
                                        }
                                    }
                                    if (entityType == EntityType.NotificationHub)
                                    {
                                        serviceBusTreeView.SelectedNode = notificationHubListNode;
                                        serviceBusTreeView.SelectedNode.EnsureVisible();
                                        HandleNodeMouseClick(notificationHubListNode);
                                    }
                                }
                                catch (ArgumentException)
                                {
                                    if (connection != discoveryHelper) return;
                                    // This is where we end up if there are no Notification Hubs in the namespace
                                    serviceBusTreeView.Nodes.Remove(notificationHubListNode);
                                }
                                catch (Exception ex) when (IsEntityCategoryFailure(ex))
                                {
                                    if (connection != discoveryHelper) return;
                                    if (ex is AggregateException)
                                    {
                                        ex = ((AggregateException)ex).InnerExceptions.First();
                                    }
                                    WriteToLog($"Failed to retrieve Notification Hub entities. Exception: {ex}");
                                    serviceBusTreeView.Nodes.Remove(notificationHubListNode);
                                }
                            }
                            else
                            {
                                serviceBusTreeView.Nodes.Remove(notificationHubListNode);
                            }
                        }
                        if (loadRelays)
                        {
                            try
                            {
                                var relayServices = connection.GetRelays(MainForm.SingletonMainForm.ServerTimeout);

                                relayServiceListNode.Text = Constants.RelayEntities;

                                relayServiceListNode.Nodes.Clear();
                                if (relayServices != null)
                                {
                                    foreach (var relayService in relayServices)
                                    {
                                        if (string.IsNullOrWhiteSpace(relayService.Path))
                                        {
                                            continue;
                                        }
                                        CreateNode(relayService.Path, relayService, relayServiceListNode, true);
                                    }
                                }
                                if (entityType == EntityType.Relay)
                                {
                                    serviceBusTreeView.SelectedNode = relayServiceListNode;
                                    serviceBusTreeView.SelectedNode.EnsureVisible();
                                    HandleNodeMouseClick(relayServiceListNode);
                                }
                            }
                            catch (Exception ex) when (IsEntityCategoryFailure(ex))
                            {
                                if (ex is AggregateException)
                                {
                                    ex = ((AggregateException)ex).InnerExceptions.First();
                                }
                                WriteToLog($"Failed to retrieve Relay entities. Exception: {ex}");
                                serviceBusTreeView.Nodes.Remove(relayServiceListNode);
                            }
                        }
                    }

                    // A slow asynchronous hub request must not keep a replacement tree suspended.
                    serviceBusTreeView.SuspendDrawing();
                    serviceBusTreeView.SuspendLayout();
                    serviceBusTreeView.BeginUpdate();
                    updating = true;
                    if (loadQueues)
                    {
                        try
                        {
                            var queues = connection.GetQueues(FilterExpressionHelper.QueueFilterExpression,
                                MainForm.SingletonMainForm.ServerTimeout);
                            if (!queues.Any() && !string.IsNullOrEmpty(connection.EntityPath))
                            {
                                WriteToLog($"EntityPath '{connection.EntityPath}' is not a queue.");
                            }
                            queueListNode.Text = string.Format("{0} {1}", queues.Count(), string.IsNullOrWhiteSpace(FilterExpressionHelper.QueueFilterExpression)
                                ? Constants.QueueEntities
                                : FilteredQueueEntities);

                            queueListNode.Nodes.Clear();
                            if (queues != null)
                            {
                                foreach (var queue in queues)
                                {
                                    if (string.IsNullOrWhiteSpace(queue.Path))
                                    {
                                        continue;
                                    }
                                    CreateNode(queue.Path, queue, queueListNode, true);
                                }
                            }
                            if (entityType == EntityType.Queue)
                            {
                                serviceBusTreeView.SelectedNode = queueListNode;
                                serviceBusTreeView.SelectedNode.EnsureVisible();
                                HandleNodeMouseClick(queueListNode);
                            }
                        }
                        catch (Exception ex) when (IsEntityCategoryFailure(ex))
                        {
                            if (ex is AggregateException)
                            {
                                ex = ((AggregateException)ex).InnerExceptions.First();
                            }
                            WriteToLog($"Failed to retrieve Service Bus queues. Exception: {ex}");
                            serviceBusTreeView.Nodes.Remove(queueListNode);
                        }
                    }
                    if (loadTopics)
                    {
                        try
                        {
                            var topics = connection.GetTopics(FilterExpressionHelper.TopicFilterExpression,
                                MainForm.SingletonMainForm.ServerTimeout);
                            if (!topics.Any() && !string.IsNullOrEmpty(connection.EntityPath))
                            {
                                WriteToLog($"EntityPath '{connection.EntityPath}' is not a topic.");
                            }
                            topicListNode.Text = string.Format("{0} {1}", topics.Count(), string.IsNullOrWhiteSpace(FilterExpressionHelper.TopicFilterExpression)
                                ? Constants.TopicEntities
                                : FilteredTopicEntities);
                            topicListNode.Nodes.Clear();
                            if (topics != null)
                            {
                                foreach (var topic in topics)
                                {
                                    if (string.IsNullOrWhiteSpace(topic.Path))
                                    {
                                        continue;
                                    }
                                    var entityNode = CreateNode(topic.Path, topic, topicListNode, true);
                                    LazyLoadNode(entityNode);
                                }

                            }
                            if (entityType == EntityType.Topic)
                            {
                                serviceBusTreeView.SelectedNode = topicListNode;
                                serviceBusTreeView.SelectedNode.EnsureVisible();
                                HandleNodeMouseClick(topicListNode);
                            }
                        }
                        catch (Exception ex) when (IsEntityCategoryFailure(ex))
                        {
                            if (ex is AggregateException)
                            {
                                ex = ((AggregateException)ex).InnerExceptions.First();
                            }
                            WriteToLog($"Failed to retrieve Service Bus topics. Exception: {ex}");
                            serviceBusTreeView.Nodes.Remove(topicListNode);
                        }
                    }
                    queueListNode?.Expand();
                    topicListNode?.Expand();
                    eventHubListNode?.Expand();
                    notificationHubListNode?.Expand();
                    relayServiceListNode?.Expand();

                    rootNode.Expand();
                    if (!all)
                        return;

                    serviceBusTreeView.SelectedNode = rootNode;
                    serviceBusTreeView.SelectedNode.EnsureVisible();
                    HandleNodeMouseClick(rootNode);
                }
            }
            catch (Exception ex)
            {
                if (connection == discoveryHelper) HandleException(ex);
                return;
            }
            finally
            {
                if (updating)
                {
                    serviceBusTreeView.ResumeDrawing();
                    serviceBusTreeView.ResumeLayout();
                    serviceBusTreeView.EndUpdate();
                    serviceBusTreeView.Refresh();
                    if (connection == discoveryHelper) InvalidateTreeViewFilter();
                }
                Cursor.Current = Cursors.Default;
            }

            if (connection != null && connection == discoveryHelper) await dashboardControl.LoadDataAsync();
        }

        internal static bool IsEntityCategoryFailure(Exception ex)
        {
            if (ex is AggregateException aggregate)
                return aggregate.InnerExceptions.Count > 0 && aggregate.InnerExceptions.All(IsEntityCategoryFailure);
            if (EntraCredentialFactory.IsTokenAcquisitionFailure(ex)) return false;
            if (ex is TimeoutException) return true;
            for (var cause = ex; cause != null; cause = cause.InnerException)
                if (cause is OperationCanceledException) return false;

            return ex is ArgumentException || ex is WebException || ex is UnauthorizedAccessException ||
                ex is MessagingException || ex is Azure.Messaging.ServiceBus.ServiceBusException ||
                ex is Azure.RequestFailedException || ex is NotSupportedException ||
                (ex is InvalidOperationException && ex.InnerException is Azure.RequestFailedException);
        }

        private bool eventGridSelected;

        private void ResetEventGridConnection(bool selectingEventGrid = false)
        {
            eventGridSelected = selectingEventGrid;
            eventGridRefresh?.Cancel();
            eventGridSubscriptionLoads.Reset();
            eventGridLibrary = null;
            namespaceTopicEndpoint = null;
        }

        private async Task ShowEventGridEntities()
        {
            var library = eventGridLibrary;
            if (library == null)
            {
                return;
            }

            eventGridRefresh?.Cancel();
            using (var refresh = new CancellationTokenSource())
            {
                eventGridRefresh = refresh;
                var resourceGroup = ResourceGroupName;
                var namespaceName = NamespaceName;
                try
                {
                    // Show the authenticated namespace before requesting any topics. A failure on
                    // the topics request must not remove the namespace or a previously loaded tree.
                    if (!(rootNode?.Tag is EventGridNamespaceResource) || namespaceTopicEndpoint == null)
                    {
                        var eventGridNamespace = (await library.GetNamespacesAsync(resourceGroup, namespaceName, refresh.Token)).Value;
                        if (!IsCurrentRefresh())
                        {
                            return;
                        }

                        try
                        {
                            namespaceTopicEndpoint = new NamespaceTopicEndpoint(eventGridNamespace.Data.TopicsConfiguration?.Hostname);
                        }
                        catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is UriFormatException)
                        {
                            WriteToLog($"Event Grid data operations are unavailable: {ex.Message}");
                        }

                        var namespaceLabel = namespaceTopicEndpoint?.ToString() ?? eventGridNamespace.Data.Name ?? namespaceName;
                        if (!(rootNode?.Tag is EventGridNamespaceResource))
                        {
                            rootNode = serviceBusTreeView.Nodes.Add(
                                namespaceLabel,
                                namespaceLabel,
                                EventGridNamespaceIconIndex,
                                EventGridNamespaceIconIndex);
                            rootNode.Tag = eventGridNamespace;
                            rootNode.ContextMenuStrip = eventGridRootContextMenuStrip;
                            serviceBusTreeView.SelectedNode = rootNode;
                            rootNode.EnsureVisible();
                            HandleNodeMouseClick(rootNode);
                        }
                        else
                        {
                            rootNode.Name = namespaceLabel;
                            rootNode.Text = namespaceLabel;
                            rootNode.Tag = eventGridNamespace;
                        }
                    }

                    if (!activeEntities.Contains(Constants.TopicEntities))
                    {
                        return;
                    }

                    IReadOnlyList<NamespaceTopicResource> topics;
                    try
                    {
                        topics = await library.GetTopicsAsync(resourceGroup, namespaceName, namespaceTopicEndpoint, refresh.Token);
                    }
                    catch (Exception ex) when (!(ex is OperationCanceledException && refresh.IsCancellationRequested))
                    {
                        if (IsCurrentRefresh())
                        {
                            WriteToLog($"Failed to retrieve Event Grid topics. Use Refresh Event Grid Topics to retry. {ex.GetBaseException().Message}");
                        }
                        return;
                    }

                    if (!IsCurrentRefresh())
                    {
                        return;
                    }

                    var topicNodes = new List<TreeNode>();
                    // Suspend painting only for synchronous tree changes, not while awaiting ARM.
                    serviceBusTreeView.BeginUpdate();
                    try
                    {
                        treeNodesToLazyLoad = new List<TreeNode>();
                        var topicListNode = FindNode(Constants.TopicEntities, rootNode);
                        if (topicListNode == null)
                        {
                            topicListNode = rootNode.Nodes.Add(Constants.TopicEntities, Constants.TopicEntities, EventGridEntityIconIndex, EventGridEntityIconIndex);
                            topicListNode.ContextMenuStrip = eventGridTopicsContextMenuStrip;
                            topicListNode.Tag = new NamespaceTopic();
                        }

                        var selectRoot = serviceBusTreeView.SelectedNode != rootNode;
                        topicListNode.Text = string.IsNullOrWhiteSpace(FilterExpressionHelper.TopicFilterExpression)
                            ? Constants.TopicEntities
                            : FilteredTopicEntities;
                        eventGridSubscriptionLoads.Reset();
                        topicListNode.Nodes.Clear();

                        foreach (var topic in topics)
                        {
                            if (!string.IsNullOrWhiteSpace(topic.Data.Name))
                            {
                                var entityNode = CreateNode(topic.Data.Name, topic, topicListNode, true);
                                if (entityNode == null)
                                {
                                    continue;
                                }

                                entityNode.Nodes.Add(CreateEventGridSubscriptionsNode(topic));
                                eventGridSubscriptionLoads.Track(topic.Data.Name, entityNode);
                                topicNodes.Add(entityNode);
                            }
                        }

                        topicListNode.Expand();
                        rootNode.Expand();
                        if (selectRoot)
                        {
                            serviceBusTreeView.SelectedNode = rootNode;
                            rootNode.EnsureVisible();
                            HandleNodeMouseClick(rootNode);
                        }
                    }
                    finally
                    {
                        serviceBusTreeView.EndUpdate();
                        InvalidateTreeViewFilter();
                    }

                    foreach (var topicNode in topicNodes)
                    {
                        _ = LoadEventGridSubscriptionsAsync(topicNode);
                    }
                }
                catch (OperationCanceledException) when (refresh.IsCancellationRequested)
                {
                    // A newer refresh/connection or form close superseded this request.
                }
                catch (Exception ex)
                {
                    if (IsCurrentRefresh())
                    {
                        HandleException(ex);
                    }
                }
                finally
                {
                    if (eventGridRefresh == refresh)
                    {
                        eventGridRefresh = null;
                    }
                }

                bool IsCurrentRefresh() => !IsDisposed && !Disposing && !refresh.IsCancellationRequested
                    && eventGridRefresh == refresh && eventGridLibrary == library;
            }
        }

        private Task RefreshEventGridEventSubscriptionsAsync(string topicName)
        {
            var topicNode = eventGridSubscriptionLoads.Find(topicName);
            return topicNode == null ? Task.CompletedTask : LoadEventGridSubscriptionsAsync(topicNode, expand: true);
        }

        /// <summary>
        /// If the node is in the list of nodes that still require LazyLoading then remove the node from the list and lazy load it.
        /// </summary>
        /// <param name="node"></param>
        private void EnsureNodeHasBeenLazyLoaded(TreeNode node)
        {
            if (treeNodesToLazyLoad?.Remove(node) ?? false)
            {
                LazyLoadNode(node);
            }
        }

        /// <summary>
        /// Adds a Topic node to the
        /// </summary>
        /// <param name="entityNode">If <see cref="entityNode"/>.Tag is a <see cref="TopicDescription"/> then adds the subscriptions node,
        /// a <see cref="SubscriptionWrapper"/> node for each subscription, and an empty rules node. The <see cref="SubscriptionWrapper"/> node
        /// is added to the list of nodes to be fully lazy loaded when the subscription node is expanded.
        /// If <see cref="entityNode"/>.Tag is a <see cref="SubscriptionWrapper"/> then fully loads the rules node and its individual rules.
        /// </param>
        private void LazyLoadNode(TreeNode entityNode)
        {
            try
            {
                if (entityNode.Tag is TopicDescription)
                {
                    var topic = (TopicDescription)entityNode.Tag;
                    var subscriptions = serviceBusHelper.GetSubscriptions(topic,
                        FilterExpressionHelper.SubscriptionFilterExpression);
                    var subscriptionDescriptions =
                        subscriptions as IList<SubscriptionDescription> ?? subscriptions.ToList();
                    if ((subscriptions != null &&
                         subscriptionDescriptions.Any()) ||
                        !string.IsNullOrWhiteSpace(
                            FilterExpressionHelper.SubscriptionFilterExpression))
                    {
                        entityNode.Nodes.Clear();
                        var subscriptionsNode = entityNode.Nodes.Add(SubscriptionEntities,
                            SubscriptionEntities, SubscriptionListIconIndex,
                            SubscriptionListIconIndex);
                        subscriptionsNode.Text =
                            string.IsNullOrWhiteSpace(
                                FilterExpressionHelper.SubscriptionFilterExpression)
                                ? SubscriptionEntities
                                : FilteredSubscriptionEntities;
                        subscriptionsNode.ContextMenuStrip = subscriptionsContextMenuStrip;
                        subscriptionsNode.Tag = new SubscriptionWrapper(null, topic,
                            FilterExpressionHelper.SubscriptionFilterExpression);
                        foreach (var subscription in subscriptionDescriptions)
                        {
                            var subscriptionNode = subscriptionsNode.Nodes.Add(subscription.Name,
                                GetNameAndMessageCountText(subscription.Name, subscription.MessageCountDetails),
                                subscription.Status == EntityStatus.Active
                                    ? SubscriptionIconIndex
                                    : GreySubscriptionIconIndex,
                                subscription.Status == EntityStatus.Active
                                    ? SubscriptionIconIndex
                                    : GreySubscriptionIconIndex);
                            subscriptionNode.ContextMenuStrip = subscriptionContextMenuStrip;
                            subscriptionNode.Tag = new SubscriptionWrapper(subscription, topic);
                            // All subscription nodes have a "Rules" node, so add one so that the item appears to have children.
                            // We will Lazy Load the actual rules node if/when it is needed.
                            subscriptionNode.Nodes.Clear();
                            subscriptionNode.Nodes.Add(RuleEntities, RuleEntities, RuleListIconIndex, RuleListIconIndex);
                            WriteToLog(
                                string.Format(CultureInfo.CurrentCulture,
                                    SubscriptionRetrievedFormat, subscription.Name, topic.Path),
                                false);
                            treeNodesToLazyLoad.Add(subscriptionNode);
                            ApplyColor(subscriptionNode);
                        }
                    }
                }
                else if (entityNode.Tag is SubscriptionWrapper)
                {
                    var subscriptionWrapper = (SubscriptionWrapper)entityNode.Tag;
                    TreeNode subscriptionNode = entityNode;
                    subscriptionNode.Nodes.Clear();
                    var subscription = subscriptionWrapper.SubscriptionDescription;
                    var topic = subscriptionWrapper.TopicDescription;
                    var rules = serviceBusHelper.GetRules(subscription);
                    var ruleDescriptions = rules as RuleDescription[] ?? rules.ToArray();
                    if (rules != null &&
                        ruleDescriptions.Any())
                    {
                        subscriptionNode.Nodes.Clear();
                        var rulesNode = subscriptionNode.Nodes.Add(RuleEntities,
                            RuleEntities, RuleListIconIndex, RuleListIconIndex);
                        rulesNode.ContextMenuStrip = rulesContextMenuStrip;
                        rulesNode.Tag = new RuleWrapper(null, subscription);
                        foreach (var rule in ruleDescriptions)
                        {
                            var ruleNode = rulesNode.Nodes.Add(rule.Name, rule.Name,
                                RuleIconIndex, RuleIconIndex);
                            ruleNode.ContextMenuStrip = ruleContextMenuStrip;
                            ruleNode.Tag = new RuleWrapper(rule, subscription);
                            WriteToLog(
                                string.Format(CultureInfo.CurrentCulture,
                                    RuleRetrievedFormat, rule.Name, subscription.Name,
                                    topic.Path), false);
                        }
                    }
                    ApplyColor(subscriptionNode);
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private TreeNode CreateEventGridSubscriptionsNode(NamespaceTopicResource topic)
        {
            var filter = FilterExpressionHelper.SubscriptionFilterExpression;
            return new TreeNode(string.IsNullOrWhiteSpace(filter) ? SubscriptionEntities : FilteredSubscriptionEntities,
                EventGridEntityIconIndex, EventGridEntityIconIndex)
            {
                Name = SubscriptionEntities,
                ContextMenuStrip = eventGridSubscriptionsContextMenuStrip,
                Tag = new EventGridSubscriptionWrapper(null, topic, filter)
            };
        }

        private Task LoadEventGridSubscriptionsAsync(TreeNode entityNode, bool expand = false)
        {
            var library = eventGridLibrary;
            var treeRoot = rootNode;
            if (library == null || treeRoot == null || !(entityNode.Tag is NamespaceTopicResource topic))
            {
                return Task.CompletedTask;
            }

            return eventGridSubscriptionLoads.LoadAsync(topic.Data.Name, entityNode,
                () => !IsDisposed && !Disposing && library == eventGridLibrary && treeRoot == rootNode,
                async isCurrent =>
                {
                    var nodes = new List<TreeNode>();
                    var enumerator = library.GetEventSubscriptionsAsync(topic).GetAsyncEnumerator();
                    try
                    {
                        while (isCurrent() && await enumerator.MoveNextAsync())
                        {
                            if (!isCurrent())
                            {
                                break;
                            }

                            var subscription = enumerator.Current;
                            var node = new TreeNode(subscription.Data.Name, EventGridSubscriptionIconIndex, EventGridSubscriptionIconIndex)
                            {
                                Name = subscription.Data.Name,
                                ContextMenuStrip = eventGridSubscriptionContextMenuStrip,
                                Tag = new EventGridSubscriptionWrapper(subscription, topic)
                            };
                            ApplyColor(node);
                            nodes.Add(node);
                        }
                    }
                    finally
                    {
                        await enumerator.DisposeAsync();
                    }

                    return nodes.ToArray();
                },
                nodes =>
                {
                    var selected = serviceBusTreeView.SelectedNode;
                    serviceBusTreeView.BeginUpdate();
                    try
                    {
                        treeViewFilterHelper.UpdateUnfilteredTree(treeRoot.Nodes, filterTreeViewTextBox.Text, () =>
                        {
                            var subscriptionsNode = entityNode.Nodes[SubscriptionEntities];
                            subscriptionsNode.Nodes.Clear();
                            subscriptionsNode.Nodes.AddRange(nodes);
                            if (expand)
                            {
                                subscriptionsNode.Expand();
                            }
                        });

                        if (selected?.TreeView == serviceBusTreeView)
                        {
                            serviceBusTreeView.SelectedNode = selected;
                        }
                    }
                    finally
                    {
                        serviceBusTreeView.EndUpdate();
                    }

                    foreach (var node in nodes)
                    {
                        WriteToLog(string.Format(CultureInfo.CurrentCulture, SubscriptionRetrievedFormat, node.Text, topic.Data.Name), false);
                    }
                },
                HandleException);
        }

        private void CreateEventHubSubTree(EventHubDescription eventHub, TreeNode entityNode)
        {
            try
            {
                var partitions = GetPartitionsFromPartitionIds(eventHub);
                var partitionDescriptions = partitions as IList<PartitionDescription> ?? partitions.ToList();
                WriteToLog(string.Format(PartitionsRetrievedFormat, eventHub.PartitionCount, eventHub.Path));
                CreateEventHubConsumerGroups(eventHub, entityNode, partitionDescriptions);
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void CreateEventHubPartitions(EventHubDescription eventHub, TreeNode entityNode)
        {
            var partitions = GetPartitionsFromPartitionIds(eventHub);
            var partitionDescriptions = partitions as IList<PartitionDescription> ?? partitions.ToList();
            if (partitionDescriptions.Any())
            {
                var node = FindNode(PartitionEntities, entityNode);
                if (node != null)
                {
                    entityNode.Nodes.Remove(node);
                }
                var partitionsNode = entityNode.Nodes.Add(PartitionEntities, PartitionEntities, PartitionListIconIndex, PartitionListIconIndex);
                partitionsNode.ContextMenuStrip = partitionsContextMenuStrip;
                partitionsNode.Tag = eventHub;
                foreach (var partition in partitionDescriptions)
                {
                    CreateEventHubPartitionNode(partition, partitionsNode);
                }
                WriteToLog(string.Format(PartitionsRetrievedFormat, eventHub.PartitionCount, eventHub.Path));
            }
        }

        private void CreateEventHubConsumerGroups(EventHubDescription eventHub, TreeNode entityNode, IList<PartitionDescription> partitionDescriptions)
        {
            var consumerGroups = serviceBusHelper.GetConsumerGroups(eventHub.Path);
            var consumerGroupDescriptions = consumerGroups as IList<ConsumerGroupDescription> ?? consumerGroups.ToList();
            if (consumerGroupDescriptions.Any())
            {
                var node = FindNode(ConsumerGroupEntities, entityNode);
                if (node != null)
                {
                    entityNode.Nodes.Remove(node);
                }
                var consumerGroupsNode = entityNode.Nodes.Add(ConsumerGroupEntities, ConsumerGroupEntities, ConsumerGroupListIconIndex, ConsumerGroupListIconIndex);
                consumerGroupsNode.ContextMenuStrip = consumerGroupsContextMenuStrip;
                consumerGroupsNode.Tag = eventHub;
                foreach (var consumerGroupDescription in consumerGroupDescriptions)
                {
                    CreateEventHubConsumerGroupNode(eventHub, consumerGroupDescription, partitionDescriptions, consumerGroupsNode);
                }
                WriteToLog(string.Format(ConsumerGroupsRetrievedFormat, consumerGroupDescriptions.Count, eventHub.Path));
            }
        }

        private void CreateEventHubPartitionNode(PartitionDescription partition, TreeNode partitionsNode)
        {
            int value;
            var partitionId = int.TryParse(partition.PartitionId, out value)
                              ? string.Format(PartitionFormat, value)
                              : partition.PartitionId;
            var partitionNode = partitionsNode.Nodes.Add(partition.PartitionId,
                                                         partitionId,
                                                         PartitionIconIndex,
                                                         PartitionIconIndex);
            partitionNode.ContextMenuStrip = partitionContextMenuStrip;
            partitionNode.Tag = partition;
        }

        private TreeNode CreateEventHubConsumerGroupNode(EventHubDescription eventHub,
                                                         ConsumerGroupDescription consumerGroupDescription,
                                                         IList<PartitionDescription> partitionDescriptions,
                                                         TreeNode consumerGroupsNode)
        {
            if (consumerGroupsNode.Nodes.ContainsKey(consumerGroupDescription.Name))
            {
                return null;
            }
            var consumerGroupNode = consumerGroupsNode.Nodes.Add(consumerGroupDescription.Name,
                                                                 consumerGroupDescription.Name,
                                                                 ConsumerGroupIconIndex,
                                                                 ConsumerGroupIconIndex);
            consumerGroupNode.ContextMenuStrip = consumerGroupContextMenuStrip;
            consumerGroupNode.Tag = consumerGroupDescription;
            if (partitionDescriptions == null || !partitionDescriptions.Any())
            {
                return consumerGroupNode;
            }
            consumerGroupNode.Nodes.Clear();
            var partitionsNode = consumerGroupNode.Nodes.Add(PartitionEntities, PartitionEntities, PartitionListIconIndex, PartitionListIconIndex);
            partitionsNode.ContextMenuStrip = partitionsContextMenuStrip;
            partitionsNode.Tag = eventHub;
            foreach (var partition in partitionDescriptions)
            {
                CreateEventHubPartitionNode(partition, partitionsNode);
            }
            return consumerGroupNode;
        }

        private void ShowEventGridNamespace(EventGridNamespaceResource eventGridNamespace)
        {
            try
            {
                ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleEventGridNamespaceControl(eventGridNamespace),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void ShowQueue(QueueDescription queue, string path, bool duplicateQueue = false)
        {
            try
            {
                var configuration = TwoFilesConfiguration.Create(configFileUse, WriteToLog);
                var queueControl = ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleQueueControl(WriteToLog, serviceBusHelper, queue, path, duplicateQueue),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
                queueControl.OnCancel += MainForm_OnCancel;
                queueControl.OnRefresh += MainForm_OnRefresh;
                queueControl.OnChangeStatus += MainForm_OnChangeStatus;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void ShowTopic(TopicDescription topic, string path)
        {
            try
            {
                var topicControl = ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleTopicControl(WriteToLog, serviceBusHelper, topic, path),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
                topicControl.OnCancel += MainForm_OnCancel;
                topicControl.OnRefresh += MainForm_OnRefresh;
                topicControl.OnChangeStatus += MainForm_OnChangeStatus;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void ShowEventGridTopic(NamespaceTopicResource topic, string path)
        {
            try
            {
                ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleEventGridTopicControl(topic, namespaceTopicEndpoint?.ToString()),
                    control => control.Location = new Point(1, panelLog.HeaderHeight + 1));
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        /// <summary>
        /// Shows the subscription panel.
        /// Depending on the current state this either draws a Create, Duplicate or Read view panel.
        /// </summary>
        /// <param name="wrapper">Wrapper to </param>
        /// <param name="duplicateCurrentSubscription">If set the rendered subscription panel will be a "Duplicate" form.</param>
        private void ShowSubscription(SubscriptionWrapper wrapper, bool duplicateCurrentSubscription = false)
        {
            try
            {
                var subscriptionControl = ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleSubscriptionControl(WriteToLog, serviceBusHelper, wrapper, duplicateCurrentSubscription),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
                subscriptionControl.OnCancel += MainForm_OnCancel;
                subscriptionControl.OnRefresh += MainForm_OnRefresh;
                subscriptionControl.OnChangeStatus += MainForm_OnChangeStatus;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void ShowEventGridSubscription(EventGridSubscriptionWrapper subscription)
        {
            try
            {
                ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleEventGridSubscriptionControl(WriteToLog, subscription, eventGridLibrary),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void ShowRelay(RelayDescription relayService, string path)
        {
            try
            {
                var relayServiceControl = ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleRelayControl(WriteToLog, serviceBusHelper, relayService, path),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
                relayServiceControl.OnCancel += MainForm_OnCancel;
                relayServiceControl.OnRefresh += MainForm_OnRefresh;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void ShowRule(RuleWrapper wrapper, bool? isFirstRule)
        {
            try
            {
                var ruleControl = ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleRuleControl(WriteToLog, serviceBusHelper, wrapper, isFirstRule),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
                ruleControl.OnCancel += MainForm_OnCancel;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void ShowEventHub(EventHubDescription eventHub)
        {
            try
            {
                var eventHubControl = ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleEventHubControl(WriteToLog, serviceBusHelper, eventHub),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
                eventHubControl.OnCancel += MainForm_OnCancel;
                eventHubControl.OnRefresh += MainForm_OnRefresh;
                eventHubControl.OnChangeStatus += MainForm_OnChangeStatus;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        internal static PartitionDescription ReadPartitionNode(TreeNode node,
            Func<string, string, string, PartitionDescription> readPartition)
        {
            var identity = (PartitionDescription)node.Tag;
            var group = node.Parent?.Parent?.Tag as ConsumerGroupDescription;
            return readPartition(identity.EventHubPath, group?.Name, identity.PartitionId);
        }

        private void ShowPartition(PartitionDescription partition)
        {
            try
            {
                var partitionControl = ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandlePartitionControl(WriteToLog, serviceBusHelper, partition),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
                partitionControl.OnRefresh += MainForm_OnRefresh;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void ShowConsumerGroup(ConsumerGroupDescription notificationHub, string eventHubname)
        {
            try
            {
                var notificationHubControl = ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleConsumerGroupControl(WriteToLog, serviceBusHelper, notificationHub, eventHubname),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
                notificationHubControl.OnCancel += MainForm_OnCancel;
                notificationHubControl.OnRefresh += MainForm_OnRefresh;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void ShowNotificationHub(NotificationHubDescription notificationHub)
        {
            try
            {
                var notificationHubControl = ThemeManager.ReplaceHostedContent(
                    panelMain,
                    () => new HandleNotificationHubControl(WriteToLog, serviceBusHelper, notificationHub),
                    control =>
                    {
                        control.Location = new Point(1, panelLog.HeaderHeight + 1);
                        SetControlSize(control);
                    });
                notificationHubControl.OnCancel += MainForm_OnCancel;
                notificationHubControl.OnRefresh += MainForm_OnRefresh;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void TestQueue(QueueDescription queueDescription, bool sdi)
        {
            if (sdi)
            {
                try
                {
                    var queueControl = ThemeManager.ReplaceHostedContent(
                        panelMain,
                        () => new TestQueueControl(this,
                                                   WriteToLog,
                                                   stopLog: null,
                                                   startLog: null,
                                                   serviceBusHelper,
                                                   queueDescription),
                        control =>
                        {
                            control.Location = new Point(1, panelLog.HeaderHeight + 1);
                            SetControlSize(control);
                        });
                    queueControl.OnCancel += MainForm_OnCancel;
                }
                catch (Exception ex)
                {
                    HandleException(ex);
                }
            }
            else
            {
                var form = new ContainerForm(serviceBusHelper, this, FormTypeEnum.Test, queueDescription);
                form.Show();
            }
        }

        private void TestTopic(TopicDescription topicDescription, List<SubscriptionDescription> subscriptionList, bool sdi)
        {
            if (sdi)
            {
                try
                {
                    var topicControl = ThemeManager.ReplaceHostedContent(
                        panelMain,
                        () => new TestTopicControl(this,
                                                   WriteToLog,
                                                   stopLog: null,
                                                   startLog: null,
                                                   serviceBusHelper,
                                                   topicDescription,
                                                   subscriptionList),
                        control =>
                        {
                            control.Location = new Point(1, panelLog.HeaderHeight + 1);
                            SetControlSize(control);
                        });
                    topicControl.OnCancel += MainForm_OnCancel;
                }
                catch (Exception ex)
                {
                    HandleException(ex);
                }
            }
            else
            {
                var form = new ContainerForm(serviceBusHelper, this, FormTypeEnum.Test, topicDescription, subscriptionList);
                form.Show();
            }
        }

        private void TestSubscription(SubscriptionWrapper subscriptionWrapper, bool sdi)
        {
            if (sdi)
            {
                try
                {
                    var subscriptionControl = ThemeManager.ReplaceHostedContent(
                        panelMain,
                        () => new TestSubscriptionControl(this,
                                                          WriteToLog,
                                                          stopLog: null,
                                                          startLog: null,
                                                          serviceBusHelper,
                                                          subscriptionWrapper),
                        control =>
                        {
                            control.Location = new Point(1, panelLog.HeaderHeight + 1);
                            SetControlSize(control);
                        });
                    subscriptionControl.OnCancel += MainForm_OnCancel;
                }
                catch (Exception ex)
                {
                    HandleException(ex);
                }
            }
            else
            {
                var form = new ContainerForm(serviceBusHelper, this, FormTypeEnum.Test, subscriptionWrapper);
                form.Show();
            }
        }

        private void TestRelay(RelayDescription relayDescription, bool sdi)
        {
            if (sdi)
            {
                try
                {
                    var relayServiceControl = ThemeManager.ReplaceHostedContent(
                        panelMain,
                        () => new TestRelayControl(this,
                                                   WriteToLog,
                                                   StopLog,
                                                   StartLog,
                                                   relayDescription,
                                                   serviceBusHelper),
                        control =>
                        {
                            control.Location = new Point(1, panelLog.HeaderHeight + 1);
                            SetControlSize(control);
                        });
                    relayServiceControl.OnCancel += MainForm_OnCancel;
                }
                catch (Exception ex)
                {
                    HandleException(ex);
                }
            }
            else
            {
                var form = new ContainerForm(serviceBusHelper, this, relayDescription);
                form.Show();
            }
        }

        //private void TestRelay(RelayWrapper relayDescription, bool sdi)
        //{
        //    if (sdi)
        //    {
        //        TestRelayControl relayServiceControl = null;

        //        try
        //        {
        //            panelMain.SuspendDrawing();
        //            foreach (var userControl in panelMain.Controls.OfType<UserControl>())
        //            {
        //                userControl.Dispose();
        //            }
        //            panelMain.Controls.Clear();
        //            panelMain.BackColor = SystemColors.GradientInactiveCaption;
        //            relayServiceControl = new TestRelayControl(this,
        //                                                              WriteToLog,
        //                                                              StopLog,
        //                                                              StartLog,
        //                                                              relayDescription,
        //                                                              serviceBusHelper);
        //            relayServiceControl.SuspendDrawing();
        //            relayServiceControl.Location = new Point(1, panelLog.HeaderHeight + 1);
        //            panelMain.Controls.Add(relayServiceControl);
        //            SetControlSize(relayServiceControl);
        //            relayServiceControl.OnCancel += MainForm_OnCancel;
        //        }
        //        catch (Exception ex)
        //        {
        //            HandleException(ex);
        //        }
        //        finally
        //        {
        //            panelMain.ResumeDrawing();
        //            if (relayServiceControl != null)
        //            {
        //                relayServiceControl.ResumeDrawing();
        //            }
        //        }
        //    }
        //}

        internal static void WriteExportAtomically(string path, string xml)
        {
            var destination = Path.GetFullPath(path);
            var temporary = Path.Combine(Path.GetDirectoryName(destination), ".sbe-export-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temporary, xml, new UTF8Encoding(false));
                if (File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        internal static async Task<string> PrepareAndSaveExportAsync(Func<Task<string>> prepare, Func<string, string> save)
        {
            // Do not select, truncate or replace the destination until the complete export exists.
            var xml = await prepare();
            return save(xml);
        }

        private async void ExportEntities(List<IExtensibleDataObject> list, string entityName, string entityType)
        {
            try
            {
                var savedFile = await PrepareAndSaveExportAsync(() => serviceBusHelper.ExportEntities(list), xml =>
                {
                    var path = entityType == null ?
                        CreateFileName(string.Format(EntitiesFileNameFormat, serviceBusHelper.Namespace, entityName)) :
                        CreateFileName(string.Format(EntityFileNameFormat, serviceBusHelper.Namespace, entityName, entityType));
                    return SaveEntityToFile(xml, path);
                });
                if (savedFile != null) WriteToLog(string.Format(EntitiesExported, savedFile));
            }
            catch (Exception ex) { HandleException(ex); }
        }

        private void copyStringToClipboard(string str)
        {
            using (var form = new ClipboardForm(str))
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    Clipboard.SetText(str);
                }
            }
        }

        private void copyNamespaceUrlMenuItem_Click(object sender, EventArgs e)
        {
            Uri uri = serviceBusHelper.NamespaceUri;
            if (uri == null)
            {
                return;
            }
            var prettyUri = uri.AbsoluteUri[uri.AbsoluteUri.Length - 1] == '/'
                          ? uri.AbsoluteUri.Substring(0, uri.AbsoluteUri.Length - 1)
                          : uri.AbsoluteUri;
            copyStringToClipboard(prettyUri);
        }

        private void copyConnectionStringMenuItem_Click(object sender, EventArgs e)
        {
            var connectionString = serviceBusHelper.ConnectionString;
            if (connectionString == null)
            {
                return;
            }
            copyStringToClipboard(connectionString);
        }

        private void copyEntityUrl_Click(object sender, EventArgs e)
        {
            if (sender is ToolStripMenuItem &&
                serviceBusHelper != null)
            {
                var toolStripMenuItem = sender as ToolStripMenuItem;
                Uri uri = null;
                switch (toolStripMenuItem.Name)
                {
                    case "copyQueueUrlMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                        {
                            uri = serviceBusHelper.GetQueueUri(((QueueDescription)serviceBusTreeView.SelectedNode.Tag).Path);
                        }
                        break;
                    case "copyQueueDeadletterQueueUrlMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                        {
                            uri = serviceBusHelper.GetQueueDeadLetterQueueUri(((QueueDescription)serviceBusTreeView.SelectedNode.Tag).Path);
                        }
                        break;
                    case "copyTopicUrlMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is TopicDescription)
                        {
                            uri = serviceBusHelper.GetTopicUri(((TopicDescription)serviceBusTreeView.SelectedNode.Tag).Path);
                        }
                        break;
                    case "copyRelayUrlMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is RelayDescription)
                        {
                            uri = serviceBusHelper.GetRelayUri((RelayDescription)serviceBusTreeView.SelectedNode.Tag);
                        }
                        //if (serviceBusTreeView.SelectedNode != null &&
                        //    serviceBusTreeView.SelectedNode.Tag is RelayWrapper)
                        //{
                        //    var wrapper = serviceBusTreeView.SelectedNode.Tag as RelayWrapper;
                        //    if (wrapper.Uri != null)
                        //    {
                        //        uri = wrapper.Uri;
                        //    }
                        //}
                        break;
                    case "copySubscriptionUrlMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                        {
                            var wrapper = serviceBusTreeView.SelectedNode.Tag as SubscriptionWrapper;
                            if (wrapper.SubscriptionDescription != null)
                            {
                                uri =
                                    serviceBusHelper.GetSubscriptionUri(wrapper.SubscriptionDescription.TopicPath,
                                                                        wrapper.SubscriptionDescription.Name);
                            }
                        }
                        break;
                    case "copySubscriptionDeadletterSubscriptionUrlMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                        {
                            var wrapper = serviceBusTreeView.SelectedNode.Tag as SubscriptionWrapper;
                            if (wrapper.SubscriptionDescription != null)
                            {
                                uri =
                                    serviceBusHelper.GetSubscriptionDeadLetterQueueUri(wrapper.SubscriptionDescription.TopicPath,
                                                                                       wrapper.SubscriptionDescription.Name);
                            }
                        }
                        break;
                    case "copyUrlNotificationHubMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is NotificationHubDescription)
                        {
                            uri = serviceBusHelper.GetNotificationHubUri(((NotificationHubDescription)serviceBusTreeView.SelectedNode.Tag).Path);
                        }
                        break;
                    case "copyEventHubUrlMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is EventHubDescription)
                        {
                            uri = serviceBusHelper.GetEventHubUri(((EventHubDescription)serviceBusTreeView.SelectedNode.Tag).Path);
                        }
                        break;
                    case "copyConsumerGroupUrlMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is ConsumerGroupDescription)
                        {
                            var notificationHubDescription = serviceBusTreeView.SelectedNode.Tag as ConsumerGroupDescription;
                            uri = serviceBusHelper.GetConsumerGroupUri(notificationHubDescription.EventHubPath, notificationHubDescription.Name);
                        }
                        break;
                    case "copyPartitionUrlMenuItem":
                        if (serviceBusTreeView.SelectedNode != null &&
                            serviceBusTreeView.SelectedNode.Tag is PartitionDescription)
                        {
                            var partitionDescription = serviceBusTreeView.SelectedNode.Tag as PartitionDescription;
                            var node = serviceBusTreeView.SelectedNode.Parent.Parent;
                            if (node != null && node.Tag is ConsumerGroupDescription)
                            {
                                var notificationHubDescription = node.Tag as ConsumerGroupDescription;
                                uri = serviceBusHelper.GetPartitionUri(partitionDescription.EventHubPath, notificationHubDescription.Name, partitionDescription.PartitionId);
                            }
                        }
                        break;
                }
                if (uri != null &&
                    !string.IsNullOrWhiteSpace(uri.AbsoluteUri))
                {
                    var url = uri.AbsoluteUri[uri.AbsoluteUri.Length - 1] == '/'
                                  ? uri.AbsoluteUri.Substring(0, uri.AbsoluteUri.Length - 1)
                                  : uri.AbsoluteUri;
                    using (var form = new ClipboardForm(url))
                    {
                        if (form.ShowDialog() == DialogResult.OK)
                        {
                            Clipboard.SetText(url);
                        }
                    }
                }
            }
        }

        private List<ToolStripItem> CloneItems(ToolStripItemCollection collection)
        {
            UpdateRenameAvailability();
            var list = new List<ToolStripItem>();
            if (collection == null)
            {
                return list;
            }
            list.Add(new ToolStripSeparator());
            var enumerable = collection.Cast<ToolStripItem>();
            foreach (var toolStripItem in enumerable)
            {
                if (toolStripItem is ToolStripSeparator)
                {
                    list.Add(new ToolStripSeparator());
                }
                else
                {
                    var toolStripMenuItem = toolStripItem as ToolStripMenuItem;
                    if (toolStripMenuItem == null)
                    {
                        continue;
                    }
                    var item = new ToolStripMenuItem
                    {
                        Name = toolStripMenuItem.Name,
                        Enabled = toolStripMenuItem.Enabled,
                        Size = toolStripMenuItem.Size,
                        Text = toolStripMenuItem.Text,
                        ToolTipText = toolStripMenuItem.ToolTipText,
                        ShortcutKeys = toolStripMenuItem.ShortcutKeys,
                        ShortcutKeyDisplayString = toolStripMenuItem.ShortcutKeyDisplayString,
                        ShowShortcutKeys = toolStripMenuItem.ShowShortcutKeys
                    };
                    var events = (EventHandlerList)eventsPropertyInfo.GetValue(toolStripMenuItem, null);
                    var secret = eventClickFieldInfo.GetValue(null);
                    var handlers = events[secret];
                    events = (EventHandlerList)eventsPropertyInfo.GetValue(item, null);
                    events.AddHandler(secret, handlers);
                    list.Add(item);
                }
            }
            return list;
        }

        private void AddImportAndSeparatorMenuItems(ICollection<ToolStripItem> list)
        {
            if (list == null)
            {
                return;
            }
            if (list.Count > 0)
            {
                list.Add(new ToolStripSeparator());
            }
            var item = new ToolStripMenuItem
            {
                Name = ImportToolStripMenuItemName,
                Size = new Size(154, 22),
                Text = ImportToolStripMenuItemText,
                ToolTipText = ImportToolStripMenuItemToolTipText
            };

            item.Click += importEntity_Click;
            list.Add(item);
        }

        private static string CreateFileName(string text)
        {
            // Check for empty string.
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }
            // Return char and concat substring.
            var parts = text.Split('.');

            return $"{CultureInfo.CurrentCulture.TextInfo.ToTitleCase(parts[0].Replace(' ', '_').Replace('/', '_'))}.{parts[1]}";
        }

        private void DeleteNode(string path, TreeNode node)
        {
            if (string.IsNullOrWhiteSpace(path) || node == null)
            {
                return;
            }
            var segments = path.Split('/');
            if (segments.Length > 1)
            {
                var index = path.IndexOf('/');
                if (index >= 0 &&
                    !string.IsNullOrWhiteSpace(segments[0]) &&
                    node.Nodes.ContainsKey(segments[0]))
                {
                    var entityNode = node.Nodes[segments[0]];
                    DeleteNode(path.Substring(index + 1), entityNode);
                    if (entityNode.Nodes.Count == 0)
                    {
                        node.Nodes.RemoveByKey(segments[0]);
                    }
                }
            }
            else
            {
                if (node.Nodes.ContainsKey(path))
                {
                    node.Nodes.RemoveByKey(path);
                }
            }
        }

        private TreeNode FindNode(string path, TreeNode node)
        {
            if (string.IsNullOrWhiteSpace(path) || node == null)
            {
                return null;
            }
            var segments = path.Split('/');
            if (segments.Length > 1)
            {
                var index = path.IndexOf('/');
                if (index >= 0 &&
                    !string.IsNullOrWhiteSpace(segments[0]) &&
                    node.Nodes.ContainsKey(segments[0]))
                {
                    var entityNode = node.Nodes[segments[0]];
                    return FindNode(path.Substring(index + 1), entityNode);
                }
            }
            else
            {
                if (node.Nodes.ContainsKey(path))
                {
                    return node.Nodes[path];
                }
            }
            return null;
        }

        private TreeNode CreateNode(string path,
                                    object tag,
                                    TreeNode node,
                                    bool log)
        {
            if (string.IsNullOrWhiteSpace(path) || node == null)
            {
                return null;
            }
            var segments = path.Split('/');
            var entityNode = node;
            var currentUrl = serviceBusHelper.NamespaceUri?.AbsoluteUri;
            for (var i = 0; i < segments.Length; i++)
            {
                if (i < segments.Length - 1)
                {
                    currentUrl = currentUrl[currentUrl.Length - 1] == '/' ?
                                 currentUrl + segments[i] :
                                 string.Format(UrlSegmentFormat, currentUrl, segments[i]);
                }
                if (entityNode.Nodes.ContainsKey(segments[i]))
                {
                    entityNode = entityNode.Nodes[segments[i]];
                }
                else
                {
                    if (i < segments.Length - 1)
                    {
                        entityNode = entityNode.Nodes.Add(segments[i],
                                                          segments[i],
                                                          UrlSegmentIconIndex,
                                                          UrlSegmentIconIndex);
                        var entityType = EntityType.Queue;
                        if (tag is QueueDescription)
                        {
                            entityNode.ContextMenuStrip = queueFolderContextMenuStrip;
                        }
                        if (tag is TopicDescription)
                        {
                            entityNode.ContextMenuStrip = topicFolderContextMenuStrip;
                            entityType = EntityType.Topic;
                        }
                        if (tag is RelayDescription)
                        {
                            entityNode.ContextMenuStrip = relayServiceFolderContextMenuStrip;
                            entityType = EntityType.Relay;
                        }
                        entityNode.Tag = new UrlSegmentWrapper(entityType, new Uri(currentUrl));
                        ApplyColor(entityNode);
                    }
                    else
                    {
                        if (tag is QueueDescription)
                        {
                            var queueDescription = tag as QueueDescription;
                            entityNode = entityNode.Nodes.Add(segments[i],
                                                              GetNameAndMessageCountText(segments[i], queueDescription.MessageCountDetails),
                                                              queueDescription.Status == EntityStatus.Active ? QueueIconIndex : GreyQueueIconIndex,
                                                              queueDescription.Status == EntityStatus.Active ? QueueIconIndex : GreyQueueIconIndex);
                            entityNode.ContextMenuStrip = queueContextMenuStrip;
                            entityNode.Tag = tag;
                            ApplyColor(entityNode);

                            if (log)
                            {
                                WriteToLog(string.Format(CultureInfo.CurrentCulture, QueueRetrievedFormat, queueDescription.Path), false);
                            }
                            return entityNode;
                        }
                        if (tag is TopicDescription)
                        {
                            var topicDescription = tag as TopicDescription;
                            entityNode = entityNode.Nodes.Add(segments[i],
                                                              segments[i],
                                                              topicDescription.Status == EntityStatus.Active ? TopicIconIndex : GreyTopicIconIndex,
                                                              topicDescription.Status == EntityStatus.Active ? TopicIconIndex : GreyTopicIconIndex);
                            entityNode.ContextMenuStrip = topicContextMenuStrip;
                            entityNode.Tag = tag;
                            ApplyColor(entityNode);

                            if (log)
                            {
                                WriteToLog(string.Format(CultureInfo.CurrentCulture, TopicRetrievedFormat, topicDescription.Path), false);
                            }
                            return entityNode;
                        }
                        if (tag is RelayDescription)
                        {
                            var relayDescription = tag as RelayDescription;
                            entityNode = entityNode.Nodes.Add(segments[i],
                                                              segments[i],
                                                              RelayLeafIconIndex,
                                                              RelayLeafIconIndex);
                            entityNode.ContextMenuStrip = relayContextMenuStrip;
                            entityNode.Tag = tag;
                            ApplyColor(entityNode);

                            if (log)
                            {
                                WriteToLog(string.Format(CultureInfo.CurrentCulture, RelayRetrievedFormat, relayDescription.Path), false);
                            }
                            return entityNode;
                        }
                        if (tag is EventHubDescription)
                        {
                            var eventHubDescription = tag as EventHubDescription;
                            entityNode = entityNode.Nodes.Add(segments[i],
                                                              segments[i],
                                                              EventHubIconIndex,
                                                              EventHubIconIndex);
                            entityNode.ContextMenuStrip = eventHubContextMenuStrip;
                            entityNode.Tag = tag;
                            ApplyColor(entityNode);

                            if (log)
                            {
                                WriteToLog(string.Format(CultureInfo.CurrentCulture, EventHubRetrievedFormat, eventHubDescription.Path), false);
                            }
                            CreateEventHubSubTree(eventHubDescription, entityNode);
                            return entityNode;
                        }
                        if (tag is NotificationHubDescription)
                        {
                            var notificationHubDescription = tag as NotificationHubDescription;
                            entityNode = entityNode.Nodes.Add(segments[i],
                                                              segments[i],
                                                              NotificationHubIconIndex,
                                                              NotificationHubIconIndex);
                            entityNode.ContextMenuStrip = notificationHubContextMenuStrip;
                            entityNode.Tag = tag;
                            ApplyColor(entityNode);

                            if (log)
                            {
                                WriteToLog(string.Format(CultureInfo.CurrentCulture, NotificationHubRetrievedFormat, notificationHubDescription.Path), false);
                            }
                            return entityNode;
                        }
                        if (tag is NamespaceTopicResource)
                        {
                            var topicDescription = tag as NamespaceTopicResource;
                            entityNode = entityNode.Nodes.Add(segments[i],
                                                              segments[i],
                                                              EventGridTopicIconIndex,
                                                              EventGridTopicIconIndex);
                            entityNode.ContextMenuStrip = eventGridTopicContextMenuStrip;
                            entityNode.Tag = tag;
                            ApplyColor(entityNode);

                            if (log)
                            {
                                WriteToLog(string.Format(CultureInfo.CurrentCulture, TopicRetrievedFormat, topicDescription.Data.Name), false);
                            }

                            return entityNode;
                        }
                    }
                }
            }
            return null;
        }

        private string GetNameAndMessageCountText(string name, MessageCountDetails details)
        {
            var sb = new StringBuilder();
            sb.Append(name);
            if (showMessageCount && SelectedMessageCounts.Any())
            {
                sb.Append(" (");
                var counts = SelectedMessageCounts.Select(smc => messageCountRetriever[smc](details));
                sb.Append(string.Join(", ", counts));
                sb.Append(")");
            }
            return sb.ToString();
        }

        private void ReapplyColors(TreeNode parentNode)
        {
            if (parentNode == null)
            {
                return;
            }
            foreach (TreeNode node in parentNode.Nodes)
            {
                ApplyColor(node);
                ReapplyColors(node);
            }
        }

        private void ApplyColor(TreeNode node)
        {
            var (isLeaf, messageCountDetails) = GetColorDataFromNodeTag(node.Tag);

            if (isLeaf is bool knownLeaf)
            {
                foreach (var nodeColorInfo in NodesColors.Where(nc => nc.IsLeaf == knownLeaf))
                {
                    if (ShouldApplyColorToNode(node, nodeColorInfo, messageCountDetails))
                    {
                        node.ForeColor = nodeColorInfo.Color;
                        return;
                    }
                }
            }
            node.ForeColor = Color.Empty;
        }

        // An unknown tag has no color rule category and keeps the default foreground.
        internal static (bool? IsLeaf, MessageCountDetails MessageCountDetails) GetColorDataFromNodeTag(object tag)
        {
            return tag switch
            {
                null => (false, null), // Root node has no tag
                ServiceBusEntityInfo entityDescription => entityDescription switch
                {
                    QueueDescription queueDescription => (true, queueDescription.MessageCountDetails),
                    TopicDescription topicDescription => (true, topicDescription.MessageCountDetails),
                    SubscriptionDescription subscriptionDescription => (true, subscriptionDescription.MessageCountDetails),
                    _ => (true, null),
                },
                EntityDescription _ => (true, null),
                NotificationHubDescription _ => (true, null),
                SubscriptionWrapper subscriptionWrapper => (true, subscriptionWrapper.SubscriptionDescription?.MessageCountDetails ?? subscriptionWrapper.TopicDescription?.MessageCountDetails),
                RuleWrapper ruleWrapper => (true, ruleWrapper.SubscriptionDescription.MessageCountDetails),
                UrlSegmentWrapper _ => (false, null),
                EventGridNamespaceResource _ => (false, null),
                NamespaceTopic _ => (false, null),
                NamespaceTopicResource _ => (true, null),
                // Preserve existing leaf-rule behavior for both kinds of Subscriptions folder.
                EventGridSubscriptionWrapper _ => (true, null),
                _ => (null, null)
            };
        }

        static bool ShouldApplyColorToNode(TreeNode node, NodeColorInfo nodeColorInfo, MessageCountDetails messageCountDetails)
        {
            if (!Regex.IsMatch(node.Name, nodeColorInfo.Text ?? string.Empty))
            {
                return false;
            }

            // If no message count details given, color is based on text match only
            if (messageCountDetails == null)
            {
                return true;
            }

            return ThresholdExceeded(nodeColorInfo.ActiveMessageCountThreshold, messageCountDetails.ActiveMessageCount)
                   || ThresholdExceeded(nodeColorInfo.DeadLetterCountThreshold, messageCountDetails.DeadLetterMessageCount)
                   || ThresholdExceeded(nodeColorInfo.ScheduledMessageCount, messageCountDetails.ScheduledMessageCount)
                   || ThresholdExceeded(nodeColorInfo.TransferMessageCountThreshold, messageCountDetails.TransferMessageCount)
                   || ThresholdExceeded(nodeColorInfo.TransferDeadLetterMessageCountThreshold, messageCountDetails.TransferDeadLetterMessageCount);

            bool ThresholdExceeded(long? threshold, long value)
            {
                return threshold.HasValue && value > threshold.Value;
            }
        }

        private static void GetQueueList(ICollection<string> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as QueueDescription;
            if (tag != null)
            {
                list.Add(tag.Path);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetQueueList(list, node.Nodes[i]);
            }
        }

        private static void GetQueueList(ICollection<IExtensibleDataObject> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as QueueDescription;
            if (tag != null)
            {
                list.Add(tag);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetQueueList(list, node.Nodes[i]);
            }
        }

        private static void GetTopicList(ICollection<string> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as TopicDescription;
            if (tag != null)
            {
                list.Add(tag.Path);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetTopicList(list, node.Nodes[i]);
            }
        }

        private static void GetTopicList(ICollection<IExtensibleDataObject> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as TopicDescription;
            if (tag != null)
            {
                list.Add(tag);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetTopicList(list, node.Nodes[i]);
            }
        }

        private static void GetRelayList(ICollection<string> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as RelayDescription;
            if (tag != null)
            {
                list.Add(tag.Path);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetRelayList(list, node.Nodes[i]);
            }
        }

        private static void GetRelayList(ICollection<IExtensibleDataObject> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as RelayDescription;
            if (tag != null)
            {
                list.Add(tag);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetRelayList(list, node.Nodes[i]);
            }
        }

        private static void GetEventHubList(ICollection<string> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as EventHubDescription;
            if (tag != null)
            {
                list.Add(tag.Path);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetEventHubList(list, node.Nodes[i]);
            }
        }

        private static void GetEventHubList(ICollection<IExtensibleDataObject> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as EventHubDescription;
            if (tag != null)
            {
                list.Add(tag);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetEventHubList(list, node.Nodes[i]);
            }
        }

        private static void GetConsumerGroupList(ICollection<string> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as ConsumerGroupDescription;
            if (tag != null)
            {
                list.Add(tag.Name);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetConsumerGroupList(list, node.Nodes[i]);
            }
        }

        private static void GetNotificationHubList(ICollection<string> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as NotificationHubDescription;
            if (tag != null)
            {
                list.Add(tag.Path);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetNotificationHubList(list, node.Nodes[i]);
            }
        }

        private static void GetNotificationHubList(ICollection<IExtensibleDataObject> list, TreeNode node)
        {
            if (node == null)
            {
                return;
            }
            var tag = node.Tag as NotificationHubDescription;
            if (tag != null)
            {
                list.Add(tag);
                return;
            }
            for (var i = 0; i < node.Nodes.Count; i++)
            {
                GetNotificationHubList(list, node.Nodes[i]);
            }
        }

        private static string FormatAbsolutePathForEdit(Uri uri)
        {
            if (uri == null)
            {
                return string.Empty;
            }
            var url = uri.AbsolutePath;
            if (url[0] == '/')
            {
                if (url.Length == 1)
                {
                    return string.Empty;
                }
                // ReSharper disable RedundantIfElseBlock
                else
                // ReSharper restore RedundantIfElseBlock
                {
                    url = url.Substring(1);
                }
            }
            if (url[url.Length - 1] != '/')
            {
                url += '/';
            }
            return url;
        }

        private static string FormatAbsolutePathForExport(Uri uri)
        {
            if (uri == null ||
                string.IsNullOrWhiteSpace(uri.AbsolutePath))
            {
                return string.Empty;
            }
            var url = uri.AbsolutePath;
            if (url[0] == '/')
            {
                if (url.Length == 1)
                {
                    return string.Empty;
                }
                // ReSharper disable RedundantIfElseBlock
                else
                // ReSharper restore RedundantIfElseBlock
                {
                    url = url.Substring(1);
                }
            }
            return CultureInfo.CurrentCulture.TextInfo.ToTitleCase(url.Split('/').Aggregate((left, right) => left + '_' + right));
        }


        private void receiveMessages_Click(object sender, EventArgs e)
        {
            try
            {
                Cursor.Current = Cursors.WaitCursor;
                if (serviceBusTreeView.SelectedNode == null)
                {
                    return;
                }
                // queue purge was requested
                var view = sender as TreeView;
                if (view != null)
                {
                    var queueControl = panelMain.Controls[0] as HandleQueueControl;
                    if (queueControl != null)
                    {
                        var queueDescription = view.SelectedNode.Tag as QueueDescription;
                        if (queueDescription != null)
                        {
                            queueControl.PurgeMessages(Convert.ToInt32(queueDescription.MessageCount));
                        }
                        return;
                    }
                }

                var text = ((ToolStripMenuItem)sender).Text;
                var deadletter = string.Compare(text, queueReceiveDeadletterQueueMessagesMenuItem.Text, StringComparison.OrdinalIgnoreCase) == 0 ||
                                 string.Compare(text, subscriptionReceiveDeadletterQueueMessagesMenuItem.Text, StringComparison.OrdinalIgnoreCase) == 0;

                var transferDeadletter = string.Compare(text, queueReceiveTransferDeadletterQueueMessagesMenuItem.Text, StringComparison.OrdinalIgnoreCase) == 0 ||
                                         string.Compare(text, subscriptionReceiveTransferDeadletterQueueMessagesMenuItem.Text, StringComparison.OrdinalIgnoreCase) == 0;

                // Queue Node
                if (serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                {
                    var control = panelMain.Controls[0] as HandleQueueControl;
                    if (control != null)
                    {
                        if (deadletter)
                        {
                            control.GetDeadletterMessages();
                        }
                        else if (transferDeadletter)
                        {
                            control.GetTransferDeadletterMessages();
                        }
                        else
                        {
                            control.GetMessages();
                        }
                    }
                }

                // Subscription Node
                if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                {
                    var control = panelMain.Controls[0] as HandleSubscriptionControl;
                    if (control != null)
                    {
                        if (deadletter)
                        {
                            control.GetDeadletterMessages();
                        }
                        else if (transferDeadletter)
                        {
                            control.GetTransferDeadletterMessages();
                        }
                        else
                        {
                            control.GetMessages();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                Cursor.Current = Cursors.Default;
            }
        }

        private void sendMessage_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode != null)
                {
                    ContainerForm form = null;
                    if (serviceBusTreeView.SelectedNode.Tag == null)
                    {
                        return;
                    }
                    // Queue Node
                    if (serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                    {
                        var queueDescription = serviceBusTreeView.SelectedNode.Tag as QueueDescription;
                        form = new ContainerForm(serviceBusHelper, this, FormTypeEnum.Send, queueDescription);
                    }

                    // Topic Node
                    if (serviceBusTreeView.SelectedNode.Tag is TopicDescription)
                    {
                        var topicDescription = serviceBusTreeView.SelectedNode.Tag as TopicDescription;
                        var subscriptionList = new List<SubscriptionDescription>();
                        if (serviceBusTreeView.SelectedNode.Nodes.ContainsKey(SubscriptionEntities))
                        {
                            var subscriptionsNode = serviceBusTreeView.SelectedNode.Nodes[SubscriptionEntities];
                            if (subscriptionsNode != null &&
                                subscriptionsNode.Nodes.Count > 0)
                            {
                                for (var i = 0; i < subscriptionsNode.Nodes.Count; i++)
                                {
                                    var wrapper = subscriptionsNode.Nodes[i].Tag as SubscriptionWrapper;
                                    if (wrapper != null &&
                                        wrapper.SubscriptionDescription != null)
                                    {
                                        subscriptionList.Add(wrapper.SubscriptionDescription);
                                    }
                                }
                            }
                        }

                        form = new ContainerForm(serviceBusHelper, this, FormTypeEnum.Send, topicDescription, subscriptionList);
                    }

                    // EventHub Node
                    if (serviceBusTreeView.SelectedNode.Tag is EventHubDescription)
                    {
                        var eventHubDescription = serviceBusTreeView.SelectedNode.Tag as EventHubDescription;
                        form = new ContainerForm(serviceBusHelper, this, eventHubDescription);
                    }

                    // Event Hub Partition
                    if (serviceBusTreeView.SelectedNode.Tag is PartitionDescription)
                    {
                        var partitionDescription = serviceBusTreeView.SelectedNode.Tag as PartitionDescription;
                        try
                        {
                            var eventHubNode = serviceBusTreeView.SelectedNode.Parent.Parent.Parent.Parent;
                            if (eventHubNode != null && eventHubNode.Tag is EventHubDescription)
                            {
                                var eventHubDescription = eventHubNode.Tag as EventHubDescription;
                                form = new ContainerForm(serviceBusHelper, this, eventHubDescription, partitionDescription);
                            }
                        }
                        // ReSharper disable once EmptyGeneralCatchClause
                        catch (Exception)
                        {
                        }
                    }

                    if (form != null)
                    {
                        form.Show();
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void publishEvent_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode != null)
                {
                    if (serviceBusTreeView.SelectedNode.Tag == null)
                    {
                        return;
                    }

                    // Event Grid Topic Node
                    var topic = serviceBusTreeView.SelectedNode.Tag as NamespaceTopicResource;

                    using (var eventForm = new PublishEventForm(WriteToLog))
                    {
                        if (eventForm.ShowDialog() != DialogResult.OK)
                        {
                            return;
                        }

                        await eventGridLibrary.PublishEventAsync(
                            topic.Data.Name,
                            eventForm.EventSource,
                            eventForm.EventType,
                            eventForm.EventInfo);

                        WriteToLog(string.Format(CultureInfo.CurrentCulture, EventPublishedFormat, topic.Data.Name));
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void receiveEvent_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode != null)
                {
                    if (serviceBusTreeView.SelectedNode.Tag == null)
                    {
                        return;
                    }

                    var subscription = serviceBusTreeView.SelectedNode.Tag as EventGridSubscriptionWrapper;

                    using (var eventForm = new ReceiveEventForm(WriteToLog))
                    {
                        if (eventForm.ShowDialog() != DialogResult.OK)
                        {
                            return;
                        }

                        var receivedEvents = await eventGridLibrary.ReceiveEventsAsync(
                                subscription.TopicDescription.Data.Name,
                                subscription.SubscriptionDescription.Data.Name,
                                eventForm.GetMax ? MaxEventsReceive : eventForm.EventCount);

                        if (receivedEvents == null)
                        {
                            // The library has already logged the receive failure.
                            return;
                        }

                        WriteToLog(string.Format(
                            CultureInfo.CurrentCulture,
                            receivedEvents.Details.Count == 1 ? EventsReceivedFormatSingular : EventsReceivedFormatPlural,
                            receivedEvents.Details.Count,
                            subscription.SubscriptionDescription.Data.Name));

                        var control = panelMain.Controls[0] as HandleEventGridSubscriptionControl;

                        if (control != null)
                        {
                            control.DisplayEventsReceived(receivedEvents);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void MainForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (e.CloseReason == System.Windows.Forms.CloseReason.WindowsShutDown || e.CloseReason == System.Windows.Forms.CloseReason.TaskManagerClosing)
            {
                CancelOperationsOnClose();
                ListenerShutdownCoordinator.Shared.StopForSystemShutdown(PersistOnClose, ReportCloseFailure);
                return;
            }
            if (ListenerShutdownCoordinator.Shared.CanClose) return;
            // Cancel this close synchronously; an async-void handler alone cannot delay FormClosing.
            e.Cancel = true;
            if (closeInProgress) return;
            closeInProgress = true;
            Enabled = false;
            try
            {
                CancelOperationsOnClose();
                await ListenerShutdownCoordinator.Shared.StopAndPersistAsync(PersistOnClose, ReportCloseFailure);
                // Post the second close even when all awaits completed synchronously, avoiding reentrancy.
                if (!IsDisposed) BeginInvoke(new Action(Close));
            }
            catch (Exception ex)
            {
                ReportCloseFailure(ex);
                if (!IsDisposed) Enabled = true;
            }
            finally { closeInProgress = false; }
        }

        private void CancelOperationsOnClose()
        {
            eventGridSubscriptionLoads.Reset();
            eventGridRefresh?.Cancel();
            cancellationTokenSource.Cancel(false);
        }

        private void PersistOnClose()
        {
            if (saveMessageToFile)
            {
                try { MessageAndPropertiesHelper.WriteMessage(MessageText); }
                catch (Exception ex) { ReportCloseFailure(ex); }
            }
            if (savePropertiesToFile)
            {
                try { MessageAndPropertiesHelper.WriteProperties(); }
                catch (Exception ex) { ReportCloseFailure(ex); }
            }
            if (saveCheckpointsToFile)
            {
                try { EventProcessorCheckpointHelper.WriteCheckpoints(); }
                catch (Exception ex) { ReportCloseFailure(ex); }
            }
        }

        private void ReportCloseFailure(Exception ex)
        {
            // The asynchronous log pump is already stopping; write this final diagnostic directly.
            WriteToLog("Close: " + ex.Message, false);
        }

        private async void filterEntity_Click(object sender, EventArgs e)
        {
            var queueListNode = FindNode(Constants.QueueEntities, rootNode);
            var topicListNode = FindNode(Constants.TopicEntities, rootNode);

            // Queues
            if (serviceBusTreeView.SelectedNode == queueListNode)
            {
                var previousFilter = FilterExpressionHelper.QueueFilterExpression;
                using (var form = new FilterForm(QueueEntity, FilterExpressionHelper.QueueFilterExpression))
                {
                    if (form.ShowDialog() == DialogResult.OK)
                    {
                        if (previousFilter != form.FilterExpression)
                        {
                            FilterExpressionHelper.QueueFilterExpression = form.FilterExpression;
                            await ShowEntities(EntityType.Queue);
                        }
                    }
                }
                return;
            }
            // Topics
            if (serviceBusTreeView.SelectedNode == topicListNode)
            {
                var previousFilter = FilterExpressionHelper.TopicFilterExpression;
                using (var form = new FilterForm(TopicEntity, FilterExpressionHelper.TopicFilterExpression))
                {
                    if (form.ShowDialog() == DialogResult.OK)
                    {
                        if (previousFilter != form.FilterExpression)
                        {
                            FilterExpressionHelper.TopicFilterExpression = form.FilterExpression;
                            await ShowEntities(EntityType.Topic);
                        }
                    }
                }
                return;
            }
            // Subscriptions
            if (serviceBusTreeView.SelectedNode.Text == SubscriptionEntities ||
                serviceBusTreeView.SelectedNode.Text == FilteredSubscriptionEntities)
            {
                var wrapper = serviceBusTreeView.SelectedNode.Tag as SubscriptionWrapper;
                var previousFilter = wrapper == null ? null : wrapper.Filter;
                using (var form = new FilterForm(SubscriptionEntity, previousFilter))
                {
                    if (form.ShowDialog() == DialogResult.OK)
                    {
                        if (previousFilter != form.FilterExpression)
                        {
                            if (wrapper != null)
                            {
                                wrapper.Filter = form.FilterExpression;
                            }
                            await RefreshSelectedEntity();
                        }
                    }
                }
            }
        }

        private async void getMessageSessions_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode == null ||
                    serviceBusTreeView.SelectedNode.Tag == null)
                {
                    return;
                }
                // Queue Node
                if (serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                {
                    var control = panelMain.Controls[0] as HandleQueueControl;
                    if (control != null) await control.GetMessageSessions();
                    return;
                }

                // Subscription Node
                if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                {
                    var control = panelMain.Controls[0] as HandleSubscriptionControl;
                    if (control != null) await control.GetMessageSessions();
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void getRegistrationsNotificationHubMenuItem_Click(object sender, EventArgs e)
        {
            if (!(serviceBusTreeView.SelectedNode.Tag is NotificationHubDescription))
            {
                return;
            }
            var control = panelMain.Controls[0] as HandleNotificationHubControl;
            if (control != null)
            {
                control.GetRegistrations(true, null);
            }
        }

        private void lstLog_KeyDown(object sender, KeyEventArgs e)
        {
            try
            {
                if (!e.Control || e.KeyCode != Keys.C)
                {
                    return;
                }
                var builder = new StringBuilder();
                foreach (var item in lstLog.SelectedItems)
                {
                    builder.AppendLine(item.ToString());
                }
                if (builder.Length > 0)
                {
                    Clipboard.SetText(builder.ToString());
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }








        private async void MainForm_Shown(object sender, EventArgs e)
        {
            try
            {
                Refresh();
                if (string.IsNullOrWhiteSpace(argumentName) || string.IsNullOrWhiteSpace(argumentValue))
                {
                    return;
                }
                if (string.Compare(argumentName, "/n", StringComparison.InvariantCultureIgnoreCase) == 0 ||
                    string.Compare(argumentName, "-n", StringComparison.InvariantCultureIgnoreCase) == 0)
                {
                    var item = serviceBusHelper.ServiceBusNamespaces.FirstOrDefault(s => string.Compare(s.Key, argumentValue, StringComparison.InvariantCultureIgnoreCase) == 0);
                    if (item.Key == null && item.Value == null)
                    {
                        WriteToLog(string.Format(NoNamespaceWithKeyMessageFormat, argumentValue));
                        return;
                    }
                    await OpenNamespace(item.Key, item.Value);
                }
                if (string.Compare(argumentName, "/c", StringComparison.InvariantCultureIgnoreCase) == 0 ||
                    string.Compare(argumentName, "-c", StringComparison.InvariantCultureIgnoreCase) == 0)
                {
                    var serviceBusNamespace = ServiceBusNamespace.GetServiceBusNamespace("Manual", argumentValue, StaticWriteToLog);
                    await OpenNamespace(null, serviceBusNamespace);
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void getPartitionDataMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode == null ||
                    serviceBusTreeView.SelectedNode.Tag == null)
                {
                    return;
                }

                if (serviceBusTreeView.SelectedNode.Tag is ConsumerGroupDescription)
                {
                    var control = panelMain.Controls[0] as HandleConsumerGroupControl;
                    control?.GetPartitions();
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void createIoTHubListenerMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                using (var parameterForm = new ParameterForm("IoT Hub: use the Event Hubs-compatible endpoint from Built-in endpoints",
                                                             new List<string> { "Event Hubs-compatible connection string", "Event Hub-compatible name", "Consumer Group" },
                                                             new List<string> { null, null, "$Default" },
                                                             new List<bool> { false, false, false }))
                {
                    if (parameterForm.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(parameterForm.ParameterValues[0]))
                    {
                        WriteToLog("Copy the Event Hubs-compatible connection string from IoT Hub > Built-in endpoints.");
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(parameterForm.ParameterValues[1]))
                    {
                        WriteToLog("Enter the Event Hub-compatible name from IoT Hub > Built-in endpoints (not messages/events).");
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(parameterForm.ParameterValues[2]))
                    {
                        WriteToLog("The Consumer Group parameter cannot be null.");
                        return;
                    }
                    EventHubConnectionValidation.ValidateIoTHubEndpoint(
                        parameterForm.ParameterValues[0], parameterForm.ParameterValues[1]);
                    var form = new ContainerForm(this,
                                                 parameterForm.ParameterValues[0],
                                                 parameterForm.ParameterValues[1],
                                                 parameterForm.ParameterValues[2],
                                                 true);
                    form.Show();
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void createEventHubListenerMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                using (var parameterForm = new ParameterForm("Enter Event Hub Connection String, Event Hub name and Consumer Group",
                                                             new List<string> { "Event Hub Connection String", "Event Hub Path", "Consumer Group" },
                                                             new List<string> { null, null, "$Default" },
                                                             new List<bool> { false, false, false }))
                {
                    if (parameterForm.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(parameterForm.ParameterValues[0]))
                    {
                        WriteToLog("The Event Hub Connection string parameter cannot be null.");
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(parameterForm.ParameterValues[1]))
                    {
                        WriteToLog("The Event Hub Path string parameter cannot be null.");
                        return;
                    }
                    if (string.IsNullOrWhiteSpace(parameterForm.ParameterValues[2]))
                    {
                        WriteToLog("The Consumer Group parameter cannot be null.");
                        return;
                    }
                    var form = new ContainerForm(this, parameterForm.ParameterValues[0],
                        parameterForm.ParameterValues[1], parameterForm.ParameterValues[2], false);
                    form.Show();
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void purgeMessages_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode == null)
                {
                    return;
                }

                // Queue Node
                if (serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                {
                    var control = panelMain.Controls[0] as HandleQueueControl;
                    if (control != null)
                    {
                        await control.PurgeMessagesAsync();
                    }
                }

                // Subscription Node
                if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                {
                    var control = panelMain.Controls[0] as HandleSubscriptionControl;
                    if (control != null)
                    {
                        await control.PurgeMessagesAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void purgeDeadletterQueueMessages_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode == null)
                {
                    return;
                }

                // Queue Node
                if (serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                {
                    var control = panelMain.Controls[0] as HandleQueueControl;
                    if (control != null)
                    {
                        await control.PurgeDeadletterQueueMessagesAsync();
                    }
                }

                // Subscription Node
                if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                {
                    var control = panelMain.Controls[0] as HandleSubscriptionControl;
                    if (control != null)
                    {
                        await control.PurgeDeadletterQueueMessagesAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void purgeAllMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                if (serviceBusTreeView.SelectedNode == null)
                {
                    return;
                }

                // Queue Node
                if (serviceBusTreeView.SelectedNode.Tag is QueueDescription)
                {
                    var control = panelMain.Controls[0] as HandleQueueControl;
                    if (control != null)
                    {
                        await control.PurgeAllMessagesAsync();
                    }
                }

                // Subscription Node
                if (serviceBusTreeView.SelectedNode.Tag is SubscriptionWrapper)
                {
                    var control = panelMain.Controls[0] as HandleSubscriptionControl;
                    if (control != null)
                    {
                        await control.PurgeAllMessagesAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void linkLabelNewVersionAvailable_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            using (var form = new NewVersionAvailableForm())
            {
                form.ShowDialog();
            }
        }
        #endregion

        private async void bulkPurgeAllMessagesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await this.BulkPurge(serviceBusTreeView.SelectedNode, PurgeStrategies.All);
        }

        private async void bulkPurgeMessagesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await this.BulkPurge(serviceBusTreeView.SelectedNode, PurgeStrategies.Messages);
        }

        private async void bulkPurgeDeadletterQueueMessagesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await this.BulkPurge(serviceBusTreeView.SelectedNode, PurgeStrategies.DeadletteredMessages);
        }

        private async Task BulkPurge(TreeNode treeNode, PurgeStrategies bulkPurgeStrategy)
        {
            try
            {
                if (treeNode == null)
                {
                    return;
                }

                List<SubscriptionWrapper> subscriptions = new List<SubscriptionWrapper>();
                Func<TreeNode, IEnumerable<SubscriptionWrapper>> subscriptionsExtractor = tn => tn.FirstNode?.Nodes.Cast<TreeNode>().Select(n => n.Tag as SubscriptionWrapper) ?? Enumerable.Empty<SubscriptionWrapper>();

                List<QueueDescription> queues = new List<QueueDescription>();

                string strategyDescription = ServiceBusExplorerResources.ResourceManager.GetString($"BulkPurgeStrategy_ConfirmationMessage_{bulkPurgeStrategy}");
                string deleteConfirmation = string.Empty;

                if (treeNode == FindNode(Constants.TopicEntities, rootNode)
                    || (treeNode.Tag is UrlSegmentWrapper && (treeNode.Tag as UrlSegmentWrapper).EntityType == EntityType.Topic))
                {
                    deleteConfirmation = $"Are you sure you want to purge {strategyDescription} from all topics{(treeNode.Tag is UrlSegmentWrapper ? " in this folder" : string.Empty)}?";

                    List<TreeNode> topicTreeNodes = new List<TreeNode>();
                    this.FindTopicsNodesRecursive(topicTreeNodes, treeNode);

                    subscriptions.AddRange(topicTreeNodes.SelectMany(subscriptionsExtractor));
                }
                else if (treeNode == FindNode(Constants.QueueEntities, rootNode)
                    || (treeNode.Tag is UrlSegmentWrapper && (treeNode.Tag as UrlSegmentWrapper).EntityType == EntityType.Queue))
                {
                    deleteConfirmation = $"Are you sure you want to purge {strategyDescription} from all queues{(treeNode.Tag is UrlSegmentWrapper ? " in this folder" : string.Empty)}?";
                    this.FindQueuesRecursive(queues, treeNode);
                }
                else if (treeNode.Tag is TopicDescription)
                {
                    deleteConfirmation = $"Are you sure you want to purge {strategyDescription} from the topic {treeNode.Text}?";
                    subscriptions.AddRange(subscriptionsExtractor(treeNode));
                }

                if (!subscriptions.Any() && !queues.Any())
                {
                    return;
                }

                if (!DeleteForm.ShowAndWaitUserConfirmation(this, deleteConfirmation))
                {
                    return;
                }

                if (subscriptions.Any())
                {
                    TopicSubscriptionServiceBusPurger purger = new TopicSubscriptionServiceBusPurger(this.serviceBusHelper.GetServiceBusHelper2());
                    purger.PurgeFailed += (o, e) => this.HandleException(e.Exception);
                    purger.PurgeCompleted += (o, e) => this.WriteToLog($"[{e.TotalMessagesPurged}] messages have been purged from the{(e.IsDeadLetterQueue ? " dead-letter queue of the" : "")} [{e.EntityPath}] subscription in [{e.ElapsedMilliseconds / 1000}] seconds.");
                    await purger.Purge(bulkPurgeStrategy, await this.serviceBusHelper.GetSubscriptionProperties(subscriptions));
                }
                if (queues.Any())
                {
                    QueueServiceBusPurger purger = new QueueServiceBusPurger(this.serviceBusHelper.GetServiceBusHelper2());
                    purger.PurgeFailed += (o, e) => this.HandleException(e.Exception);
                    purger.PurgeCompleted += (o, e) => this.WriteToLog($"[{e.TotalMessagesPurged}] messages have been purged from the{(e.IsDeadLetterQueue ? " dead-letter queue of the" : "")} [{e.EntityPath}] queue in [{e.ElapsedMilliseconds / 1000}] seconds.");
                    await purger.Purge(bulkPurgeStrategy, await this.serviceBusHelper.GetQueueProperties(queues));
                }

                await RefreshSelectedEntity();
            }
            catch (Exception ex)
            {
                this.HandleException(ex);
            }
        }

        private void FindQueuesRecursive(List<QueueDescription> queues, TreeNode parent)
        {
            foreach (TreeNode child in parent.Nodes)
            {
                if (child.Tag is QueueDescription)
                    queues.Add(child.Tag as QueueDescription);
                else if (child.Tag is UrlSegmentWrapper)
                    this.FindQueuesRecursive(queues, child);
            }
        }

        private void FindTopicsNodesRecursive(List<TreeNode> topicNodes, TreeNode parent)
        {
            foreach (TreeNode child in parent.Nodes)
            {
                if (child.Tag is TopicDescription)
                    topicNodes.Add(child);
                else if (child.Tag is UrlSegmentWrapper)
                    this.FindTopicsNodesRecursive(topicNodes, child);
            }
        }

        #region Keyboard Shortcuts

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F))
            {
                if (GetFocusedControl(this) is FastColoredTextBoxNS.FastColoredTextBox)
                {
                    return base.ProcessCmdKey(ref msg, keyData);
                }
                filterTreeViewTextBox.Focus();
                filterTreeViewTextBox.SelectAll();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private static Control GetFocusedControl(Control control)
        {
            if (control is ContainerControl cc && cc.ActiveControl != null)
                return GetFocusedControl(cc.ActiveControl);
            return control;
        }

        #endregion

        #region TreeView Filter

        private void filterTreeViewTextBox_TextChanged(object sender, EventArgs e)
        {
            clearFilterButton.Visible = filterTreeViewTextBox.Text.Length > 0;
            filterDebounceTimer.Stop();
            filterDebounceTimer.Start();
        }


        private void ApplyTreeViewFilter(string filterText)
        {
            if (rootNode == null) return;

            serviceBusTreeView.BeginUpdate();
            try
            {
                treeViewFilterHelper.ApplyFilter(rootNode.Nodes, filterText);
                rootNode.Expand();
            }
            finally
            {
                serviceBusTreeView.EndUpdate();
            }
            dashboardControl.ApplyFilter(filterText);
        }

        private void InvalidateTreeViewFilter()
        {
            treeViewFilterHelper.Clear();
            if (!string.IsNullOrWhiteSpace(filterTreeViewTextBox.Text))
            {
                ApplyTreeViewFilter(filterTreeViewTextBox.Text);
            }
            dashboardControl.ApplyFilter(filterTreeViewTextBox.Text);
        }

        #endregion

        private void logOutFromEntraToolStripMenuItem_Click(object sender, EventArgs e)
        {
            // Log out from Entra ID
            try
            {
                serviceBusHelper.LogOutFromEntra();
                WriteToLog("Cleared cached Entra credentials for this app. You will need to sign in again next time you connect. "
                    + "This does not sign you out of Entra in your browser, so a new sign-in may still pick the same account automatically.");
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }
#endif
    }
}
