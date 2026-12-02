using System;
using System.IO;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests
{
    public sealed class SavedConnectionCompatibilityTests
    {
        [Fact]
        public async Task OriginalConfigurationReopensNamedSasAndScopedEntraWithoutChangingIt()
        {
            string directory = Directory.CreateTempSubdirectory().FullName;
            try
            {
                var app = Path.Combine(directory, "app.config");
                var user = Path.Combine(directory, "user.config");
                const string xml = """
                    <configuration><configSections><section name="serviceBusNamespaces" type="System.Configuration.DictionarySectionHandler, System.Configuration.ConfigurationManager"/></configSections>
                    <appSettings><add key="useAmqpWebSockets" value="true"/></appSettings><serviceBusNamespaces>
                    <add key="Work" value="Endpoint=sb://sample.servicebus.windows.net/;SharedAccessKeyName=listen;SharedAccessKey=ZmFrZQ==;EntityPath=sample-queue;TransportType=Amqp"/>
                    <add key="Entra" value="Endpoint=sample.servicebus.windows.net;AuthMode=AAD;TransportType=Amqp;EntityPath=sample-topic/Subscriptions/sample-sub"/>
                    <add key="SASConnectionString" value="placeholder"/>
                    </serviceBusNamespaces></configuration>
                    """;
                File.WriteAllText(app, xml);
                var config = TwoFilesConfiguration.OpenMapped(app, user, ConfigFileUse.ApplicationConfig);
                var profiles = MainForm.ReadSavedConnections(config);
                Assert.Equal(2, profiles.Count);
                var useWebSockets = config.GetBoolValue(ConfigurationParameters.UseAmqpWebSockets, false);
                await using var sas = MainForm.CreateSavedConnection(profiles["work"], useWebSockets);
                await using var entra = MainForm.CreateSavedConnection(profiles["Entra"], useWebSockets);
                Assert.Equal(ServiceBusTransportType.AmqpWebSockets, sas.TransportType);
                Assert.Equal(ServiceBusTransportType.AmqpWebSockets, entra.TransportType);
                Assert.Equal("sample-queue", sas.EntityScope);
                Assert.Equal("sample-topic/Subscriptions/sample-sub", entra.EntityScope);
                Assert.Equal(xml, File.ReadAllText(app));
                Assert.False(File.Exists(user));
            }
            finally { Directory.Delete(directory, true); }
        }

        [Theory]
        [InlineData("", false, false, ServiceBusTransportType.AmqpTcp)]
        [InlineData("", true, false, ServiceBusTransportType.AmqpWebSockets)]
        [InlineData(";TransportType=Amqp", true, false, ServiceBusTransportType.AmqpWebSockets)]
        [InlineData(";TransportType=AmqpTcp", true, false, ServiceBusTransportType.AmqpTcp)]
        [InlineData(";TransportType=AmqpWebSockets", false, false, ServiceBusTransportType.AmqpWebSockets)]
        [InlineData(";TransportType=Amqp", true, true, ServiceBusTransportType.AmqpTcp)]
        [InlineData(";TransportType=AmqpWebSockets", true, true, ServiceBusTransportType.AmqpTcp)]
        public async Task SavedTransportHonorsExplicitChoicesAndKeepsTheEmulatorOnTcp(
            string transportField, bool useWebSockets, bool emulator, ServiceBusTransportType expected)
        {
            var host = emulator ? "localhost" : "sample.servicebus.windows.net";
            var profile = $"Endpoint=sb://{host}/;SharedAccessKeyName=listen;SharedAccessKey=ZmFrZQ==" + transportField +
                (emulator ? ";UseDevelopmentEmulator=true" : "");
            await using var connection = MainForm.CreateSavedConnection(profile, useWebSockets);
            Assert.Equal(expected, connection.TransportType);
        }

        [Theory]
        [InlineData("Endpoint=sb://untrusted.example/;AuthMode=AAD;TenantId=secret-marker")]
        [InlineData("Endpoint=sb://sample.servicebus.windows.net/;AuthMode=AAD;TransportType=NetMessaging;EntityPath=secret-marker")]
        [InlineData("Endpoint=sb://sample.servicebus.windows.net/;AuthMode=AAD;unexpected=secret-marker")]
        public void UnsupportedSavedOptionsDoNotDiscloseOrBroadenCredentials(string profile)
        {
            var error = Assert.Throws<NotSupportedException>(() => MainForm.CreateSavedConnection(profile));
            Assert.DoesNotContain("secret-marker", error.ToString());
        }
    }
}
