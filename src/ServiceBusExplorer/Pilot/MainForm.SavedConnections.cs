using System;
using System.Collections;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Helpers;

namespace ServiceBusExplorer.Forms
{
    public partial class MainForm
    {
        private void RefreshSavedConnections()
        {
            var items = savedConnectionsToolStripMenuItem.DropDownItems;
            while (items.Count > 0) items[0].Dispose();
            try
            {
                foreach (var key in ReadSavedConnections().Keys.OrderBy(k => k, StringComparer.CurrentCultureIgnoreCase))
                {
                    items.Add(key.Replace("&", "&&"), null, async (_, __) => await ConnectSavedAsync(key));
                }
            }
            catch (Exception) { WriteToLog("Saved connections could not be read. Check the configured settings file."); }
            savedConnectionsToolStripMenuItem.Enabled = items.Count > 0;
        }

        private static Dictionary<string, string> ReadSavedConnections()
        {
            var config = TwoFilesConfiguration.Create(TwoFilesConfiguration.GetCurrentConfigFileUse());
            return ReadSavedConnections(config);
        }

        internal static Dictionary<string, string> ReadSavedConnections(TwoFilesConfiguration config)
        {
            var profiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var entries = config.GetHashtableFromSection("serviceBusNamespaces");
            if (entries != null)
            {
                foreach (DictionaryEntry entry in entries)
                {
                    if (entry.Key is string key && entry.Value is string value && !string.IsNullOrWhiteSpace(value) &&
                        key != "SASConnectionString" && key != "CustomConnectionString")
                        profiles.Add(key, value);
                }
            }
            var defaultProfile = config.GetStringValue(ConfigurationParameters.MicrosoftServiceBusConnectionString);
            if (!string.IsNullOrWhiteSpace(defaultProfile))
                profiles.TryAdd(ConfigurationParameters.MicrosoftServiceBusConnectionString, defaultProfile);
            return profiles;
        }

        private async Task ConnectSavedAsync(string name)
        {
            try
            {
                var config = TwoFilesConfiguration.Create(TwoFilesConfiguration.GetCurrentConfigFileUse());
                if (!ReadSavedConnections(config).TryGetValue(name, out var value))
                {
                    WriteToLog("The named connection was not found in the configured settings.");
                    return;
                }
                var useAmqpWebSockets = config.GetBoolValue(ConfigurationParameters.UseAmqpWebSockets, false, WriteToLog);
                await ConnectAsync(() => CreateSavedConnection(value, useAmqpWebSockets), (bus, token) => bus.GetQueuesAsync(token));
            }
            catch (Exception) { WriteToLog("The saved connection could not be read. Check the configured settings file."); }
        }

        internal static DesktopServiceBusConnection CreateSavedConnection(string value, bool useAmqpWebSockets = false)
        {
            // Profiles may contain a SAS credential. Parser diagnostics can include user-supplied values.
            try
            {
                var fields = new DbConnectionStringBuilder { ConnectionString = value };
                var transport = useAmqpWebSockets ? ServiceBusTransportType.AmqpWebSockets : ServiceBusTransportType.AmqpTcp;
                if (fields.TryGetValue("TransportType", out var transportValue))
                {
                    var token = transportValue.ToString();
                    if (token.Equals("AmqpWebSockets", StringComparison.OrdinalIgnoreCase))
                        transport = ServiceBusTransportType.AmqpWebSockets;
                    else if (token.Equals("AmqpTcp", StringComparison.OrdinalIgnoreCase))
                        transport = ServiceBusTransportType.AmqpTcp;
                    else if (!token.Equals("Amqp", StringComparison.OrdinalIgnoreCase))
                        throw new FormatException();
                    fields.Remove("TransportType");
                }
                if (!fields.TryGetValue("AuthMode", out var authMode))
                {
                    var allowed = new[] { "Endpoint", "SharedAccessKeyName", "SharedAccessKey", "SharedAccessSignature", "EntityPath", "UseDevelopmentEmulator" };
                    if (!fields.Keys.Cast<string>().All(k => allowed.Contains(k, StringComparer.OrdinalIgnoreCase)))
                        throw new FormatException();
                    if (fields.TryGetValue("UseDevelopmentEmulator", out var emulator) &&
                        bool.TryParse(emulator.ToString(), out var isEmulator) && isEmulator)
                        transport = ServiceBusTransportType.AmqpTcp;
                    return new DesktopServiceBusConnection(fields.ConnectionString, transport);
                }

                if (!authMode.ToString().Equals("AAD", StringComparison.OrdinalIgnoreCase) ||
                    !fields.Keys.Cast<string>().All(k => new[] { "AuthMode", "Endpoint", "TenantId", "EntityPath" }.Contains(k, StringComparer.OrdinalIgnoreCase)))
                    throw new FormatException();
                var address = (string)fields["Endpoint"];
                var endpoint = new Uri(address.Contains("://") ? address : "sb://" + address);
                if (endpoint.Scheme != "sb" || endpoint.Port != -1 || endpoint.UserInfo.Length != 0 ||
                    endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0 || endpoint.AbsolutePath != "/" ||
                    !endpoint.Host.EndsWith(".servicebus.windows.net", StringComparison.OrdinalIgnoreCase))
                    throw new FormatException();
                var tenant = fields.TryGetValue("TenantId", out var tenantValue) ? tenantValue.ToString() : null;
                if (!string.IsNullOrEmpty(tenant) && !Guid.TryParse(tenant, out _) &&
                    !tenant.Equals("organizations", StringComparison.OrdinalIgnoreCase) &&
                    !(tenant.Contains('.') && Uri.CheckHostName(tenant) == UriHostNameType.Dns))
                    throw new FormatException();
                var scope = fields.TryGetValue("EntityPath", out var path) ? path.ToString() : null;
                return new DesktopServiceBusConnection(endpoint.Host, EntraCredentialFactory.CreateNewSdkTokenCredential(tenant), scope, transport);
            }
            catch (Exception ex) when (ex is FormatException || ex is ArgumentException || ex is KeyNotFoundException)
            {
                throw new NotSupportedException("This saved profile uses an invalid or unsupported connection format. Open it in the Framework application.");
            }
        }
    }
}
