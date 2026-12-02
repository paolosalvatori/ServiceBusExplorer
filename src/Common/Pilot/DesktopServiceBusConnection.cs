using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Messaging.ServiceBus;
using Azure.Messaging.ServiceBus.Administration;
using ServiceBusExplorer.ServiceBus.Helpers;

namespace ServiceBusExplorer.Helpers
{
    /// <summary>Service Bus operations available to the desktop pilot.</summary>
    public sealed partial class DesktopServiceBusConnection : IAsyncDisposable
    {
        private readonly ServiceBusClient client;
        private readonly ServiceBusAdministrationClient administration;
        private readonly string entityScope;
        private readonly Uri namespaceEndpoint;

        public DesktopServiceBusConnection(string connectionString) : this(connectionString, ServiceBusTransportType.AmqpTcp) { }

        public DesktopServiceBusConnection(string connectionString, ServiceBusTransportType transportType)
        {
            var properties = ServiceBusConnectionStringProperties.Parse(connectionString);
            entityScope = properties.EntityPath;
            namespaceEndpoint = properties.Endpoint;
            var helper = new ServiceBusHelper2(null) { ConnectionString = connectionString, TransportType = transportType };
            administration = CreateAdministrationClient(properties, helper);
            client = helper.CreateServiceBusClient();
        }

        public DesktopServiceBusConnection(string fullyQualifiedNamespace, TokenCredential credential)
            : this(fullyQualifiedNamespace, credential, null, ServiceBusTransportType.AmqpTcp) { }

        public DesktopServiceBusConnection(string fullyQualifiedNamespace, TokenCredential credential,
            string entityScope = null, ServiceBusTransportType transportType = ServiceBusTransportType.AmqpTcp)
        {
            ArgumentNullException.ThrowIfNull(credential);
            namespaceEndpoint = new UriBuilder("sb", fullyQualifiedNamespace).Uri;
            if (entityScope != null)
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(entityScope);
                if (entityScope.Split('/').Any(part => part.Length == 0 || part == "." || part == "..") ||
                    entityScope.IndexOfAny(new[] { '\\', '#', '?', '%' }) >= 0 || entityScope.Contains("://"))
                    throw new ArgumentException("Expected a relative Service Bus entity path.", nameof(entityScope));
            }
            this.entityScope = entityScope;
            var helper = new ServiceBusHelper2(null)
            {
                FullyQualifiedNamespace = fullyQualifiedNamespace,
                TransportType = transportType,
                EntraTokenCredential = credential
            };
            client = helper.CreateServiceBusClient();
            administration = helper.CreateAdministrationClient();
        }

        public string FullyQualifiedNamespace => client.FullyQualifiedNamespace;
        public string EntityScope => entityScope;
        public ServiceBusTransportType TransportType => client.TransportType;

        public async Task<IReadOnlyList<string>> GetQueuesAsync(CancellationToken cancellationToken = default)
        {
            // An entity SAS cannot enumerate the namespace. Leave authorization to the service
            // for operations on the entity designated by the original connection string.
            if (entityScope != null)
                return new[] { entityScope };

            var names = new List<string>();
            await foreach (var queue in administration.GetQueuesAsync(cancellationToken).ConfigureAwait(false))
                names.Add(queue.Name);
            return names;
        }

        public async Task<IReadOnlyList<QueueRuntimeProperties>> GetQueueRuntimePropertiesAsync(
            CancellationToken cancellationToken = default)
        {
            if (entityScope != null)
                return new[] { await GetQueueRuntimePropertiesAsync(entityScope, cancellationToken).ConfigureAwait(false) };

            var queues = new List<QueueRuntimeProperties>();
            await foreach (var queue in administration.GetQueuesRuntimePropertiesAsync(cancellationToken).ConfigureAwait(false))
                queues.Add(queue);
            return queues;
        }

        public async Task<QueueRuntimeProperties> GetQueueRuntimePropertiesAsync(string queue,
            CancellationToken cancellationToken = default)
        {
            if (entityScope != null && !string.Equals(entityScope, queue, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The requested queue is outside the connection's entity scope.", nameof(queue));

            return (await administration.GetQueueRuntimePropertiesAsync(queue, cancellationToken).ConfigureAwait(false)).Value;
        }

        private static ServiceBusAdministrationClient CreateAdministrationClient(
            ServiceBusConnectionStringProperties properties, ServiceBusHelper2 helper)
        {
            var options = new ServiceBusAdministrationClientOptions(ServiceBusAdministrationClientOptions.ServiceVersion.V2021_05);
            var connectionSettings = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = helper.ConnectionString };
            if (connectionSettings.TryGetValue("UseDevelopmentEmulator", out var emulator) && Convert.ToBoolean(emulator, CultureInfo.InvariantCulture))
            {
                // The emulator serves management on a different port from its AMQP listener.
                var endpoint = new UriBuilder(properties.Endpoint);
                if (endpoint.Port == -1 || endpoint.Port == 5672) endpoint.Port = 5300;
                connectionSettings["Endpoint"] = endpoint.Uri.AbsoluteUri;
                return new ServiceBusAdministrationClient(connectionSettings.ConnectionString, options);
            }
            if (properties.EntityPath == null && properties.SharedAccessSignature == null)
                return helper.CreateAdministrationClient();

            // The administration SDK signs for the namespace by default. An entity key needs
            // its original entity audience on every request, including retries.
            var resource = new UriBuilder(properties.Endpoint) { Scheme = "https", Port = -1, Path = properties.EntityPath ?? "" }.Uri;
            if (properties.EntityPath != null &&
                resource.GetComponents(UriComponents.Path, UriFormat.Unescaped) != properties.EntityPath)
                throw new ArgumentException("EntityPath must identify a relative Service Bus entity.");

            return EntityScopedSasPolicy.CreateClient(properties.Endpoint, options, () =>
                properties.SharedAccessSignature ?? CreateEntitySignature(properties, resource));
        }

        private static string CreateEntitySignature(ServiceBusConnectionStringProperties properties, Uri resource)
        {
            var audience = Uri.EscapeDataString(resource.AbsoluteUri);
            var expiry = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            var signature = HMACSHA256.HashData(Encoding.UTF8.GetBytes(properties.SharedAccessKey),
                Encoding.UTF8.GetBytes(audience + "\n" + expiry));
            return $"SharedAccessSignature sr={audience}&sig={Uri.EscapeDataString(Convert.ToBase64String(signature))}&se={expiry}&skn={Uri.EscapeDataString(properties.SharedAccessKeyName)}";
        }

        public Task<IReadOnlyList<DesktopMessage>> PeekMessagesAsync(
            string queue, int count, CancellationToken cancellationToken = default) =>
            PeekMessagesAsync(queue, null, count, cancellationToken);

        public async Task SendAsync(string entity, DesktopMessage message, CancellationToken cancellationToken = default)
        {
            var outbound = PrepareForSend(entity, message);
            await using var sender = client.CreateSender(entity);
            await sender.SendMessageAsync(outbound, cancellationToken).ConfigureAwait(false);
        }

        public async Task SendBatchAsync(string entity, IReadOnlyList<DesktopMessage> messages,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(messages);
            EnsureEntityScope(entity);
            if (messages.Count == 0) return;

            var outbound = messages.Select(message => PrepareForSend(entity, message)).ToArray();
            await using var sender = client.CreateSender(entity);
            await SendPreparedBatchesAsync(sender, outbound, cancellationToken).ConfigureAwait(false);
        }

        internal static async Task SendPreparedBatchesAsync(ServiceBusSender sender, IReadOnlyList<ServiceBusMessage> messages,
            CancellationToken cancellationToken)
        {
            var confirmed = 0;
            try
            {
                while (confirmed < messages.Count)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var first = messages[confirmed];
                    using var batch = await sender.CreateMessageBatchAsync(cancellationToken).ConfigureAwait(false);
                    if (!batch.TryAddMessage(first))
                    {
                        // Premium can allow a larger single AMQP message than the batch envelope.
                        await sender.SendMessageAsync(first, cancellationToken).ConfigureAwait(false);
                        confirmed++;
                        continue;
                    }

                    var end = confirmed + 1;
                    while (end < messages.Count &&
                           GetBatchRoute(messages[end]) == GetBatchRoute(first) &&
                           batch.TryAddMessage(messages[end]))
                        end++;

                    await sender.SendMessagesAsync(batch, cancellationToken).ConfigureAwait(false);
                    confirmed = end;
                }
            }
            catch (OperationCanceledException ex) when (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(ForwardingStopped(confirmed, messages.Count, ex), ex, cancellationToken);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(ForwardingStopped(confirmed, messages.Count, ex), ex);
            }
        }

        private static (string Session, string Partition, string ViaPartition) GetBatchRoute(ServiceBusMessage message) =>
            (message.SessionId, message.PartitionKey, message.TransactionPartitionKey);

        private static string ForwardingStopped(int confirmed, int total, Exception cause) =>
            $"Forwarding stopped after Service Bus acknowledged {confirmed} of {total} messages. " +
            $"Check the destination before retrying unconfirmed messages. {cause.Message}";

        internal ServiceBusMessage PrepareForSend(string entity, DesktopMessage message)
        {
            ArgumentNullException.ThrowIfNull(message);
            EnsureEntityScope(entity);
            var outbound = message.CopyForSend().ToServiceBusMessage();
            foreach (var key in outbound.ApplicationProperties.Keys
                .Where(key => Constants.AlwaysOmittedProperties.Contains(key, StringComparer.OrdinalIgnoreCase)).ToArray())
                outbound.ApplicationProperties.Remove(key);
            WcfReplayEnvelope.Retarget(outbound, () => new UriBuilder("sb", namespaceEndpoint.Host)
            {
                Path = namespaceEndpoint.AbsolutePath.TrimEnd('/') + "/" + entity
            }.Uri);
            return outbound;
        }

        public ServiceBusProcessor CreateProcessor(string queue, ServiceBusProcessorOptions options)
        {
            EnsureEntityScope(queue);
            return client.CreateProcessor(queue, options);
        }

        public async Task<bool> QueueRequiresSessionAsync(string queue, CancellationToken cancellationToken)
        {
            EnsureEntityScope(queue);
            return (await administration.GetQueueAsync(queue, cancellationToken).ConfigureAwait(false)).Value.RequiresSession;
        }

        public ServiceBusSessionProcessor CreateSessionProcessor(string queue, ServiceBusSessionProcessorOptions options)
        {
            EnsureEntityScope(queue);
            return client.CreateSessionProcessor(queue, options);
        }

        public ValueTask DisposeAsync() => client.DisposeAsync();
    }
}
