using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;

namespace ServiceBusExplorer.Helpers
{
    public sealed partial class DesktopServiceBusConnection
    {
        public async Task<IReadOnlyList<string>> GetTopicsAsync(CancellationToken cancellationToken = default)
        {
            if (entityScope != null)
                return Array.Empty<string>();

            var names = new List<string>();
            await foreach (var topic in administration.GetTopicsAsync(cancellationToken).ConfigureAwait(false))
                names.Add(topic.Name);
            return names;
        }

        public async Task<IReadOnlyList<string>> GetSubscriptionsAsync(string topic, CancellationToken cancellationToken = default)
        {
            EnsureEntityScope(topic);
            var names = new List<string>();
            await foreach (var subscription in administration.GetSubscriptionsAsync(topic, cancellationToken).ConfigureAwait(false))
                names.Add(subscription.SubscriptionName);
            return names;
        }

        public async Task<IReadOnlyList<DesktopMessage>> PeekMessagesAsync(string entity, string subscription,
            int count, CancellationToken cancellationToken = default)
        {
            EnsureEntityScope(entity, subscription);
            await using var receiver = CreateReceiver(entity, subscription);
            var received = await receiver.PeekMessagesAsync(count, cancellationToken: cancellationToken).ConfigureAwait(false);
            return received.Select(message => new DesktopMessage(message)).ToList();
        }

        public async Task<IReadOnlyList<string>> BrowseSessionsAsync(string entity, string subscription,
            CancellationToken cancellationToken = default)
        {
            EnsureEntityScope(entity, subscription);
            var sessions = await SessionBrowser.ListOnClientAsync(client, entity, subscription, cancellationToken).ConfigureAwait(false);
            return sessions.Select(session => session.SessionId).ToList();
        }

        // Keep the same receiver and lock alive until the operator has chosen a disposition.
        // Inspect on the caller's context. On errors disposal leaves the message eligible for redelivery.
        public async Task<bool> ReceiveAndSettleAsync(string entity, string subscription, string sessionId,
            Func<DesktopMessage, Task<bool>> shouldComplete, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(shouldComplete);
            EnsureEntityScope(entity, subscription);
            cancellationToken.ThrowIfCancellationRequested();
            await using var receiver = sessionId == null ? CreateReceiver(entity, subscription) :
                subscription == null
                    ? await client.AcceptSessionAsync(entity, sessionId, cancellationToken: cancellationToken)
                    : await client.AcceptSessionAsync(entity, subscription, sessionId, cancellationToken: cancellationToken);

            var message = await receiver.ReceiveMessageAsync(TimeSpan.FromSeconds(5), cancellationToken);
            if (message == null) return false;

            var complete = await shouldComplete(new DesktopMessage(message)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (complete)
                await receiver.CompleteMessageAsync(message, cancellationToken).ConfigureAwait(false);
            else
                await receiver.AbandonMessageAsync(message, cancellationToken: cancellationToken).ConfigureAwait(false);
            return true;
        }

        private ServiceBusReceiver CreateReceiver(string entity, string subscription) =>
            subscription == null ? client.CreateReceiver(entity) : client.CreateReceiver(entity, subscription);

        private void EnsureEntityScope(string entity, string subscription = null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(entity);
            if (subscription != null) ArgumentException.ThrowIfNullOrWhiteSpace(subscription);
            if (entityScope == null || string.Equals(entityScope, entity, StringComparison.OrdinalIgnoreCase)) return;
            if (subscription != null && string.Equals(entityScope, $"{entity}/Subscriptions/{subscription}",
                StringComparison.OrdinalIgnoreCase)) return;
            throw new ArgumentException("The requested entity is outside the connection's entity scope.", nameof(entity));
        }
    }
}
