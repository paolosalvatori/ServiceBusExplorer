using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;

namespace ServiceBusExplorer.Helpers
{
    public static class SessionBrowser
    {
        // Takes ownership of this operation's client; no session receiver is opened.
        public static async Task<List<SessionInfo>> ListAsync(ServiceBusClient client,
            string entityPath, string subscriptionName, CancellationToken cancellationToken)
        {
            try
            {
                return await ListOnClientAsync(client, entityPath, subscriptionName, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                await client.DisposeAsync().ConfigureAwait(false);
            }
        }

        // Keep a desktop connection alive when browsing sessions on its shared client.
        internal static async Task<List<SessionInfo>> ListOnClientAsync(ServiceBusClient client,
            string entityPath, string subscriptionName, CancellationToken cancellationToken)
        {
            var sessions = subscriptionName == null
                ? client.GetMessageSessionsAsync(entityPath, cancellationToken)
                : client.GetMessageSessionsAsync(entityPath, subscriptionName, cancellationToken);
            var result = new List<SessionInfo>();
            await foreach (var sessionId in sessions.ConfigureAwait(false))
                result.Add(new SessionInfo(sessionId));
            return result;
        }
    }
}
