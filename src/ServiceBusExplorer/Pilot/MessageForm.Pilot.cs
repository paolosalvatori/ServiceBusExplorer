using System;
using System.ComponentModel;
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

        private async void btnSubmit_Click(object sender, EventArgs e)
        {
            if (serviceBusHelper == null) return;
            using var destination = new ParameterForm("Send message", new[] { "Queue or topic" }, new[] { "" });
            if (destination.ShowDialog(this) != DialogResult.OK) return;
            btnSubmit.Enabled = false;
            try
            {
                await serviceBusHelper.SendAsync(destination.ParameterValues[0], CreateMessageForSend());
                writeToLog($"Sent message to {destination.ParameterValues[0]}.");
            }
            catch (Exception ex) { HandleException(ex); }
            finally { if (!IsDisposed) btnSubmit.Enabled = true; }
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
