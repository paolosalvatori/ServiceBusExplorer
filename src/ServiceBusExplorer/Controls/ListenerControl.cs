#if NETFRAMEWORK
using QueueDescription = ServiceBusExplorer.Helpers.QueueInfo;
using SubscriptionDescription = ServiceBusExplorer.Helpers.SubscriptionInfo;
#endif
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

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
#if NETFRAMEWORK
using System.ServiceModel.Channels;
#endif
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
#if NETFRAMEWORK
using Microsoft.ServiceBus.Messaging;
#else
using BrokeredMessage = ServiceBusExplorer.Helpers.DesktopMessage;
using ServiceBusHelper = ServiceBusExplorer.Helpers.DesktopServiceBusConnection;
using ReceiveMode = Azure.Messaging.ServiceBus.ServiceBusReceiveMode;
#endif
using FastColoredTextBoxNS;
using ServiceBusExplorer.UIHelpers;
using ServiceBusExplorer.Utilities.Helpers;

#endregion

namespace ServiceBusExplorer.Controls
{
    public partial class ListenerControl : UserControl
    {
        #region Private Constants
        //***************************
        // Formats
        //***************************
        private const string ExceptionFormat = "Exception: {0}";
        private const string InnerExceptionFormat = "InnerException: {0}";
        private const string LabelFormat = "{0:0.0000}";

        //***************************
        // Texts
        //***************************
        private const string MessageId = "MessageId";
        private const string MessageSize = "Size";
        private const string Label = "Label";
        private const string Start = "Start";
        private const string Stop = "Stop";
        private const string NullValue = "NULL";
        private const string MaxConcurrentSessions = "Max Concurrent Sessions:";

        //***************************
        // Messages
        //***************************
        private const string SelectEntityDialogTitle = "Select a target Queue or Topic";
        private const string SelectEntityGrouperTitle = "Forward To";
        private const string SelectEntityLabelText = "Target Queue or Topic:";
        private const string DoubleClickMessage = "Double-click a row to repair and resubmit the corresponding message.";
        private const string MessageSentMessage = "[{0}] messages were sent to [{1}]";
        private const string FilterExpressionTitle = "Define Filter Expression";
        private const string FilterExpressionLabel = "Filter Expression";
        private const string FilterExpressionNotValidMessage = "The filter expression [{0}] is not valid: {1}";
        private const string FilterExpressionAppliedMessage = "The filter expression [{0}] has been successfully applied. [{1}] messages retrieved.";
        private const string FilterExpressionRemovedMessage = "The filter expression has been removed.";
        private const string MessageSuccessfullyReceived = "Message received. MessageId=[{0}] SessionId=[{1}] Label=[{2}] Size=[{3}]";
        private const string SelectBrokeredMessageInspector = "Select a BrokeredMessage inspector...";

        //***************************
        // Property Labels
        //***************************
        private const string MessageCount = "Message Count";
        private const string ActiveMessageCount = "Active Message Count";
        private const string DeadletterCount = "DeadLetter Message Count";
        private const string ScheduledMessageCount = "Scheduled Message Count";
        private const string TransferMessageCount = "Transfer Message Count";
        private const string TransferDeadLetterMessageCount = "Transfer DL Message Count";

        //***************************
        // Tooltips
        //***************************
        private const string MaxConcurrentCallsTooltip = "Gets or sets the maximum number of concurrent calls to the callback the message pump should initiate.";
        private const string MaxConcurrentSessionsTooltip = "Gets or sets the maximum number of existing sessions.";
        private const string RefreshTimeoutTooltip = "Gets or sets the refresh timeout for the information shown in the Partition Information panel.";
        private const string PrefetchCountTooltip = "Gets or sets the prefetch count for used by the listener to receive events from a partition.";
        private const string ReceiveModeTooltip = "Gets or sets the message receive mode.";
        private const string AutoRenewTimeoutTooltip = "Gets or sets the time needed before the session renew its state.";
        private const string MessageWaitTimeoutTooltip = "Gets or sets the time needed before the message waiting expires.";
        private const string AutoCompleteTooltip = "Gets or sets a value that indicates whether the message-pump should call Complete or Complete on messages after the callback has completed processing";
        private const string LoggingTooltip = "Enable or disable logging. You can change this setting before or after the listener is started.";
        private const string VerboseTooltip = "Enable or disable verbose logging. You can change this setting before or after the listener is started.";
        private const string TrackingTooltip = "Enable or disable message tracking. You can change this setting before or after the listener is started.";
        private const string GraphTooltip = "Enable or disable graph. You can change this setting before or after the listener is started.";
        private const string MessagesTotalTooltip = "The total number of messages received from the partition(s).";
        private const string MessagesPerSecondTooltip = "The average number of messages received from the partition(s) per second .";
        private const string AverageDurationTooltip = "The average duration of receive operation in seconds.";
        private const string KbPerSecTooltip = "The average number of KB received per second.";
        private const string ScaleTooltip = "Select a scale to enhance the visibility of counter data in the chart.";

        //***************************
        // Constants
        //***************************
        private const string SaveAsTitle = "Save File As";
        private const string JsonExtension = "json";
        private const string JsonFilter = "JSON Files|*.json|Text Documents|*.txt";
        private const string MessageFileFormat = "BrokeredMessage_{0}_{1}.json";
        #endregion

        #region Private Fields
        private readonly ServiceBusHelper serviceBusHelper;
        private readonly WriteToLogDelegate writeToLog;
        private readonly Func<Task> stopLog;
        private readonly Action startLog;
        private BrokeredMessage brokeredMessage;
        private int grouperMessageCustomPropertiesWidth;
        private int currentMessageRowIndex;
        private bool sorting;
        private string messagesFilterExpression;
        private readonly SortableBindingList<BrokeredMessage> messageBindingList = new SortableBindingList<BrokeredMessage> { AllowNew = false, AllowEdit = false, AllowRemove = false };
#if NETFRAMEWORK
        private ServiceBusEntityInfo entityDescription;
#else
        private readonly string queueName;
#endif
        private ServiceBusClient serviceBusClient;
        private ServiceBusProcessor processor;
        private ServiceBusSessionProcessor sessionProcessor;
        private readonly ConcurrentDictionary<string, int> sessionMessageCounts = new ConcurrentDictionary<string, int>();
#if NETFRAMEWORK
        private readonly MessageEncoder encoder;
#endif
        private System.Timers.Timer timer;
        private long receiverMessageNumber;
        private long receiverMessageSizeTotal;
        private double receiverMessageSizePerSecond;
        private double receiverMessagesPerSecond;
        private double receiverMinimumTime;
        private double receiverMaximumTime;
        private double receiverTotalTime;
        private double receiverAverageTime;
        private double averageTimeScale;
        private double eventDataPerSecondScale;
        private double messageSizePerSecondScale;
        private BlockingCollection<Tuple<long, long, long>> blockingCollection;
        private readonly BlockingCollection<BrokeredMessage> messageCollection = new BlockingCollection<BrokeredMessage>();
        private CancellationTokenSource cancellationTokenSource;
        private DateTime dateTime = DateTime.MinValue;
        private Control parentForm;
#if NETFRAMEWORK
        private ContainerForm containerForm;
#endif
        private bool autoComplete;
        private bool runAutoComplete;
        private ReceiveMode runReceiveMode = ReceiveMode.PeekLock;

        internal void CaptureSettlementPolicy()
        {
            runAutoComplete = autoComplete;
            runReceiveMode = receiveMode;
        }
        private bool stopping;
        private bool shuttingDown;
        private bool disposalStarted;
        private bool disposalReady;
        private Task stopListenerTask;
        private Task graphTask = Task.CompletedTask;
        private Task startProcessorTask = Task.CompletedTask;

        private bool logging;
        private bool verbose;
        private bool tracking;
        private bool graph;
        private ReceiveMode receiveMode;
#if NETFRAMEWORK
        private IBrokeredMessageInspector receiverBrokeredMessageInspector;
#endif
        #endregion

        #region Public Constructors
        public ListenerControl()
        {
        }

        public ListenerControl(WriteToLogDelegate writeToLog,
                               Func<Task> stopLog,
                               Action startLog,
                               ServiceBusHelper serviceBusHelper, 
#if NETFRAMEWORK
                               ServiceBusEntityInfo entityDescription)
#else
                               string queueName)
#endif
        {
            this.writeToLog = writeToLog;
            this.stopLog = stopLog;
            this.startLog = startLog;
            this.serviceBusHelper = serviceBusHelper;
#if NETFRAMEWORK
            this.entityDescription = entityDescription;
            var element = new BinaryMessageEncodingBindingElement();
            var encoderFactory = element.CreateMessageEncoderFactory();
            encoder = encoderFactory.Encoder;
#else
            this.queueName = queueName;
#endif
            InitializeComponent();
            InitializeControls();
            ListenerShutdownCoordinator.Shared.Register(ShutdownAsync);
#if NETFRAMEWORK
            if (entityDescription is SubscriptionDescription)
            {
                grouperEntityInformation.GroupTitle = "Subscription Information";
            }
#else
            btnStart.Enabled = serviceBusHelper != null;
            cboReceiverInspector.Enabled = false;
            cboReceivedMode.SelectedIndex = 1;
            if (queueName != null) propertyListView.Items.Add(new ListViewItem(new[] { "Queue", queueName }));
#endif
        }
        #endregion

        #region Private Methods
#if NETFRAMEWORK
        private bool RequiresSession()
        {
            var description = entityDescription as QueueDescription;
            if (description != null )
            {
                return description.RequiresSession;
            }
            var subscriptionDescription = entityDescription as SubscriptionDescription;
            if (subscriptionDescription != null)
            {
                return subscriptionDescription.RequiresSession;
            }
            return false;
        }
#else
        private static bool RequiresSession() => false;
#endif

        private void InitializeControls()
        {
            var requiresSession = RequiresSession();
            // Set lblMaxConcurrentCalls value
            if (requiresSession)
            {
                lblMaxConcurrentCalls.Text = MaxConcurrentSessions;
                toolTip.SetToolTip(txtMaxConcurrentCalls, MaxConcurrentSessionsTooltip);
            }

            // Add data to scale combobox
            object[] scaleValues = { (double)1000, (double)100, (double)10, (double)1, 0.1, 0.01, 0.001 };
            cboAverageDuration.Items.AddRange(scaleValues);
            cboMessagesPerSecond.Items.AddRange(scaleValues);
            cboMessageSizePerSecond.Items.AddRange(scaleValues);
            cboAverageDuration.SelectedIndex = 3;
            cboMessagesPerSecond.SelectedIndex = 3;
            cboMessageSizePerSecond.SelectedIndex = 3;

            // Set default Receive Mode
            cboReceivedMode.SelectedIndex = requiresSession? 1 : 0;

            // Hide caret
            txtMessagesPerSecond.GotFocus += textBox_GotFocus;
            txtMessagesTotal.GotFocus += textBox_GotFocus;
            txtAverageDuration.GotFocus += textBox_GotFocus;
            txtMessageSizePerSecond.GotFocus += textBox_GotFocus;

            // Splitter controls
            messagesSplitContainer.SplitterWidth = 16;
            messageMainSplitContainer.SplitterWidth = 8;

            // Set Grid style
            messagesDataGridView.EnableHeadersVisualStyles = false;
            messagesDataGridView.AutoGenerateColumns = false;
            messagesDataGridView.AutoSize = true;

            // Create the MessageId column
            var textBoxColumn = new DataGridViewTextBoxColumn
            {
                DataPropertyName = MessageId,
                Name = MessageId,
                Width = 120
            };
            messagesDataGridView.Columns.Add(textBoxColumn);

            // Create the Size column
            textBoxColumn = new DataGridViewTextBoxColumn
            {
                DataPropertyName = MessageSize,
                Name = MessageSize,
                Width = 52
            };
            messagesDataGridView.Columns.Add(textBoxColumn);

            // Create the Label column
            textBoxColumn = new DataGridViewTextBoxColumn
            {
                DataPropertyName = Label,
                Name = Label,
                Width = 120
            };
            messagesDataGridView.Columns.Add(textBoxColumn);

            // Set the selection background color for all the cells.
            messagesDataGridView.DefaultCellStyle.SelectionBackColor = Color.FromArgb(92, 125, 150);
            messagesDataGridView.DefaultCellStyle.SelectionForeColor = SystemColors.Window;

            // Set RowHeadersDefaultCellStyle.SelectionBackColor so that its default 
            // value won't override DataGridView.DefaultCellStyle.SelectionBackColor.
            messagesDataGridView.RowHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(153, 180, 209);

            // Set the background color for all rows and for alternating rows.  
            // The value for alternating rows overrides the value for all rows. 
            messagesDataGridView.RowsDefaultCellStyle.BackColor = SystemColors.Window;
            messagesDataGridView.RowsDefaultCellStyle.ForeColor = SystemColors.ControlText;
            //messagesDataGridView.AlternatingRowsDefaultCellStyle.BackColor = Color.White;
            //messagesDataGridView.AlternatingRowsDefaultCellStyle.ForeColor = SystemColors.ControlText;

            // Set the row and column header styles.
            messagesDataGridView.RowHeadersDefaultCellStyle.BackColor = Color.FromArgb(215, 228, 242);
            messagesDataGridView.RowHeadersDefaultCellStyle.ForeColor = SystemColors.ControlText;
            messagesDataGridView.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(215, 228, 242);
            messagesDataGridView.ColumnHeadersDefaultCellStyle.ForeColor = SystemColors.ControlText;

            // Set DataGridView DataSource
            messagesBindingSource.DataSource = messageBindingList;
            messagesDataGridView.DataSource = messagesBindingSource;

            // Set Grouper width
            grouperMessageCustomPropertiesWidth = grouperMessageCustomProperties.Size.Width;

            // Set Tooltips
            toolTip.SetToolTip(txtMaxConcurrentCalls, MaxConcurrentCallsTooltip);
            toolTip.SetToolTip(txtRefreshInformation, RefreshTimeoutTooltip);
            toolTip.SetToolTip(txtPrefetchCount, PrefetchCountTooltip);
            toolTip.SetToolTip(cboReceivedMode, ReceiveModeTooltip);
            toolTip.SetToolTip(txtAutoRenewTimeout, AutoRenewTimeoutTooltip);
            toolTip.SetToolTip(txtMessageWaitTimeout, MessageWaitTimeoutTooltip);
            
            toolTip.SetToolTip(checkBoxAutoComplete, AutoCompleteTooltip);
            toolTip.SetToolTip(checkBoxLogging, LoggingTooltip);
            toolTip.SetToolTip(checkBoxVerbose, VerboseTooltip);
            toolTip.SetToolTip(checkBoxTrackMessages, TrackingTooltip);
            toolTip.SetToolTip(checkBoxGraph, GraphTooltip);

            toolTip.SetToolTip(txtMessagesTotal, MessagesTotalTooltip);
            toolTip.SetToolTip(txtMessagesPerSecond, MessagesPerSecondTooltip);
            toolTip.SetToolTip(txtAverageDuration, AverageDurationTooltip);
            toolTip.SetToolTip(txtMessageSizePerSecond, KbPerSecTooltip);

            toolTip.SetToolTip(cboMessagesPerSecond, ScaleTooltip);
            toolTip.SetToolTip(cboAverageDuration, ScaleTooltip);
            toolTip.SetToolTip(cboMessageSizePerSecond, ScaleTooltip);

            propertyListView.ContextMenuStrip = entityInformationContextMenuStrip;

            cboReceiverInspector.Items.Add(SelectBrokeredMessageInspector);
            cboReceiverInspector.SelectedIndex = 0;

#if NETFRAMEWORK
            if (serviceBusHelper == null || serviceBusHelper.BrokeredMessageInspectors == null)
            {
                return;
            }

            foreach (var key in serviceBusHelper.BrokeredMessageInspectors.Keys)
            {
                cboReceiverInspector.Items.Add(key);
            }
#endif
        }

        private void HandleException(Exception ex)
        {
            if (ex == null || string.IsNullOrWhiteSpace(ex.Message))
            {
                return;
            }
            writeToLog(string.Format(CultureInfo.CurrentCulture, ExceptionFormat, ex.Message));
            if (ex.InnerException != null && !string.IsNullOrWhiteSpace(ex.InnerException.Message))
            {
                writeToLog(string.Format(CultureInfo.CurrentCulture, InnerExceptionFormat, ex.InnerException.Message));
            }
        }


        private void button_MouseEnter(object sender, EventArgs e)
        {
            var control = sender as Control;
            if (control != null)
            {
                control.ForeColor = Color.White;
            }
        }

        private void button_MouseLeave(object sender, EventArgs e)
        {
            var control = sender as Control;
            if (control != null)
            {
                control.ForeColor = SystemColors.ControlText;
            }
        }

        private void listView_DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            var startX = e.ColumnIndex == 0 ? -1 : e.Bounds.X;
            var endX = e.Bounds.X + e.Bounds.Width - 1;
            // Background
            e.Graphics.FillRectangle(new SolidBrush(Color.FromArgb(215, 228, 242)), startX, -1, e.Bounds.Width + 1, e.Bounds.Height + 1);
            // Left vertical line
            e.Graphics.DrawLine(new Pen(SystemColors.ControlLightLight), startX, -1, startX, e.Bounds.Y + e.Bounds.Height + 1);
            // TopCount horizontal line
            e.Graphics.DrawLine(new Pen(SystemColors.ControlLightLight), startX, -1, endX, -1);
            // Bottom horizontal line
            e.Graphics.DrawLine(new Pen(SystemColors.ControlDark), startX, e.Bounds.Height - 1, endX, e.Bounds.Height - 1);
            // Right vertical line
            e.Graphics.DrawLine(new Pen(SystemColors.ControlDark), endX, -1, endX, e.Bounds.Height + 1);
            var roundedFontSize = (float)Math.Round(e.Font.SizeInPoints);
            var bounds = new RectangleF(e.Bounds.X + 4, (e.Bounds.Height - 8 - roundedFontSize) / 2, e.Bounds.Width, roundedFontSize + 6);
            e.Graphics.DrawString(e.Header.Text, e.Font, new SolidBrush(SystemColors.ControlText), bounds);
        }

        private void listView_DrawItem(object sender, DrawListViewItemEventArgs e)
        {
            e.DrawBackground();
            e.DrawText();
        }

        private void listView_DrawSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            e.DrawBackground();
            e.DrawText();
        }

        private void listView_Resize(object sender, EventArgs e)
        {
            var listView = sender as ListView;
            if (listView == null)
            {
                return;
            }
            try
            {
                listView.SuspendDrawing();
                listView.SuspendLayout();
                if (listView.Columns.Count == 0)
                {
                    return;
                }
                var width = listView.Width - listView.Columns[0].Width - 5;
                var scrollbars = ScrollBarHelper.GetVisibleScrollbars(listView);
                if (scrollbars == ScrollBars.Vertical || scrollbars == ScrollBars.Both)
                {
                    width -= 17;
                }
                listView.Columns[1].Width = width;
            }
            finally
            {
                listView.ResumeLayout();
                listView.ResumeDrawing();
            }
        }

        private void mainTabControl_DrawItem(object sender, DrawItemEventArgs e)
        {
            DrawTabControlTabs(mainTabControl, e, null);
        }

        private void DrawTabControlTabs(TabControl tabControl, DrawItemEventArgs e, ImageList images)
        {
            // Get the bounding end of tab strip rectangles.
            var tabstripEndRect = tabControl.GetTabRect(tabControl.TabPages.Count - 1);
            var tabstripEndRectF = new RectangleF(tabstripEndRect.X + tabstripEndRect.Width, tabstripEndRect.Y - 5,
            tabControl.Width - (tabstripEndRect.X + tabstripEndRect.Width), tabstripEndRect.Height + 5);
            var leftVerticalLineRect = new RectangleF(2, tabstripEndRect.Y + tabstripEndRect.Height + 2, 2, tabControl.TabPages[tabControl.SelectedIndex].Height + 2);
            var rightVerticalLineRect = new RectangleF(tabControl.TabPages[tabControl.SelectedIndex].Width + 4, tabstripEndRect.Y + tabstripEndRect.Height + 2, 2, tabControl.TabPages[tabControl.SelectedIndex].Height + 2);
            var bottomHorizontalLineRect = new RectangleF(2, tabstripEndRect.Y + tabstripEndRect.Height + tabControl.TabPages[tabControl.SelectedIndex].Height + 2, tabControl.TabPages[tabControl.SelectedIndex].Width + 4, 2);
            RectangleF leftVerticalBarNearFirstTab = new Rectangle(0, 0, 2, tabstripEndRect.Height + 2);

            // First, do the end of the tab strip.
            // If we have an image use it.
            if (tabControl.Parent.BackgroundImage != null)
            {
                var src = new RectangleF(tabstripEndRectF.X + tabControl.Left, tabstripEndRectF.Y + tabControl.Top, tabstripEndRectF.Width, tabstripEndRectF.Height);
                e.Graphics.DrawImage(tabControl.Parent.BackgroundImage, tabstripEndRectF, src, GraphicsUnit.Pixel);
            }
            // If we have no image, use the background color.
            else
            {
                using (var backBrush = new SolidBrush(tabControl.Parent.BackColor))
                {
                    e.Graphics.FillRectangle(backBrush, tabstripEndRectF);
                    e.Graphics.FillRectangle(backBrush, leftVerticalLineRect);
                    e.Graphics.FillRectangle(backBrush, rightVerticalLineRect);
                    e.Graphics.FillRectangle(backBrush, bottomHorizontalLineRect);
                    if (mainTabControl.SelectedIndex != 0)
                    {
                        e.Graphics.FillRectangle(backBrush, leftVerticalBarNearFirstTab);
                    }
                }
            }

            // Set up the page and the various pieces.
            var page = tabControl.TabPages[e.Index];
            using (var backBrush = new SolidBrush(page.BackColor))
            {
                using (var foreBrush = new SolidBrush(page.ForeColor))
                {
                    var tabName = page.Text;

                    // Set up the offset for an icon, the bounding rectangle and image size and then fill the background.
                    var iconOffset = 0;
                    Rectangle tabBackgroundRect;

                    if (e.Index == mainTabControl.SelectedIndex)
                    {
                        tabBackgroundRect = e.Bounds;
                        e.Graphics.FillRectangle(backBrush, tabBackgroundRect);
                    }
                    else
                    {
                        tabBackgroundRect = new Rectangle(e.Bounds.X, e.Bounds.Y - 2, e.Bounds.Width, e.Bounds.Height + 4);
                        e.Graphics.FillRectangle(backBrush, tabBackgroundRect);
                        var rect = new Rectangle(e.Bounds.X - 2, e.Bounds.Y - 2, 1, 2);
                        e.Graphics.FillRectangle(backBrush, rect);
                        rect = new Rectangle(e.Bounds.X - 1, e.Bounds.Y - 2, 1, 2);
                        e.Graphics.FillRectangle(backBrush, rect);
                        rect = new Rectangle(e.Bounds.X + e.Bounds.Width, e.Bounds.Y - 2, 1, 2);
                        e.Graphics.FillRectangle(backBrush, rect);
                        rect = new Rectangle(e.Bounds.X + e.Bounds.Width + 1, e.Bounds.Y - 2, 1, 2);
                        e.Graphics.FillRectangle(backBrush, rect);
                    }

                    // If we have images, process them.
                    if (images != null)
                    {
                        // Get sice and image.
                        var size = images.ImageSize;
                        Image icon = null;
                        if (page.ImageIndex > -1)
                            icon = images.Images[page.ImageIndex];
                        else if (page.ImageKey != "")
                            icon = images.Images[page.ImageKey];

                        // If there is an image, use it.
                        if (icon != null)
                        {
                            var startPoint =
                                new Point(tabBackgroundRect.X + 2 + ((tabBackgroundRect.Height - size.Height) / 2),
                                          tabBackgroundRect.Y + 2 + ((tabBackgroundRect.Height - size.Height) / 2));
                            e.Graphics.DrawImage(icon, new Rectangle(startPoint, size));
                            iconOffset = size.Width + 4;
                        }
                    }

                    // Draw out the label.
                    var labelRect = new Rectangle(tabBackgroundRect.X + iconOffset, tabBackgroundRect.Y + 5,
                                                  tabBackgroundRect.Width - iconOffset, tabBackgroundRect.Height - 3);
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                    {
                        e.Graphics.DrawString(tabName, new Font(e.Font.FontFamily, 8.25F, e.Font.Style), foreBrush, labelRect, sf);
                    }
                }
            }
        }

        private void dataGridView_Resize(object sender, EventArgs e)
        {
            CalculateLastColumnWidth(sender);
        }

        private void dataGridView_RowsAdded(object sender, DataGridViewRowsAddedEventArgs e)
        {
            CalculateLastColumnWidth(sender);
        }

        private void dataGridView_RowsRemoved(object sender, DataGridViewRowsRemovedEventArgs e)
        {
            CalculateLastColumnWidth(sender);
        }

        private void dataGridView_EditingControlShowing(object sender, DataGridViewEditingControlShowingEventArgs e)
        {
        }

        private void CalculateLastColumnWidth(object sender)
        {
            if (sorting)
            {
                return;
            }
            var dataGridView = sender as DataGridView;
            if (dataGridView == null || dataGridView.ColumnCount != 3)
            {
                return;
            }
            try
            {
                dataGridView.SuspendDrawing();
                dataGridView.SuspendLayout();
                var width = dataGridView.Width - dataGridView.RowHeadersWidth;
                var verticalScrollbar = dataGridView.Controls.OfType<VScrollBar>().First();
                if (verticalScrollbar != null && verticalScrollbar.Visible)
                {
                    width -= verticalScrollbar.Width;
                }
                var columnWidth = width / 3;
                dataGridView.Columns[0].Width = columnWidth;
                dataGridView.Columns[1].Width = columnWidth;
                dataGridView.Columns[2].Width = columnWidth + (width - (columnWidth * 3));
            }
            finally
            {
                dataGridView.ResumeLayout();
                dataGridView.ResumeDrawing();
            }
        }

        private void messagesDataGridView_RowEnter(object sender, DataGridViewCellEventArgs e)
        {
            var bindingList = messagesBindingSource.DataSource as BindingList<BrokeredMessage>;
            currentMessageRowIndex = e.RowIndex;
            if (bindingList == null)
            {
                return;
            }
            if (brokeredMessage == bindingList[e.RowIndex])
            {
                return;
            }
            brokeredMessage = bindingList[e.RowIndex];
            messagePropertyGrid.SelectedObject = brokeredMessage;

#if NETFRAMEWORK
            LanguageDetector.SetFormattedMessage(serviceBusHelper, brokeredMessage, txtMessageText);
#else
            txtMessageText.Text = brokeredMessage.BodyText;
#endif

            messageCustomPropertyGrid.SelectedObject = new DictionaryPropertyGridAdapter<string, object>(brokeredMessage.Properties);
        }

        private void tabPageMessages_Resize(object sender, EventArgs e)
        {
            try
            {
                messagesSplitContainer.SuspendDrawing();
                messagesSplitContainer.SuspendLayout();
                grouperMessageCustomProperties.Size = new Size(grouperMessageCustomProperties.Size.Width, messageMainSplitContainer.Panel2.Size.Height);
                messagePropertyGrid.Size = new Size(grouperMessageSystemProperties.Size.Width - 32, messagePropertyGrid.Size.Height);
                messageCustomPropertyGrid.Size = new Size(grouperMessageCustomProperties.Size.Width - 32, messageCustomPropertyGrid.Size.Height);
                grouperMessageCustomPropertiesWidth = grouperMessageCustomProperties.Width;
            }
            finally
            {
                messagesSplitContainer.ResumeDrawing();
                messagesSplitContainer.ResumeLayout();
            }
        }

        private void grouperMessageList_CustomPaint(PaintEventArgs e)
        {
            messagesDataGridView.Size = new Size(grouperMessageList.Size.Width - (messagesDataGridView.Location.X * 2 + 2),
                                                 grouperMessageList.Size.Height - messagesDataGridView.Location.Y - messagesDataGridView.Location.X - 2);
            e.Graphics.DrawRectangle(new Pen(SystemColors.ActiveBorder, 1),
                                    messagesDataGridView.Location.X - 1,
                                    messagesDataGridView.Location.Y - 1,
                                    messagesDataGridView.Size.Width + 1,
                                    messagesDataGridView.Size.Height + 1);
        }

        private void textBox_KeyPress(object sender, KeyPressEventArgs e)
        {

        }
        private void messagesDataGridView_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0)
            {
                return;
            }
            var bindingList = messagesBindingSource.DataSource as BindingList<BrokeredMessage>;
            if (bindingList == null)
            {
                return;
            }
            using (var messageForm = new MessageForm(bindingList[e.RowIndex], serviceBusHelper, writeToLog))
            {
                messageForm.ShowDialog();
            }
        }

        private void messagesDataGridView_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            var cell = messagesDataGridView.Rows[e.RowIndex].Cells[e.ColumnIndex];
            cell.ToolTipText = DoubleClickMessage;
        }

        private void grouperMessageText_CustomPaint(PaintEventArgs obj)
        {
            txtMessageText.Size = new Size(grouperMessageText.Size.Width - (txtMessageText.Location.X * 2),
                                           grouperMessageText.Size.Height - txtMessageText.Location.Y - txtMessageText.Location.X);
        }

        private void grouperMessageCustomProperties_CustomPaint(PaintEventArgs obj)
        {
            messageCustomPropertyGrid.Size = new Size(grouperMessageCustomProperties.Size.Width - (messageCustomPropertyGrid.Location.X * 2),
                                                    grouperMessageCustomProperties.Size.Height - messageCustomPropertyGrid.Location.Y - messageCustomPropertyGrid.Location.X);
        }

        private void grouperMessageSystemProperties_CustomPaint(PaintEventArgs obj)
        {
            messagePropertyGrid.Size = new Size(grouperMessageSystemProperties.Size.Width - (messagePropertyGrid.Location.X * 2),
                                                grouperMessageSystemProperties.Size.Height - messagePropertyGrid.Location.Y - messagePropertyGrid.Location.X);
        }

        private void messagesDataGridView_CellMouseDown(object sender, DataGridViewCellMouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right || e.RowIndex == -1)
            {
                return;
            }
            messagesDataGridView.Rows[e.RowIndex].Selected = true;
            var multipleSelectedRows = messagesDataGridView.SelectedRows.Count > 1;
            repairAndResubmitMessageToolStripMenuItem.Visible = !multipleSelectedRows;
            resubmitMessageToolStripMenuItem.Visible = !multipleSelectedRows;
            saveSelectedMessageToolStripMenuItem.Visible = !multipleSelectedRows;
            resubmitSelectedMessagesInBatchModeToolStripMenuItem.Visible = multipleSelectedRows;
            saveSelectedMessagesToolStripMenuItem.Visible = multipleSelectedRows;
            messagesContextMenuStrip.Show(Cursor.Position);
        }

        private void repairAndResubmitMessageToolStripMenuItem_Click(object sender, EventArgs e)
        {
            messagesDataGridView_CellDoubleClick(messagesDataGridView, new DataGridViewCellEventArgs(0, currentMessageRowIndex));
        }

        private async void resubmitMessageToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await ResubmitSelectedMessages();
        }

        private async void resubmitSelectedMessagesInBatchModeToolStripMenuItem_Click(object sender, EventArgs e)
        {
            await ResubmitSelectedMessages();
        }

#if NETFRAMEWORK
        private async Task ResubmitSelectedMessages()
        {
            try
            {
                if (messagesDataGridView.SelectedRows.Count <= 0)
                {
                    return;
                }

                string entityPath;
                using (var form = new SelectEntityForm(SelectEntityDialogTitle, SelectEntityGrouperTitle, SelectEntityLabelText))
                {
                    if (form.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }

                    if (string.IsNullOrWhiteSpace(form.Path))
                    {
                        return;
                    }

                    entityPath = form.Path;
                }

                await ResubmitSelectedMessagesToAsync(entityPath, MainForm.SingletonMainForm.UseAscii);
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        // Both resubmit menu entries reach this continuation after destination selection.
        internal async Task ResubmitSelectedMessagesToAsync(string entityPath, bool useAscii)
        {
            var rows = messagesDataGridView.SelectedRows.Cast<DataGridViewRow>()
                .Select(row => (BrokeredMessage)row.DataBoundItem).ToList();
            var sent = await serviceBusHelper.ResubmitMessagesAsync(entityPath, rows, useAscii,
                CancellationToken.None);
            writeToLog(string.Format(MessageSentMessage, sent, entityPath));
        }

        private void pictFindMessages_Click(object sender, EventArgs e)
        {
            try
            {
                messagesDataGridView.SuspendDrawing();
                messagesDataGridView.SuspendLayout();
                if (messageBindingList == null)
                {
                    return;
                }
                using (var form = new TextForm(FilterExpressionTitle, FilterExpressionLabel, messagesFilterExpression))
                {
                    form.Size = new Size(600, 200);
                    if (form.ShowDialog() != DialogResult.OK)
                    {
                        return;
                    }
                    messagesFilterExpression = form.Content;
                    if (string.IsNullOrWhiteSpace(messagesFilterExpression))
                    {
                        messagesBindingSource.DataSource = messageBindingList;
                        messagesDataGridView.DataSource = messagesBindingSource;
                        writeToLog(FilterExpressionRemovedMessage);
                    }
                    else
                    {
                        Filter filter;
                        try
                        {
                            var sqlFilter = new SqlFilter(messagesFilterExpression);
                            sqlFilter.Validate();
                            filter = sqlFilter.Preprocess();
                        }
                        catch (Exception ex)
                        {
                            writeToLog(string.Format(FilterExpressionNotValidMessage, messagesFilterExpression, ex.Message));
                            return;
                        }
                        var filteredList = messageBindingList.Where(filter.Match).ToList();
                        var bindingList = new SortableBindingList<BrokeredMessage>(filteredList)
                        {
                            AllowEdit = false,
                            AllowNew = false,
                            AllowRemove = false
                        };
                        messagesBindingSource.DataSource = bindingList;
                        messagesDataGridView.DataSource = messagesBindingSource;
                        writeToLog(string.Format(FilterExpressionAppliedMessage, messagesFilterExpression, bindingList.Count));
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
            finally
            {
                messagesDataGridView.ResumeLayout();
                messagesDataGridView.ResumeDrawing();
            }
        }
#endif
        private void pictureBox_MouseEnter(object sender, EventArgs e)
        {
            var pictureBox = sender as PictureBox;
            if (pictureBox != null)
            {
                pictureBox.Image = Properties.Resources.FindExtensionRaised;
            }
        }

        private void pictureBox_MouseLeave(object sender, EventArgs e)
        {
            var pictureBox = sender as PictureBox;
            if (pictureBox != null)
            {
                pictureBox.Image = Properties.Resources.FindExtension;
            }
        }

        private void dataGridView_CellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex == -1)
            {
                sorting = true;
            }
        }

        private void dataGridView_Sorted(object sender, EventArgs e)
        {
            sorting = false;
        }

        private async void btnStart_Click(object sender, EventArgs e)
        {
            if (shuttingDown || stopListenerTask != null && !stopListenerTask.IsCompleted) return;
            btnStart.Enabled = false;
            try
            {
                if (string.Compare(btnStart.Text, Start, StringComparison.OrdinalIgnoreCase) == 0)
                {
#if NETFRAMEWORK
                    receiverBrokeredMessageInspector = cboReceiverInspector.SelectedIndex > 0
                                               ? Activator.CreateInstance(serviceBusHelper.BrokeredMessageInspectors[cboReceiverInspector.Text]) as IBrokeredMessageInspector
                                               : null;
#endif

                    cancellationTokenSource?.Dispose();
                    cancellationTokenSource = new CancellationTokenSource();
                    sessionMessageCounts.Clear();
                    stopListenerTask = null;
                    btnStart.Text = Stop;
                    blockingCollection = new BlockingCollection<Tuple<long, long, long>>();
                    timer = new System.Timers.Timer
                    {
                        AutoReset = true,
                        Enabled = true,
                        Interval = 1000 * txtRefreshInformation.IntegerValue
                    };
                    if (startLog != null && checkBoxLogging.Checked)
                    {
                        startLog();
                    }
                    timer.Elapsed += timer_Elapsed;
                    autoComplete = checkBoxAutoComplete.Checked;
                    logging = checkBoxLogging.Checked;
                    verbose = checkBoxVerbose.Checked;
                    tracking = checkBoxTrackMessages.Checked;
                    try
                    {
                        receiveMode = cboReceivedMode.SelectedIndex == 1 ? ReceiveMode.PeekLock : ReceiveMode.ReceiveAndDelete;
                        CaptureSettlementPolicy();

#if NETFRAMEWORK
                        serviceBusClient = serviceBusHelper.CreateServiceBusClient();
                        var serviceBusReceiveMode = receiveMode == ReceiveMode.PeekLock
                            ? ServiceBusReceiveMode.PeekLock
                            : ServiceBusReceiveMode.ReceiveAndDelete;
                        if (entityDescription is QueueDescription currentQueue)
                        {
                            if (currentQueue.RequiresSession)
                            {
                                sessionProcessor = serviceBusClient.CreateSessionProcessor(
                                    currentQueue.Path,
                                    GetSessionProcessorOptions(serviceBusReceiveMode));
                                sessionProcessor.ProcessMessageAsync += OnSessionMessageAsync;
                                sessionProcessor.ProcessErrorAsync += OnProcessorErrorAsync;
                                sessionProcessor.SessionClosingAsync += OnSessionClosingAsync;
                                startProcessorTask = sessionProcessor.StartProcessingAsync(cancellationTokenSource.Token);
                                await startProcessorTask;
                            }
                            else
                            {
                                processor = serviceBusClient.CreateProcessor(
                                    currentQueue.Path,
                                    GetProcessorOptions(serviceBusReceiveMode));
                                processor.ProcessMessageAsync += OnMessageAsync;
                                processor.ProcessErrorAsync += OnProcessorErrorAsync;
                                startProcessorTask = processor.StartProcessingAsync(cancellationTokenSource.Token);
                                await startProcessorTask;
                            }
                        }
                        else if (entityDescription is SubscriptionDescription currentSubscription)
                        {
                            if (currentSubscription.RequiresSession)
                            {
                                sessionProcessor = serviceBusClient.CreateSessionProcessor(
                                    currentSubscription.TopicPath,
                                    currentSubscription.Name,
                                    GetSessionProcessorOptions(serviceBusReceiveMode));
                                sessionProcessor.ProcessMessageAsync += OnSessionMessageAsync;
                                sessionProcessor.ProcessErrorAsync += OnProcessorErrorAsync;
                                sessionProcessor.SessionClosingAsync += OnSessionClosingAsync;
                                startProcessorTask = sessionProcessor.StartProcessingAsync(cancellationTokenSource.Token);
                                await startProcessorTask;
                            }
                            else
                            {
                                processor = serviceBusClient.CreateProcessor(
                                    currentSubscription.TopicPath,
                                    currentSubscription.Name,
                                    GetProcessorOptions(serviceBusReceiveMode));
                                processor.ProcessMessageAsync += OnMessageAsync;
                                processor.ProcessErrorAsync += OnProcessorErrorAsync;
                                startProcessorTask = processor.StartProcessingAsync(cancellationTokenSource.Token);
                                await startProcessorTask;
                            }
                        }
#else
                        startProcessorTask = StartPilotQueueProcessorAsync(cancellationTokenSource.Token);
                        await startProcessorTask;
                        if (stopping || shuttingDown) return;
#endif
                        graphTask = Task.Run(new Action(RefreshGraph));
                        GetElapsedTime();
                    }
                    catch (Exception ex)
                    {
                        HandleException(ex);
                        await StopListener();
                        btnStart.Text = Start;
                    }
                }
                else
                {
                    try
                    {
                        await StopListener();
                        btnStart.Text = Start;
                    }
                    catch (Exception ex)
                    {
                        HandleException(ex);
                    }
                }
            }
            finally { if (!IsDisposed && !shuttingDown) btnStart.Enabled = true; }
        }

#if !NETFRAMEWORK
        private async Task StartPilotQueueProcessorAsync(CancellationToken cancellationToken)
        {
            bool requiresSession;
            try
            {
                requiresSession = await serviceBusHelper.QueueRequiresSessionAsync(queueName, cancellationToken);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException ||
                ex is Azure.RequestFailedException requestFailure && (requestFailure.Status == 401 || requestFailure.Status == 403))
            {
                // Listen-only scoped SAS can receive without permission to read queue settings.
                // Preserve ordinary queue support and tell the operator how to check session queues.
                cancellationToken.ThrowIfCancellationRequested();
                writeToLog("Unable to read queue session settings. Starting a non-session listener; if this queue requires sessions, use a profile with permission to read queue settings.");
                requiresSession = false;
            }

            cancellationToken.ThrowIfCancellationRequested();
            if (requiresSession)
            {
                sessionProcessor = serviceBusHelper.CreateSessionProcessor(queueName, GetSessionProcessorOptions(receiveMode));
                sessionProcessor.ProcessMessageAsync += OnSessionMessageAsync;
                sessionProcessor.ProcessErrorAsync += OnProcessorErrorAsync;
                sessionProcessor.SessionClosingAsync += OnSessionClosingAsync;
                await sessionProcessor.StartProcessingAsync(cancellationToken);
            }
            else
            {
                processor = serviceBusHelper.CreateProcessor(queueName, GetProcessorOptions(receiveMode));
                processor.ProcessMessageAsync += OnMessageAsync;
                processor.ProcessErrorAsync += OnProcessorErrorAsync;
                await processor.StartProcessingAsync(cancellationToken);
            }
        }
#endif

        private ServiceBusProcessorOptions GetProcessorOptions(ServiceBusReceiveMode serviceBusReceiveMode)
        {
            return new ServiceBusProcessorOptions
            {
                AutoCompleteMessages = runAutoComplete,
                MaxConcurrentCalls = txtMaxConcurrentCalls.IntegerValue,
                MaxAutoLockRenewalDuration = TimeSpan.FromMinutes(1),
                PrefetchCount = txtPrefetchCount.IntegerValue,
                ReceiveMode = serviceBusReceiveMode
            };
        }

        private ServiceBusSessionProcessorOptions GetSessionProcessorOptions(ServiceBusReceiveMode serviceBusReceiveMode)
        {
            return new ServiceBusSessionProcessorOptions
            {
                AutoCompleteMessages = runAutoComplete,
                MaxConcurrentSessions = txtMaxConcurrentCalls.IntegerValue,
                MaxConcurrentCallsPerSession = 1,
                MaxAutoLockRenewalDuration = TimeSpan.FromSeconds(30),
                SessionIdleTimeout = TimeSpan.FromSeconds(30),
                PrefetchCount = txtPrefetchCount.IntegerValue,
                ReceiveMode = serviceBusReceiveMode
            };
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            try
            {
                messageBindingList.Clear();
#if !NETFRAMEWORK
                filteredMessages?.Clear();
#else
                if (containerForm != null)
                {
                    containerForm.Clear();
                }
#endif
                txtMessageText.Text = null;
                messageCustomPropertyGrid.SelectedObject = null;
                messagePropertyGrid.SelectedObject = null;
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private async void btnClose_Click(object sender, EventArgs e)
        {
            try
            {
                await StopListener();
                if (parentForm != null)
                {
                    ((Form)parentForm).Close();
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void grouperStatistics_CustomPaint(PaintEventArgs e)
        {
            var width = (grouperStatistics.Size.Width - 48) / 2;

            txtMessagesTotal.AutoSize = false;
            txtMessagesTotal.Size = new Size(width, cboMessagesPerSecond.Size.Height + 2);

            txtMessagesPerSecond.AutoSize = false;
            txtMessagesPerSecond.Size = new Size(width - cboMessagesPerSecond.Size.Width, cboMessagesPerSecond.Size.Height + 2);

            txtAverageDuration.AutoSize = false;
            txtAverageDuration.Size = new Size(width - cboAverageDuration.Size.Width, cboAverageDuration.Size.Height + 2);

            txtMessageSizePerSecond.AutoSize = false;
            txtMessageSizePerSecond.Size = new Size(width - cboMessageSizePerSecond.Size.Width, cboMessageSizePerSecond.Size.Height + 2);


            txtMessagesPerSecond.Location = new Point(width + 32, txtMessagesPerSecond.Location.Y);
            lblMessagesPerSecond.Location = new Point(width + 32, lblMessagesTotal.Location.Y);
            cboMessagesPerSecond.Location = new Point(2 * width + 32 - cboMessagesPerSecond.Size.Width + 1, cboMessagesPerSecond.Location.Y);

            cboAverageDuration.Location = new Point(width + 16 - cboAverageDuration.Size.Width + 1, cboAverageDuration.Location.Y);

            txtMessageSizePerSecond.Location = new Point(width + 32, txtMessageSizePerSecond.Location.Y);
            lblMessageSizePerSecond.Location = new Point(width + 32, lblMessageSizePerSecond.Location.Y);
            cboMessageSizePerSecond.Location = new Point(2 * width + 32 - cboMessageSizePerSecond.Size.Width + 1, cboMessageSizePerSecond.Location.Y);

            e.Graphics.DrawRectangle(new Pen(SystemColors.ActiveBorder, 1),
                                    cboMessagesPerSecond.Location.X - 1,
                                    cboMessagesPerSecond.Location.Y - 1,
                                    cboMessagesPerSecond.Size.Width + 1,
                                    cboMessagesPerSecond.Size.Height + 1);
            e.Graphics.DrawRectangle(new Pen(SystemColors.ActiveBorder, 1),
                                    cboAverageDuration.Location.X - 1,
                                    cboAverageDuration.Location.Y - 1,
                                    cboAverageDuration.Size.Width + 1,
                                    cboAverageDuration.Size.Height + 1);
            e.Graphics.DrawRectangle(new Pen(SystemColors.ActiveBorder, 1),
                                    cboMessageSizePerSecond.Location.X - 1,
                                    cboMessageSizePerSecond.Location.Y - 1,
                                    cboMessageSizePerSecond.Size.Width + 1,
                                    cboMessageSizePerSecond.Size.Height + 1);
        }

        private void grouperOptions_Resize(object sender, EventArgs e)
        {
            var requiresSession = RequiresSession();
            if (requiresSession)
            {
                grouperOptions.Size = new Size(tabPageListener.Size.Width - 32, grouperOptions.Size.Height);
                grouperEntityInformation.Size = new Size(grouperEntityInformation.Size.Width, tabPageListener.Size.Height - grouperStatistics.Size.Height - grouperOptions.Size.Height - 40);
                grouperEntityInformation.Location = new Point(640, 136);
            }
            var width = requiresSession ? (grouperOptions.Size.Width - 112) / 6 : (grouperOptions.Size.Width - 80) / 4; 
            txtMaxConcurrentCalls.Size = new Size(width, txtMaxConcurrentCalls.Size.Height);
            txtRefreshInformation.Size = new Size(width, txtRefreshInformation.Size.Height);
            txtPrefetchCount.Size = new Size(width, txtPrefetchCount.Size.Height);
            cboReceivedMode.Size = new Size(width, cboReceivedMode.Size.Height);
            txtRefreshInformation.Location = new Point(width + 32, txtRefreshInformation.Location.Y);
            lblRefreshInformation.Location = new Point(width + 32, lblRefreshInformation.Location.Y);
            txtPrefetchCount.Location = new Point(2 * width + 48, cboReceivedMode.Location.Y);
            lblPrefetchCount.Location = new Point(2 * width + 48, lblReceiveMode.Location.Y);
            cboReceivedMode.Location = new Point(3 * width + 64, cboReceivedMode.Location.Y);
            lblReceiveMode.Location = new Point(3 * width + 64, lblReceiveMode.Location.Y);
            checkBoxLogging.Location = new Point(width + 32, checkBoxLogging.Location.Y);
            checkBoxVerbose.Location = new Point(2 * width + 48, checkBoxVerbose.Location.Y);
            checkBoxTrackMessages.Location = new Point(3 * width + 64, checkBoxTrackMessages.Location.Y);
            
            if (requiresSession)
            {
                txtAutoRenewTimeout.Size = new Size(width, txtAutoRenewTimeout.Size.Height);
                txtMessageWaitTimeout.Size = new Size(width, txtMessageWaitTimeout.Size.Height);
                txtAutoRenewTimeout.Location = new Point(4 * width + 80, cboReceivedMode.Location.Y);
                lblAutoRenewTimeout.Location = new Point(4 * width + 80, lblReceiveMode.Location.Y);
                txtMessageWaitTimeout.Location = new Point(5 * width + 96, cboReceivedMode.Location.Y);
                lblMessageWaitTimeout.Location = new Point(5 * width + 96, lblReceiveMode.Location.Y);
                checkBoxGraph.Location = new Point(4 * width + 80, checkBoxGraph.Location.Y);
            }
            else
            {
                txtAutoRenewTimeout.Visible = false;
                lblAutoRenewTimeout.Visible = false;
                txtMessageWaitTimeout.Visible = false;
                lblMessageWaitTimeout.Visible = false;
                checkBoxGraph.Location = new Point(grouperOptions.Size.Width - checkBoxGraph.Size.Width - 12, checkBoxGraph.Location.Y);
            }
        }

        private static void textBox_GotFocus(object sender, EventArgs e)
        {
            var textBox = sender as TextBox;
            if (textBox != null)
            {
                NativeMethods.HideCaret(textBox.Handle);
            }
        }

        private Task OnMessageAsync(ProcessMessageEventArgs args)
        {
            return ProcessReceivedMessageAsync(
                args.Message,
                () => args.CompleteMessageAsync(args.Message, args.CancellationToken),
                args.CancellationToken,
                isSessionMessage: false);
        }

        private Task OnSessionMessageAsync(ProcessSessionMessageEventArgs args)
        {
            return ProcessReceivedMessageAsync(
                args.Message,
                () => args.CompleteMessageAsync(args.Message, args.CancellationToken),
                args.CancellationToken,
                isSessionMessage: true);
        }

        internal async Task ProcessReceivedMessageAsync(
            ServiceBusReceivedMessage receivedMessage,
            Func<Task> completeMessage,
            CancellationToken cancellationToken,
            bool isSessionMessage)
        {
            if (receivedMessage == null)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();
#if NETFRAMEWORK
            var adaptedMessage = ServiceBusReceivedMessageAdapter.ToBrokeredMessage(receivedMessage);
            BrokeredMessage message = adaptedMessage;
            try
            {
                if (receiverBrokeredMessageInspector != null)
                {
                    message = ServiceBusReceivedMessageAdapter.Inspect(message, receiverBrokeredMessageInspector.AfterReceiveMessage);
                }
                if (message == null) throw new InvalidOperationException("The message inspector returned no message.");
#else
            var message = new DesktopMessage(receivedMessage);
            {
#endif
                cancellationToken.ThrowIfCancellationRequested();
                if (logging)
                {
                    var builder = new StringBuilder(string.Format(MessageSuccessfullyReceived,
                        string.IsNullOrWhiteSpace(message.MessageId) ? NullValue : message.MessageId,
                        string.IsNullOrWhiteSpace(message.SessionId) ? NullValue : message.SessionId,
                        string.IsNullOrWhiteSpace(message.Label) ? NullValue : message.Label,
                        message.Size));
                    if (verbose)
                    {
#if NETFRAMEWORK
                        serviceBusHelper.GetMessageAndProperties(builder, message, encoder);
#else
                        builder.AppendLine().Append(message.BodyText);
#endif
                    }
                    writeToLog(builder.ToString());
                }
                if (tracking)
                {
                    await TrackMessageAsync(message).ConfigureAwait(false);
                }
                UpdateStatistics(1, GetElapsedTime(), message.Size);
                cancellationToken.ThrowIfCancellationRequested();
                if (runReceiveMode == ReceiveMode.PeekLock && !runAutoComplete)
                {
                    await completeMessage().ConfigureAwait(false);
                }
                if (isSessionMessage && !string.IsNullOrWhiteSpace(message.SessionId))
                {
                    sessionMessageCounts.AddOrUpdate(message.SessionId, 1, (_, count) => count + 1);
                }
            }
#if NETFRAMEWORK
            finally
            {
                if (!ReferenceEquals(message, adaptedMessage))
                {
                    adaptedMessage.Dispose();
                }
                message?.Dispose();
            }
#endif
        }

        internal Task OnProcessorErrorAsync(ProcessErrorEventArgs args)
        {
            if (args.Exception != null &&
                !(args.Exception is OperationCanceledException && args.CancellationToken.IsCancellationRequested))
            {
                HandleException(args.Exception);
            }
            return Task.CompletedTask;
        }

        private Task OnSessionClosingAsync(ProcessSessionEventArgs args)
        {
            var messageCount = 0;
            if (!string.IsNullOrWhiteSpace(args.SessionId))
            {
                sessionMessageCounts.TryRemove(args.SessionId, out messageCount);
            }
            writeToLog(string.Format(CultureInfo.CurrentCulture, "Session[{0}] closed. Message Count=[{1}]",
                args.SessionId,
                messageCount));
            return Task.CompletedTask;
        }

        private Task TrackMessageAsync(BrokeredMessage message)
        {
#if NETFRAMEWORK
            var clone = ServiceBusReceivedMessageAdapter.CloneForResubmission(message);
#else
            var clone = message;
#endif
            var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Action add = () =>
            {
                try
                {
                    if (IsDisposed || Disposing) throw new ObjectDisposedException(nameof(ListenerControl));
                    messageBindingList.Add(clone);
#if !NETFRAMEWORK
                    if (filteredMessages != null && MatchesMessageFilter(clone))
                        filteredMessages.Add(clone);
#endif
                    completion.SetResult(true);
                }
                catch (Exception ex)
                {
#if NETFRAMEWORK
                    clone.Dispose();
#endif
                    completion.SetException(ex);
                }
            };
            try { if (InvokeRequired) BeginInvoke(add); else add(); }
            catch (Exception ex)
            {
#if NETFRAMEWORK
                clone.Dispose();
#endif
                completion.SetException(ex);
            }
            return completion.Task;
        }

#if NETFRAMEWORK
        void timer_Elapsed(object sender, System.Timers.ElapsedEventArgs e) => RefreshEntityInformation();

        internal void RefreshEntityInformation()
        {
            // Initialize property grid
            var propertyList = new List<string[]>();
            if (entityDescription is QueueDescription)
            {
                var queueDescription = entityDescription as QueueDescription;
                queueDescription = serviceBusHelper.GetQueue(queueDescription.Path);
                entityDescription = queueDescription;
                propertyList.AddRange(new[]
                    {
                        new[] {ActiveMessageCount, queueDescription.MessageCountDetails.ActiveMessageCount.ToString(CultureInfo.CurrentCulture)},
                        new[] {DeadletterCount, queueDescription.MessageCountDetails.DeadLetterMessageCount.ToString(CultureInfo.CurrentCulture)},
                        new[] {ScheduledMessageCount, queueDescription.MessageCountDetails.ScheduledMessageCount.ToString(CultureInfo.CurrentCulture)},
                        new[] {TransferMessageCount, queueDescription.MessageCountDetails.TransferMessageCount.ToString(CultureInfo.CurrentCulture)},
                        new[] {TransferDeadLetterMessageCount, queueDescription.MessageCountDetails.TransferDeadLetterMessageCount.ToString(CultureInfo.CurrentCulture)},
                        new[] {MessageCount, queueDescription.MessageCount.ToString(CultureInfo.CurrentCulture)}
                    });
            }
            if (entityDescription is SubscriptionDescription)
            {
                var subscriptionDescription = entityDescription as SubscriptionDescription;
                subscriptionDescription = serviceBusHelper.GetSubscription(subscriptionDescription.TopicPath, subscriptionDescription.Name);
                entityDescription = subscriptionDescription;
                propertyList.AddRange(new[]{new[]{ActiveMessageCount, subscriptionDescription.MessageCountDetails.ActiveMessageCount.ToString(CultureInfo.CurrentCulture)},
                                            new[]{ScheduledMessageCount, subscriptionDescription.MessageCountDetails.ScheduledMessageCount.ToString(CultureInfo.CurrentCulture)},
                                            new[]{TransferMessageCount, subscriptionDescription.MessageCountDetails.TransferMessageCount.ToString(CultureInfo.CurrentCulture)},
                                            new[]{TransferDeadLetterMessageCount, subscriptionDescription.MessageCountDetails.TransferDeadLetterMessageCount.ToString(CultureInfo.CurrentCulture)},
                                            new[]{MessageCount, subscriptionDescription.MessageCount.ToString(CultureInfo.CurrentCulture)}});
            }

            if (InvokeRequired)
            {
                Invoke(new Action(() =>
                {
                    lock (this)
                    {
                        if (stopping)
                        {
                            return;
                        }
                        propertyListView.Items.Clear();
                        foreach (var array in propertyList)
                        {
                            propertyListView.Items.Add(new ListViewItem(array));
                        }
                    }
                }));
            }
            else
            {
                lock (this)
                {
                    if (stopping)
                    {
                        return;
                    }
                    propertyListView.Items.Clear();
                    foreach (var array in propertyList)
                    {
                        propertyListView.Items.Add(new ListViewItem(array));
                    }
                }
            }
        }
#endif

        internal Task ShutdownAsync()
        {
            shuttingDown = true;
            if (!IsDisposed) Enabled = false;
            return StopListener();
        }

        private Task StopListener()
        {
            if (stopListenerTask != null) return stopListenerTask;
            stopListenerTask = StopListenerCoreAsync();
            return stopListenerTask;
        }

        private async Task StopListenerCoreAsync()
        {
            try { await DrainListenerCoreAsync(); }
            catch (Exception ex)
            {
                // Cleanup has attempted every resource. Keep a failed SDK close visible without
                // trapping the containing window in a permanently faulted close task.
                try { HandleException(ex); } catch { }
            }
        }

        private async Task DrainListenerCoreAsync()
        {
            stopping = true;
            timer?.Stop();
            timer?.Dispose();
            timer = null;
            dateTime = DateTime.MinValue;
            cancellationTokenSource?.Cancel();
            // Cancellation interrupts startup; finish that operation before closing its processor.
            try { await startProcessorTask; }
            catch (Exception ex) { try { HandleException(ex); } catch { } }
            var currentSessionProcessor = sessionProcessor;
            var currentProcessor = processor;
            var currentClient = serviceBusClient;
            sessionProcessor = null;
            processor = null;
            serviceBusClient = null;
            try
            {
                // Stop drains callbacks while the UI remains available for tracking/statistics.
                if (currentSessionProcessor != null)
                {
                    try { await currentSessionProcessor.StopProcessingAsync(); }
                    finally { await currentSessionProcessor.DisposeAsync(); }
                }
            }
            finally
            {
                try
                {
                    if (currentProcessor != null)
                    {
                        try { await currentProcessor.StopProcessingAsync(); }
                        finally { await currentProcessor.DisposeAsync(); }
                    }
                }
                finally
                {
                    try
                    {
                        try { if (currentClient != null) await currentClient.DisposeAsync(); }
                        finally { await graphTask; }
                    }
                    finally
                    {
                        sessionMessageCounts.Clear();
                        try { if (stopLog != null) await stopLog(); }
                        finally { stopping = false; }
                    }
                }
            }
        }

        private void RefreshGraph()
        {
            try
            {
                long max = 10;
                graph = checkBoxGraph.Checked;
                while (!cancellationTokenSource.IsCancellationRequested)
                {
                    long receiveMessageNumber = 0;
                    long receiveTotalTime = 0;
                    long sizeTotal = 0;
                    long cycles = 0;
                    while (receiveMessageNumber < max && cycles < max)
                    {
                        cycles++;
                        var ok = blockingCollection.TryTake(out var tuple, 10);
                        if (!ok)
                        {
                            continue;
                        }
                        receiveMessageNumber += tuple.Item1;
                        receiveTotalTime += tuple.Item2;
                        sizeTotal += tuple.Item3;
                        if (receiveMessageNumber > max)
                        {
                            max = receiveMessageNumber;
                        }
                    }
                    if (receiveMessageNumber > 0)
                    {
                        var receiveTuple = new Tuple<long, long, long>(receiveMessageNumber, receiveTotalTime, sizeTotal);
                        if (InvokeRequired)
                        {
                            Invoke(new Action<long, long, long, bool>(InternalUpdateStatistics),
                                   new object[] { receiveTuple.Item1, 
                                                  receiveTuple.Item2, 
                                                  receiveTuple.Item3,
                                                  graph});
                        }
                        else
                        {
                            InternalUpdateStatistics(receiveTuple.Item1,
                                                     receiveTuple.Item2,
                                                     receiveTuple.Item3,
                                                     graph);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        /// <summary>
        /// Updates the statistics and graph on the control.
        /// </summary>
        /// <param name="messageNumber">Elapsed time.</param>
        /// <param name="elapsedMilliseconds">Elapsed time.</param>
        /// <param name="size">Message size.</param>
        private void UpdateStatistics(long messageNumber, long elapsedMilliseconds, long size)
        {
            blockingCollection.Add(new Tuple<long, long, long>(messageNumber, elapsedMilliseconds, size));
        }

        /// <summary>
        /// Updates the statistics and graph on the control.
        /// </summary>
        /// <param name="messageNumber">Elapsed time.</param>
        /// <param name="elapsedMilliseconds">Elapsed time.</param>
        /// <param name="size">Message size.</param>
        /// <param name="chartEnabled">True if the chart is enabled, false otherwise.</param>
        private void InternalUpdateStatistics(long messageNumber, long elapsedMilliseconds, long size, bool chartEnabled)
        {
            lock (this)
            {
                var elapsedSeconds = (double)elapsedMilliseconds / 1000;

                if (elapsedSeconds > receiverMaximumTime)
                {
                    receiverMaximumTime = elapsedSeconds;
                }
                if (elapsedSeconds < receiverMinimumTime)
                {
                    receiverMinimumTime = elapsedSeconds;
                }
                receiverTotalTime += elapsedSeconds;
                receiverMessageSizeTotal += size;
                receiverMessageNumber += messageNumber;
                receiverAverageTime = receiverMessageNumber > 0 ? receiverTotalTime / receiverMessageNumber : 0;
                receiverMessagesPerSecond = receiverTotalTime > 0 ? receiverMessageNumber / receiverTotalTime : 0;
                receiverMessageSizePerSecond = receiverTotalTime > 0 ? receiverMessageSizeTotal / (receiverTotalTime * 1024) : 0;

                txtMessagesPerSecond.Text = string.Format(LabelFormat, receiverMessagesPerSecond);
                txtMessagesPerSecond.Refresh();
                txtMessagesTotal.Text = receiverMessageNumber.ToString(CultureInfo.InvariantCulture);
                txtMessagesTotal.Refresh();
                txtAverageDuration.Text = string.Format(LabelFormat, receiverAverageTime);
                txtAverageDuration.Refresh();
                txtMessageSizePerSecond.Text = string.Format(LabelFormat, receiverMessageSizePerSecond);
                txtAverageDuration.Refresh();

                if (!chartEnabled)
                {
                    return;
                }
                chart.Series["ReceiverLatency"].Points.AddXY(receiverMessageNumber, elapsedSeconds * averageTimeScale);
                chart.Series["ReceiverThroughput"].Points.AddXY(receiverMessageNumber, receiverMessagesPerSecond * eventDataPerSecondScale);
                chart.Series["MessageSizePerSecond"].Points.AddXY(receiverMessageNumber, receiverMessageSizePerSecond * messageSizePerSecondScale);
            }
        }

        private long GetElapsedTime()
        {
            lock (this)
            {
                if (dateTime == DateTime.MinValue)
                {
                    dateTime = DateTime.Now;
                    return 0;
                }
                var now = DateTime.Now;
                var elapsed = now - dateTime;
                dateTime = now;
                return elapsed.Milliseconds;
            }
        }

        private void ListenerControl_Load(object sender, EventArgs e)
        {
            Control control = this;
            parentForm = control.Parent;
            while (parentForm != null && !(parentForm is Form))
            {
                parentForm = parentForm.Parent;
            }
#if NETFRAMEWORK
            if (parentForm is ContainerForm)
            {
                containerForm = parentForm as ContainerForm;
            }
#endif
        }

        private void cboReceivedMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            checkBoxAutoComplete.Enabled = cboReceivedMode.SelectedIndex == 1;
        }

        private void grouperOptions_CustomPaint(PaintEventArgs e)
        {
            var pen = new Pen(SystemColors.ActiveBorder, 1);
            e.Graphics.DrawRectangle(pen,
                                     cboReceivedMode.Location.X - 1,
                                     cboReceivedMode.Location.Y - 1,
                                     cboReceivedMode.Size.Width + 1,
                                     cboReceivedMode.Size.Height + 1);
        }

        private void checkBoxAutoComplete_CheckedChanged(object sender, EventArgs e)
        {
            autoComplete = checkBoxAutoComplete.Checked;
        }

        private async void checkBoxLogging_CheckedChanged(object sender, EventArgs e)
        {
            logging = checkBoxLogging.Checked;
            if (checkBoxLogging.Checked)
            {
                if (startLog != null)
                {
                    startLog();
                }
            }
            else
            {
                if (stopLog != null)
                {
                    await stopLog();
                }
            }
        }

        private void checkBoxVerbose_CheckedChanged(object sender, EventArgs e)
        {
            verbose = checkBoxVerbose.Checked;
        }

        private void checkBoxTrackMessages_CheckedChanged(object sender, EventArgs e)
        {
            tracking = checkBoxTrackMessages.Checked;
        }

        private void checkBoxGraph_CheckedChanged(object sender, EventArgs e)
        {
            graph = checkBoxGraph.Checked;
        }

        private void cboMessagesPerSecond_SelectedIndexChanged(object sender, EventArgs e)
        {
            eventDataPerSecondScale = (double)cboMessagesPerSecond.SelectedItem;
        }

        private void cboAverageTime_SelectedIndexChanged(object sender, EventArgs e)
        {
            averageTimeScale = (double)cboAverageDuration.SelectedItem;
        }

        private void cboMessageSizePerSecond_SelectedIndexChanged(object sender, EventArgs e)
        {
            messageSizePerSecondScale = (double)cboMessageSizePerSecond.SelectedItem;
        }

        private void messagesDataGridView_DataError(object sender, DataGridViewDataErrorEventArgs e)
        {
            e.Cancel = true;
        }

        private void ListenerControl_Paint(object sender, PaintEventArgs e)
        {
            e.Graphics.DrawRectangle(new Pen(SystemColors.ActiveBorder, 1),
                                   cboReceiverInspector.Location.X - 1,
                                   cboReceiverInspector.Location.Y - 1,
                                   cboReceiverInspector.Size.Width + 1,
                                   cboReceiverInspector.Size.Height + 1);
        }

        private async void DisposeAfterShutdownAsync()
        {
            try { await ShutdownAsync(); }
            catch (Exception ex) { try { HandleException(ex); } catch { } }
            finally
            {
                ListenerShutdownCoordinator.Shared.Unregister(ShutdownAsync);
                disposalReady = true;
                Dispose();
            }
        }

        /// <summary> 
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            try
            {
                if (disposing && !disposalReady)
                {
                    if (!disposalStarted)
                    {
                        disposalStarted = true;
                        DisposeAfterShutdownAsync();
                    }
                    return;
                }

                if (disposing && (components != null))
                {
                    components.Dispose();
                }

                if (blockingCollection != null)
                {
                    blockingCollection.Dispose();
                }

                if (messageCollection != null)
                {
                    messageCollection.Dispose();
                }

                if (cancellationTokenSource != null)
                {
                    cancellationTokenSource.Dispose();
                }

#if NETFRAMEWORK
                if (receiverBrokeredMessageInspector != null)
                {
                    var disposable = receiverBrokeredMessageInspector as IDisposable;
                    if (disposable != null)
                    {
                        disposable.Dispose();
                    }
                }
#endif

                for (var i = 0; i < Controls.Count; i++)
                {
                    Controls[i].Dispose();
                }



                base.Dispose(disposing);
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void copyEntityInformationToClipboardMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                Clipboard.Clear();
                var builder = new StringBuilder();
                const string delimiter = ",";

                // Setup the columns
                for (var i = 0; i < propertyListView.Columns.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(delimiter);
                    }
                    builder.Append(propertyListView.Columns[i].Text);
                }
                builder.AppendLine();

                // Build the data row by row
                for (var i = 0; i < propertyListView.Items.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.AppendLine();
                    }
                    for (var j = 0; j < propertyListView.Columns.Count; j++)
                    {
                        if (j > 0)
                        {
                            builder.Append(delimiter);
                        }
                        builder.Append(propertyListView.Items[i].SubItems[j].Text);
                    }
                }

                Clipboard.SetText(builder.ToString());
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void saveSelectedMessageToolStripMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                if (currentMessageRowIndex < 0)
                {
                    return;
                }
                var bindingList = messagesBindingSource.DataSource as BindingList<BrokeredMessage>;
                if (bindingList == null)
                {
                    return;
                }
                if (string.IsNullOrWhiteSpace(txtMessageText.Text))
                {
                    return;
                }
                saveFileDialog.Title = SaveAsTitle;
                saveFileDialog.DefaultExt = JsonExtension;
                saveFileDialog.Filter = JsonFilter;
                saveFileDialog.FileName = CreateFileName();
                if (saveFileDialog.ShowDialog() != DialogResult.OK ||
                    string.IsNullOrWhiteSpace(saveFileDialog.FileName))
                {
                    return;
                }
                if (File.Exists(saveFileDialog.FileName))
                {
                    File.Delete(saveFileDialog.FileName);
                }
                using (var writer = new StreamWriter(saveFileDialog.FileName))
                {
                    writer.Write(MessageSerializationHelper.Serialize(bindingList[currentMessageRowIndex], txtMessageText.Text));
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private void saveSelectedMessagesToolStripMenuItem_Click(object sender, EventArgs e)
        {
            try
            {
                if (messagesDataGridView.SelectedRows.Count <= 0)
                {
                    return;
                }
                var messages = messagesDataGridView.SelectedRows.Cast<DataGridViewRow>().Select(r => r.DataBoundItem as BrokeredMessage);
                IEnumerable<BrokeredMessage> brokeredMessages = messages as BrokeredMessage[] ?? messages.ToArray();
                if (!brokeredMessages.Any())
                {
                    return;
                }
                saveFileDialog.Title = SaveAsTitle;
                saveFileDialog.DefaultExt = JsonExtension;
                saveFileDialog.Filter = JsonFilter;
                saveFileDialog.FileName = CreateFileName();
                if (saveFileDialog.ShowDialog() != DialogResult.OK ||
                    string.IsNullOrWhiteSpace(saveFileDialog.FileName))
                {
                    return;
                }
                if (File.Exists(saveFileDialog.FileName))
                {
                    File.Delete(saveFileDialog.FileName);
                }
                using (var writer = new StreamWriter(saveFileDialog.FileName))
                {
#if NETFRAMEWORK
                    var bodies = brokeredMessages.Select(bm => serviceBusHelper.GetMessageText(bm,
                        MainForm.SingletonMainForm.UseAscii, out _));
#else
                    var bodies = brokeredMessages.Select(message => message.BodyText);
#endif
                    writer.Write(MessageSerializationHelper.Serialize(brokeredMessages, bodies));
                }
            }
            catch (Exception ex)
            {
                HandleException(ex);
            }
        }

        private string CreateFileName()
        {
            return string.Format(MessageFileFormat,
#if NETFRAMEWORK
                                 CultureInfo.CurrentCulture.TextInfo.ToTitleCase(serviceBusHelper.Namespace),
#else
                                 serviceBusHelper?.FullyQualifiedNamespace ?? "Offline",
#endif
                                 DateTime.Now.ToString(CultureInfo.InvariantCulture).Replace('/', '-').Replace(':', '-'));
        }
        #endregion
    }
}
