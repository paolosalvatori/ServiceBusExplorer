using System;
using Azure.Identity;
using Azure.Identity.Broker;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;

namespace ServiceBusExplorer.Helpers
{
    internal static class DesktopEntraConnection
    {
        internal static string NamespaceHost(string name)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Contains('.') || Uri.CheckHostName(name) != UriHostNameType.Dns ||
                !System.Text.RegularExpressions.Regex.IsMatch(name, @"\A[a-zA-Z][a-zA-Z0-9-]{4,48}[a-zA-Z0-9]\z",
                    System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                throw new ArgumentException("Enter the public Azure namespace name without a domain or path.");
            return name + ".servicebus.windows.net";
        }

        internal static InteractiveBrowserCredentialOptions CredentialOptions(string tenant, bool useBroker, IntPtr owner)
        {
            var tenantId = "organizations";
            if (!string.IsNullOrWhiteSpace(tenant))
            {
                if (!Guid.TryParse(tenant, out var parsed)) throw new ArgumentException("Enter a tenant GUID or leave it blank.");
                tenantId = parsed.ToString("D");
            }
            if (useBroker && owner == IntPtr.Zero) throw new ArgumentException("Windows broker sign-in requires an owner window.");
            InteractiveBrowserCredentialOptions options = useBroker
                ? new InteractiveBrowserCredentialBrokerOptions(owner) : new InteractiveBrowserCredentialOptions();
            options.TenantId = tenantId;
            return options;
        }

        internal static DesktopServiceBusConnection Create(string host, InteractiveBrowserCredentialOptions options)
        {
            var credential = new InteractiveBrowserCredential(options);
            return new DesktopServiceBusConnection(new ServiceBusClient(host, credential), new ServiceBusAdministrationClient(host, credential));
        }
    }
}
