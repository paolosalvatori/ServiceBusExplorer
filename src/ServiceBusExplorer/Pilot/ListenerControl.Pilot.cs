using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;

namespace ServiceBusExplorer.Controls
{
    public partial class ListenerControl
    {
        private int refreshing;
        private SortableBindingList<DesktopMessage> filteredMessages;

        private async void timer_Elapsed(object sender, System.Timers.ElapsedEventArgs e)
        {
            if (stopping || System.Threading.Interlocked.Exchange(ref refreshing, 1) != 0) return;
            try
            {
                var stats = await serviceBusHelper.GetQueueRuntimePropertiesAsync(queueName);
                if (!IsDisposed && !Disposing && !stopping)
                    BeginInvoke(new Action(() =>
                    {
                        if (shuttingDown || stopping) return;
                        propertyListView.Items.Clear();
                        propertyListView.Items.Add(new ListViewItem(new[] { MessageCount, stats.TotalMessageCount.ToString() }));
                        propertyListView.Items.Add(new ListViewItem(new[] { ActiveMessageCount, stats.ActiveMessageCount.ToString() }));
                        propertyListView.Items.Add(new ListViewItem(new[] { DeadletterCount, stats.DeadLetterMessageCount.ToString() }));
                        propertyListView.Items.Add(new ListViewItem(new[] { ScheduledMessageCount, stats.ScheduledMessageCount.ToString() }));
                    }));
            }
            catch (Exception ex) { if (!shuttingDown && !stopping) HandleException(ex); }
            finally { System.Threading.Interlocked.Exchange(ref refreshing, 0); }
        }

        private async Task ResubmitSelectedMessages()
        {
            if (serviceBusHelper == null) return;
            using var dialog = new ParameterForm("Forward messages", new[] { "Queue or topic" }, new[] { queueName }, new[] { false });
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
            try
            {
                var messages = messagesDataGridView.SelectedRows.Cast<DataGridViewRow>().Select(row => (DesktopMessage)row.DataBoundItem).ToList();
                if (messages.Count == 0) return;
                await serviceBusHelper.SendBatchAsync(dialog.ParameterValues[0], messages);
                writeToLog(string.Format(MessageSentMessage, messages.Count, dialog.ParameterValues[0]));
            }
            catch (Exception ex) { HandleException(ex); }
        }

        private void pictFindMessages_Click(object sender, EventArgs e)
        {
            using var dialog = new ParameterForm("Filter messages", new[] { "Message ID contains" }, new[] { messagesFilterExpression ?? "" }, new[] { true });
            if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
            messagesFilterExpression = dialog.ParameterValues[0];
            filteredMessages = string.IsNullOrEmpty(messagesFilterExpression) ? null :
                new SortableBindingList<DesktopMessage>(messageBindingList.Where(MatchesMessageFilter).ToList());
            messagesBindingSource.DataSource = filteredMessages ?? messageBindingList;
        }

        private bool MatchesMessageFilter(DesktopMessage message) =>
            message.MessageId?.IndexOf(messagesFilterExpression, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
