using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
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
                bindingSource.EndEdit();
                var properties = new Dictionary<string, object>();
                foreach (MessagePropertyInfo property in bindingSource.List)
                {
                    if (string.IsNullOrWhiteSpace(property.Key)) continue;
                    if (!Types.Contains(property.Type)) throw new FormatException($"Unknown property type for {property.Key}.");
                    var type = Type.GetType("System." + property.Type, throwOnError: true);
                    properties.Add(property.Key, type.IsInstanceOfType(property.Value) ? property.Value :
                        TypeDescriptor.GetConverter(type).ConvertFromString(property.ValueAsString));
                }
                if (txtMessageText.Text != initialMessageText) brokeredMessage.BodyText = txtMessageText.Text;
                if (chkNewMessageId.Checked) brokeredMessage.MessageId = Guid.NewGuid().ToString();
                brokeredMessage.Properties.Clear();
                foreach (var property in properties) brokeredMessage.Properties.Add(property);
                await serviceBusHelper.SendAsync(destination.ParameterValues[0], brokeredMessage);
                writeToLog($"Sent message to {destination.ParameterValues[0]}.");
            }
            catch (Exception ex) { HandleException(ex); }
            finally { if (!IsDisposed) btnSubmit.Enabled = true; }
        }
    }
}
