using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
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
            if (name != null && (name.Contains('.') || name.Contains('/') || name.Contains('\\')))
                throw new ArgumentException("Enter the public Azure namespace name without a domain or path.");
            if (string.IsNullOrEmpty(name) || Uri.CheckHostName(name) != UriHostNameType.Dns ||
                !System.Text.RegularExpressions.Regex.IsMatch(name, @"\A[a-zA-Z][a-zA-Z0-9-]{4,48}[a-zA-Z0-9]\z",
                    System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100)))
                throw new ArgumentException("Use 6 to 50 letters, digits or hyphens. Start the namespace name with a letter and end with a letter or digit.");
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

        internal static bool IsBrokerLoadFailure(Exception error)
        {
            for (var cause = error; cause != null; cause = cause.InnerException)
            {
                if (cause is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException ||
                    cause is Microsoft.Identity.Client.MsalClientException { ErrorCode: "wam_runtime_init_failed" })
                    return true;
            }
            return false;
        }

        internal sealed class DiscoveryTimeoutException : TimeoutException
        {
            internal DiscoveryTimeoutException() : base("Microsoft Entra sign-in or queue discovery timed out. Connect again to retry.") { }
        }

        internal static async Task<IReadOnlyList<string>> DiscoverQueuesAsync(
            DesktopServiceBusConnection candidate, TimeSpan timeout, CancellationToken token)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(timeout);
            try { return await candidate.GetQueuesAsync(deadline.Token); }
            catch (OperationCanceledException) when (deadline.IsCancellationRequested && !token.IsCancellationRequested)
            {
                throw new DiscoveryTimeoutException();
            }
        }

        internal static TokenCredential CreateCredential(InteractiveBrowserCredentialOptions options) =>
            options is InteractiveBrowserCredentialBrokerOptions
                ? new InteractiveBrowserCredential(options)
                : new DesktopBrowserCredential(options);

        internal static DesktopServiceBusConnection Create(string host, InteractiveBrowserCredentialOptions options)
        {
            var credential = CreateCredential(options);
            return new DesktopServiceBusConnection(new ServiceBusClient(host, credential), new ServiceBusAdministrationClient(host, credential));
        }
    }
}
