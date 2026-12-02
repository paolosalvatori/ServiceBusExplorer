using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml.Linq;
using Azure;
using Azure.Core.Pipeline;
using Azure.Messaging.EventGrid.Namespaces;
using Microsoft.Azure.NotificationHubs;
using Newtonsoft.Json.Linq;
using ServiceBusExplorer.Forms;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests;

[Collection(PilotDesktopCollection.Name)]
public sealed class ServiceEditorCompatibilityTests
{
    [Fact]
    public Task OpenEditSaveAndReopenRegistrationPreservesExistingFields() => DesktopTestThread.Run(async () =>
    {
        var record = new FcmV1TemplateRegistrationDescription("synthetic-token", "{\"order\":1}", new[] { "orders" })
        {
            RegistrationId = "123456789", TemplateName = "orders-template"
        };
        XNamespace atom = "http://www.w3.org/2005/Atom";
        var stored = XElement.Parse(record.Serialize());
        stored.AddFirst(new XElement(stored.Name.Namespace + "ETag", "1"));
        var entry = new XElement(atom + "entry", new XElement(atom + "content", new XAttribute("type", "application/xml"),
            stored));
        var requests = new List<string>();
        using var http = new HttpClient(new Handler(async request =>
        {
            requests.Add(request.Method.Method);
            Assert.Contains("/registrations/123456789", request.RequestUri.AbsolutePath);
            if (request.Method == HttpMethod.Put)
            {
                Assert.Equal("\"1\"", Assert.Single(request.Headers.GetValues("If-Match")));
                entry = XElement.Parse(await request.Content.ReadAsStringAsync());
                // The SDK sends the registration ID in the URI. The service restores it in its response.
                var id = entry.Descendants().Single(node => node.Name.LocalName == "RegistrationId");
                id.RemoveAttributes();
                id.Value = "123456789";
            }
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(entry.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "application/atom+xml")
            };
            response.Headers.TryAddWithoutValidation("ETag", "\"1\"");
            return response;
        }));
        var client = new NotificationHubClient("Endpoint=sb://offline.invalid/;SharedAccessKeyName=offline;SharedAccessKey=b2ZmbGluZQ==",
            "test-hub", new NotificationHubSettings { HttpClient = http });
        using var main = new MainForm("");
        const string edit = "{\"order\":2}";
        await WithDialog<TextForm>(main, () => main.EditRegistrationAsync(client, record.RegistrationId), dialog =>
        {
            Assert.Equal("{\"order\":1}", dialog.Content);
            dialog.Controls.Find("txtContent", true).Single().Text = edit;
            ((Button)dialog.Controls.Find("btnOk", true).Single()).PerformClick();
        });
        await WithDialog<TextForm>(main, () => main.EditRegistrationAsync(client, record.RegistrationId), dialog =>
        {
            Assert.Equal(edit, dialog.Content);
            dialog.DialogResult = DialogResult.Cancel;
        });
        Assert.Equal(new[] { "GET", "PUT", "GET" }, requests);
        foreach (var value in new[] { "123456789", "orders-template", "synthetic-token", "orders" })
            Assert.Contains(entry.Descendants(), node => node.Value == value);
    });

    [Fact]
    public Task PublishDialogDeliversTypedCloudEventAndCancelSendsNothing() => DesktopTestThread.Run(async () =>
    {
        var bodies = new List<string>();
        using var http = new HttpClient(new Handler(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/topics/orders:publish", request.RequestUri.AbsolutePath);
            bodies.Add(await request.Content.ReadAsStringAsync());
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));
        var sender = new EventGridSenderClient(new Uri("https://offline.invalid"), "orders", new AzureKeyCredential("offline"),
            new EventGridSenderClientOptions { Transport = new HttpClientTransport(http) });
        using var main = new MainForm("");
        await WithDialog<PublishEventForm>(main, () => main.PublishEventAsync(sender, "orders"), dialog =>
        {
            dialog.Controls.Find("txtEventSource", true).Single().Text = "/phase3/desktop";
            dialog.Controls.Find("txtEventType", true).Single().Text = "Phase3.Compatibility";
            dialog.Controls.Find("txtEventInfo", true).Single().Text = "{\"marker\":\"phase3\",\"count\":3}";
            ((Button)dialog.Controls.Find("btnSubmit", true).Single()).PerformClick();
        });
        await WithDialog<PublishEventForm>(main, () => main.PublishEventAsync(sender, "orders"),
            dialog => dialog.DialogResult = DialogResult.Cancel);
        var sent = JObject.Parse(Assert.Single(bodies));
        Assert.Equal("/phase3/desktop", (string)sent["source"]);
        Assert.Equal("Phase3.Compatibility", (string)sent["type"]);
        Assert.Equal("phase3", (string)sent["data"]["marker"]);
        Assert.Equal(3, (int)sent["data"]["count"]);
        Assert.False(string.IsNullOrEmpty((string)sent["id"]));
    });

    private static async Task WithDialog<T>(MainForm main, Func<Task> start, Action<T> interact) where T : Form
    {
        using var timer = new System.Windows.Forms.Timer { Interval = 20 };
        bool opened = false;
        Exception error = null;
        timer.Tick += (_, _) =>
        {
            var dialog = main.OwnedForms.OfType<T>().SingleOrDefault();
            if (dialog == null || !dialog.Visible) return;
            timer.Stop();
            opened = true;
            try { interact(dialog); }
            catch (Exception ex) { error = ex; dialog.DialogResult = DialogResult.Cancel; }
        };
        timer.Start();
        await start();
        if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        Assert.True(opened, "The production dialog did not open.");
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => reply(request);
    }
}
