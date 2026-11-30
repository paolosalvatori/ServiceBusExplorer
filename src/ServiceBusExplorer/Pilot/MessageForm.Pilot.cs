using System;
using System.ComponentModel;
using System.Windows.Forms;
using ServiceBusExplorer.Helpers;

namespace ServiceBusExplorer.Forms
{
    public partial class MessageForm
    {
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

        internal DesktopMessage CreateMessageForSend()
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
            if (chkNewMessageId.Checked) outgoing.MessageId = Guid.NewGuid().ToString();
            return outgoing;
        }
    }
}
