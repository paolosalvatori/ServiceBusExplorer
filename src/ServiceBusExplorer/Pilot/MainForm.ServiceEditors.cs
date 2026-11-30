using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure;
using Azure.Messaging.EventGrid.Namespaces;
using EventGridExplorerLibrary;
using Microsoft.Azure.NotificationHubs;
using Newtonsoft.Json.Linq;
using ServiceBusExplorer.NotificationHubs.Helpers;

namespace ServiceBusExplorer.Forms
{
    public partial class MainForm
    {
        partial void RegisterServiceEditorActions()
        {
            var registrations = actionsToolStripMenuItem.DropDownItems.Add("Edit Notification Hubs JSON template");
            registrations.Click += async (_, __) => await RunServiceActionAsync(registrations, EditRegistrationAsync);
            var events = actionsToolStripMenuItem.DropDownItems.Add("Publish Event Grid event");
            events.Click += async (_, __) => await RunServiceActionAsync(events, PublishEventAsync);
        }

        private async Task RunServiceActionAsync(ToolStripItem action, Func<Task> operation)
        {
            action.Enabled = false;
            try
            {
                await operation();
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (!closing) HandleException(ex);
            }
            finally
            {
                if (!closing && !IsDisposed) action.Enabled = true;
            }
        }

        private static ParameterForm ServiceCredentials(string title, string[] fields, string secretField)
        {
            var prompt = new ParameterForm(title, fields, new string[fields.Length], new bool[fields.Length]);
            var secret = (TextBox)prompt.Controls.Find("txt" + secretField, true).Single();
            secret.UseSystemPasswordChar = true;
            return prompt;
        }

        private async Task EditRegistrationAsync()
        {
            const string secret = "Notification Hubs connection string";
            using var prompt = ServiceCredentials("Open registration", new[] { secret, "Hub name", "Registration ID" }, secret);
            if (prompt.ShowDialog(this) != DialogResult.OK) return;

            var values = prompt.ParameterValues;
            using var transport = new HttpClient();
            var client = new NotificationHubClient(values[0], values[1], new NotificationHubSettings { HttpClient = transport });
            await EditRegistrationAsync(client, values[2]);
        }

        internal async Task EditRegistrationAsync(INotificationHubClient client, string registrationId)
        {
            var registration = await client.GetRegistrationAsync<RegistrationDescription>(registrationId, lifetime.Token);
            if (closing || lifetime.IsCancellationRequested) return;
            var original = RegistrationTemplateEditor.ReadBody(registration);
            JToken.Parse(original);
            using var editor = new TextForm("Edit registration template", "JSON body template", original, hideOpen: true);
            if (editor.ShowDialog(this) != DialogResult.OK || editor.Content == original) return;

            JToken.Parse(editor.Content);
            RegistrationTemplateEditor.UpdateProperty(registration, "BodyTemplate", editor.Content);
            await client.UpdateRegistrationAsync(registration, lifetime.Token);
            WriteToLog("Updated registration " + registrationId + ".");
        }

        private async Task PublishEventAsync()
        {
            const string secret = "Topic access key";
            using var prompt = ServiceCredentials("Event Grid namespace topic",
                new[] { "Namespace topics hostname", "Topic name", secret }, secret);
            if (prompt.ShowDialog(this) != DialogResult.OK) return;

            var values = prompt.ParameterValues;
            var endpoint = new NamespaceTopicEndpoint(values[0]);
            var sender = new EventGridSenderClient(endpoint.Address, values[1], new AzureKeyCredential(values[2]));
            await PublishEventAsync(sender, values[1]);
        }

        internal async Task PublishEventAsync(EventGridSenderClient sender, string topic)
        {
            using var editor = new PublishEventForm(WriteToLog);
            if (editor.ShowDialog(this) != DialogResult.OK) return;
            var cloudEvent = EventGridLibrary.CreatePublishEvent(editor.EventSource, editor.EventType, editor.EventInfo);
            await sender.SendAsync(cloudEvent, lifetime.Token);
            WriteToLog("Published event " + cloudEvent.Id + " to topic " + topic + ".");
        }
    }
}
