using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.Utilities.Helpers;

namespace ServiceBusExplorer.Forms
{
    public partial class MessageForm
    {
        private string entityName;
        private bool composingForTopic;
        private bool sending;
        private bool ownerClosing;
        internal bool IsSending => sending;

        internal void SetOwnerClosing(bool value)
        {
            ownerClosing = value;
            if (serviceBusHelper != null && !IsDisposed) btnSubmit.Enabled = !value && !sending;
        }

        internal static MessageForm CreateComposer(string queue, DesktopServiceBusConnection connection, WriteToLogDelegate log)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(queue);
            ArgumentNullException.ThrowIfNull(connection);
            return new MessageForm(new DesktopMessage(new ServiceBusMessage()), connection, log, queue);
        }

        internal static MessageForm CreateTopicComposer(string topic, DesktopServiceBusConnection connection, WriteToLogDelegate log)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentNullException.ThrowIfNull(connection);
            return new MessageForm(new DesktopMessage(new ServiceBusMessage()), connection, log, topic, forTopic: true);
        }

        internal static MessageForm CreatePeekViewer(string queue, ServiceBusReceivedMessage message, WriteToLogDelegate log) =>
            CreateViewer(queue, new DesktopMessage(message), log);

        internal static MessageForm CreateViewer(string queue, DesktopMessage message, WriteToLogDelegate log) =>
            new MessageForm(message, null, log, queue);

        private void ConfigurePilotEditor(string entity, bool forTopic)
        {
            entityName = entity;
            composingForTopic = forTopic;
            var composing = serviceBusHelper != null;
            Text = forTopic ? $"Compose message for topic {entity}" :
                composing ? $"Compose message for {entity}" : $"View message from {entity}";
            ConfigureEditorLayout();
            cboSenderInspector.Visible = false;
            lblReceiverInspector.Visible = false;
            chkRemove.Visible = false;
            btnSave.Visible = false;
            cboBodyType.Enabled = false;
            btnSubmit.Text = "Send";
            btnSubmit.Visible = composing;
            btnSubmit.Enabled = composing;
            chkNewMessageId.Visible = composing;
            chkAutoindent.Enabled = false;
            if (!composing)
            {
                legend.Visible = false;
                txtMessageText.ReadOnly = true;
                propertiesDataGridView.ReadOnly = true;
                propertiesDataGridView.AllowUserToAddRows = false;
                propertiesDataGridView.AllowUserToDeleteRows = false;
                messagePropertyGrid.SelectedObject = new
                {
                    brokeredMessage.MessageId,
                    brokeredMessage.Label,
                    brokeredMessage.ContentType,
                    brokeredMessage.CorrelationId,
                    brokeredMessage.SessionId,
                    brokeredMessage.ReplyTo,
                    brokeredMessage.ReplyToSessionId,
                    brokeredMessage.To,
                    brokeredMessage.PartitionKey,
                    brokeredMessage.TimeToLive,
                    brokeredMessage.SequenceNumber,
                    brokeredMessage.EnqueuedTimeUtc
                };
            }
            FormClosing += (_, args) =>
            {
                if (sending && args.CloseReason == CloseReason.UserClosing) args.Cancel = true;
            };
        }

        private void ConfigureEditorLayout()
        {
            // Dock to the final splitter panels. Anchoring these children records provisional
            // distances while the nested split containers are still being scaled.
            grouperMessageText.Padding = new Padding(LogicalToDeviceUnits(16), LogicalToDeviceUnits(32),
                LogicalToDeviceUnits(18), LogicalToDeviceUnits(17));
            txtMessageText.Dock = DockStyle.Fill;

            grouperMessageProperties.Padding = new Padding(LogicalToDeviceUnits(16), LogicalToDeviceUnits(32),
                LogicalToDeviceUnits(16), LogicalToDeviceUnits(16));
            messagePropertyGrid.Dock = DockStyle.Fill;
            // Older WinForms defaults leave the property-name column too narrow in the pilot.
            var divider = messagesSplitContainer.ClientSize.Width - messagesSplitContainer.SplitterWidth
                - LogicalToDeviceUnits(360);
            if (divider >= messagesSplitContainer.Panel1MinSize &&
                divider < messagesSplitContainer.SplitterDistance)
            {
                messagesSplitContainer.SplitterDistance = divider;
            }

            grouperMessageCustomProperties.Padding = new Padding(LogicalToDeviceUnits(16), LogicalToDeviceUnits(32),
                LogicalToDeviceUnits(14), 0);
            propertiesDataGridView.Dock = DockStyle.Fill;
            propertiesDataGridView.BringToFront(); // Reserve the bottom-docked legend before filling the panel.

            chkAutoindent.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            grouperMessageText.Layout += (sender, args) =>
                chkAutoindent.Left = grouperMessageText.ClientSize.Width - LogicalToDeviceUnits(32) - chkAutoindent.Width;
            grouperMessageText.PerformLayout();
        }

        private async void btnSubmit_Click(object sender, EventArgs e) => await SendComposedMessageAsync();

        internal async Task SendComposedMessageAsync()
        {
            if (serviceBusHelper == null || sending || ownerClosing) return;
            sending = true;
            btnSubmit.Enabled = false;
            try
            {
                var message = CreateMessageForSend().ToServiceBusMessage();
                if (composingForTopic)
                    await serviceBusHelper.SendToTopicAsync(entityName, message, default);
                else
                    await serviceBusHelper.SendAsync(entityName, message, default);
                writeToLog($"Sent message to {entityName}.");
            }
            catch (Exception ex) { HandleException(ex); }
            finally
            {
                sending = false;
                if (!IsDisposed) btnSubmit.Enabled = !ownerClosing;
            }
        }

        internal DesktopMessage CreateMessageForSend()
        {
            if (serviceBusHelper == null) throw new InvalidOperationException("This message is read-only.");
            bindingSource.EndEdit();
            var outgoing = brokeredMessage.CopyForSend();
            outgoing.Properties.Clear();
            foreach (MessagePropertyInfo property in bindingSource.List)
            {
                if (string.IsNullOrWhiteSpace(property.Key))
                {
                    if (property.Value != null)
                        throw new FormatException("Enter a name for each custom property with a value.");
                    continue;
                }
                if (outgoing.Properties.ContainsKey(property.Key))
                    throw new FormatException($"A custom property named '{property.Key}' already exists. Use a unique name for each property.");
                if (!Types.Contains(property.Type)) throw new FormatException($"Unknown property type for {property.Key}.");
                var type = Type.GetType("System." + property.Type, throwOnError: true);
                outgoing.Properties.Add(property.Key, type.IsInstanceOfType(property.Value) ? property.Value :
                    TypeDescriptor.GetConverter(type).ConvertFromString(property.ValueAsString));
            }
            if (txtMessageText.Text != initialMessageText) outgoing.BodyText = txtMessageText.Text;
            if (chkNewMessageId.Checked) outgoing.MessageId = Guid.NewGuid().ToString();
            return outgoing;
        }
    }
}
