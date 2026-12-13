using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using ServiceBusExplorer.ServiceBus.Helpers;

namespace ServiceBusExplorer.Helpers
{
    internal sealed class DesktopServiceBusConnection : IAsyncDisposable
    {
        private readonly ServiceBusClient client;
        private readonly ServiceBusAdministrationClient administration;

        internal DesktopServiceBusConnection(string connectionString)
        {
            // The Azure SDK normalizes the endpoint to its host when parsing the connection string.
            var settings = new DbConnectionStringBuilder { ConnectionString = connectionString };
            var properties = ServiceBusConnectionStringProperties.Parse(connectionString);
            if (!settings.TryGetValue("Endpoint", out var rawEndpoint) ||
                !Uri.TryCreate(rawEndpoint as string, UriKind.Absolute, out var endpoint) ||
                endpoint.Scheme != "sb" || endpoint.AbsolutePath != "/" ||
                endpoint.Query.Length != 0 || endpoint.Fragment.Length != 0 ||
                endpoint.UserInfo.Length != 0 || properties.EntityPath != null ||
                string.IsNullOrWhiteSpace(properties.SharedAccessKeyName) ||
                string.IsNullOrWhiteSpace(properties.SharedAccessKey) || properties.SharedAccessSignature != null)
            {
                throw new ArgumentException("Enter a namespace SAS connection string with a shared access key name and key.");
            }

            var helper = new ServiceBusHelper2(null) { ConnectionString = connectionString };
            administration = helper.CreateAdministrationClient();
            client = helper.CreateServiceBusClient();
        }

        internal DesktopServiceBusConnection(ServiceBusClient client, ServiceBusAdministrationClient administration)
        {
            this.client = client;
            this.administration = administration;
        }

        internal string FullyQualifiedNamespace => client.FullyQualifiedNamespace;

        internal async Task<IReadOnlyList<string>> GetQueuesAsync(CancellationToken cancellationToken)
        {
            var names = new List<string>();
            await foreach (var queue in administration.GetQueuesAsync(cancellationToken).ConfigureAwait(false))
            {
                if (!queue.RequiresSession) names.Add(queue.Name);
            }
            return names;
        }

        internal async Task<IReadOnlyList<string>> GetTopicsAsync(CancellationToken cancellationToken)
        {
            var names = new List<string>();
            await foreach (var topic in administration.GetTopicsAsync(cancellationToken).ConfigureAwait(false))
            {
                names.Add(topic.Name);
            }
            return names;
        }

        internal async Task<IReadOnlyList<string>> GetSubscriptionsAsync(string topic, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);

            var names = new List<string>();
            await foreach (var subscription in administration.GetSubscriptionsAsync(topic, cancellationToken).ConfigureAwait(false))
            {
                if (IsNonSessionSubscription(subscription, topic)) names.Add(subscription.SubscriptionName);
            }
            return names;
        }

        private static bool IsNonSessionSubscription(SubscriptionProperties properties, string topic) =>
            !properties.RequiresSession && string.Equals(properties.TopicName, topic, StringComparison.OrdinalIgnoreCase);

        internal async Task<IReadOnlyList<QueueRuntimeProperties>> GetQueueRuntimePropertiesAsync(
            IReadOnlyCollection<string> queues, CancellationToken cancellationToken)
        {
            var results = new List<QueueRuntimeProperties>();
            var requestedQueues = new HashSet<string>(queues, StringComparer.OrdinalIgnoreCase);
            if (requestedQueues.Count == 0) return results;
            await foreach (var queue in administration.GetQueuesRuntimePropertiesAsync(cancellationToken).ConfigureAwait(false))
            {
                if (requestedQueues.Contains(queue.Name)) results.Add(queue);
            }
            return results;
        }

        internal async Task<QueueRuntimeProperties> GetQueueRuntimePropertiesAsync(
            string queue, CancellationToken cancellationToken)
        {
            return (await administration.GetQueueRuntimePropertiesAsync(queue, cancellationToken).ConfigureAwait(false)).Value;
        }

        private async Task RequireNonSessionQueueAsync(string queue, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(queue))
                throw new ArgumentException("Select a non-session queue.", nameof(queue));

            var properties = (await administration.GetQueueAsync(queue, cancellationToken).ConfigureAwait(false)).Value;
            if (properties.RequiresSession || !string.Equals(properties.Name, queue, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The pilot requires a non-session queue.");
        }

        internal async Task<ServiceBusReceivedMessage> PeekMessageAsync(string queue, CancellationToken cancellationToken)
        {
            await RequireNonSessionQueueAsync(queue, cancellationToken).ConfigureAwait(false);
            await using var receiver = client.CreateReceiver(queue);
            return await receiver.PeekMessageAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        internal async Task<ServiceBusReceivedMessage> PeekMessageAsync(
            string topic, string subscription, CancellationToken cancellationToken)
        {
            await RequireNonSessionSubscriptionAsync(topic, subscription, cancellationToken).ConfigureAwait(false);
            await using var receiver = client.CreateReceiver(topic, subscription);
            return await receiver.PeekMessageAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        }

        internal async Task RequireNonSessionSubscriptionAsync(string topic, string subscription, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            ArgumentException.ThrowIfNullOrWhiteSpace(subscription);

            var properties = (await administration.GetSubscriptionAsync(topic, subscription, cancellationToken).ConfigureAwait(false)).Value;
            if (!IsNonSessionSubscription(properties, topic) ||
                !string.Equals(properties.SubscriptionName, subscription, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Select a non-session subscription on the selected topic.");

            cancellationToken.ThrowIfCancellationRequested();
        }

        internal async Task<ServiceBusProcessor> CreateSubscriptionProcessorAsync(string topic, string subscription, CancellationToken cancellationToken)
        {
            await RequireNonSessionSubscriptionAsync(topic, subscription, cancellationToken).ConfigureAwait(false);
            return client.CreateProcessor(topic, subscription, new ServiceBusProcessorOptions
            {
                ReceiveMode = ServiceBusReceiveMode.PeekLock,
                AutoCompleteMessages = false,
                MaxConcurrentCalls = 2,
                MaxAutoLockRenewalDuration = TimeSpan.Zero
            });
        }

        internal async Task SendAsync(string queue, ServiceBusMessage message, CancellationToken cancellationToken)
        {
            await RequireNonSessionQueueAsync(queue, cancellationToken).ConfigureAwait(false);
            await SendValidatedAsync(queue, message, cancellationToken).ConfigureAwait(false);
        }

        internal async Task SendToTopicAsync(string topic, ServiceBusMessage message, CancellationToken cancellationToken)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(topic);
            if (!string.IsNullOrEmpty(message.SessionId))
                throw new InvalidOperationException("Session sends are unavailable in the topic pilot.");

            var properties = (await administration.GetTopicAsync(topic, cancellationToken).ConfigureAwait(false)).Value;
            if (!string.Equals(properties.Name, topic, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The selected topic could not be verified.");

            await SendValidatedAsync(topic, message, cancellationToken).ConfigureAwait(false);
        }

        private async Task SendValidatedAsync(string entity, ServiceBusMessage message, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await using var sender = client.CreateSender(entity);
            await sender.SendMessageAsync(message, cancellationToken).ConfigureAwait(false);
        }

        internal async Task<ServiceBusProcessor> CreateProcessorAsync(string queue, ServiceBusProcessorOptions options,
            CancellationToken cancellationToken)
        {
            await RequireNonSessionQueueAsync(queue, cancellationToken).ConfigureAwait(false);
            options.ReceiveMode = ServiceBusReceiveMode.PeekLock;
            return client.CreateProcessor(queue, options);
        }

        public ValueTask DisposeAsync() => client.DisposeAsync();
    }
}
