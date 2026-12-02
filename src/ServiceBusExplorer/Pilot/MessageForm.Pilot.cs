using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using ServiceBusExplorer.Helpers;

namespace ServiceBusExplorer.Forms
{
    public partial class MessageForm
    {
        private void ConfigureEditorLayout()
        {
            // Dock to the final splitter panels. Anchoring these children records provisional
            // distances while the nested split containers are still being scaled.
            grouperMessageText.Padding = new Padding(LogicalToDeviceUnits(16), LogicalToDeviceUnits(32),
                LogicalToDeviceUnits(18), LogicalToDeviceUnits(17));
            txtMessageText.Dock = DockStyle.Fill;

            grouperMessageCustomProperties.Padding = new Padding(LogicalToDeviceUnits(16), LogicalToDeviceUnits(32),
                LogicalToDeviceUnits(14), 0);
            propertiesDataGridView.Dock = DockStyle.Fill;
            propertiesDataGridView.BringToFront(); // Reserve the bottom-docked legend before filling the panel.

            chkAutoindent.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            grouperMessageText.Layout += (sender, args) =>
                chkAutoindent.Left = grouperMessageText.ClientSize.Width - LogicalToDeviceUnits(32) - chkAutoindent.Width;
            grouperMessageText.PerformLayout();
        }

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        internal string SendDestination { get; set; }
        private CancellationTokenSource sending;
        private Task pendingSend = Task.CompletedTask;
        private bool closeAfterSend;

        private void btnSubmit_Click(object sender, EventArgs e)
        {
            if (sending != null) { sending.Cancel(); return; }
            if (serviceBusHelper == null) return;
            using var destination = new ParameterForm("Send message", new[] { "Queue or topic" }, new[] { SendDestination ?? "" }, new[] { false });
            if (destination.ShowDialog(this) != DialogResult.OK) return;
            pendingSend = SendMessageAsync(destination.ParameterValues[0]);
        }

        private async Task SendMessageAsync(string destination)
        {
            using var cancellation = new CancellationTokenSource();
            sending = cancellation;
            var label = btnSubmit.Text;
            btnSubmit.Text = "Cancel send";
            try
            {
                await serviceBusHelper.SendAsync(destination, CreateMessageForSend(), cancellation.Token);
                writeToLog($"Sent message to {destination}.");
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { writeToLog("Send canceled."); }
            catch (Exception ex) { HandleException(ex); }
            finally
            {
                sending = null;
                if (!IsDisposed)
                {
                    btnSubmit.Text = label;
                    if (closeAfterSend) BeginInvoke(new Action(Close));
                }
            }
        }

        internal Task CancelSendAsync()
        {
            sending?.Cancel();
            return pendingSend;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (sending != null)
            {
                closeAfterSend = true;
                e.Cancel = true;
                sending.Cancel();
            }
            base.OnFormClosing(e);
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            saveFileDialog.Title = SaveAsTitle;
            saveFileDialog.Filter = "Framework JSON template (*.json)|*.json|AMQP wire message (*.amqp)|*.amqp";
            saveFileDialog.DefaultExt = "json";
            saveFileDialog.FileName = System.IO.Path.GetFileNameWithoutExtension(CreateFileName());
            if (saveFileDialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                DesktopMessageFile.Save(saveFileDialog.FileName, CreateEditedMessage(false));
            }
            catch (Exception ex) { HandleException(ex); }
        }

        internal DesktopMessage CreateMessageForSend() => CreateEditedMessage(chkNewMessageId.Checked);

        private DesktopMessage CreateEditedMessage(bool generateMessageId)
        {
            bindingSource.EndEdit();
            var outgoing = brokeredMessage.CopyForSend();
            outgoing.Properties.Clear();
            foreach (MessagePropertyInfo property in bindingSource.List)
            {
                if (string.IsNullOrWhiteSpace(property.Key)) continue;
                if (brokeredMessage.Properties.TryGetValue(property.Key, out var original) &&
                    property.Type == GetShortValueTypeName(original) && Equals(property.Value, original))
                {
                    // Preserve AMQP types outside the list of editable CLR conversions.
                    outgoing.Properties.Add(property.Key, original);
                    continue;
                }
                if (!Types.Contains(property.Type)) throw new FormatException($"Unknown property type for {property.Key}.");
                var type = Type.GetType("System." + property.Type, throwOnError: true);
                outgoing.Properties.Add(property.Key, type.IsInstanceOfType(property.Value) ? property.Value :
                    TypeDescriptor.GetConverter(type).ConvertFromString(property.ValueAsString));
            }
            if (txtMessageText.Text != initialMessageText) outgoing.BodyText = txtMessageText.Text;
            if (generateMessageId) outgoing.MessageId = Guid.NewGuid().ToString();
            return outgoing;
        }
    }
}
