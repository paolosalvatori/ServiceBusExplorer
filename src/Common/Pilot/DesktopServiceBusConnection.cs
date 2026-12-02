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
    /// <summary>Modern queue operations available to the desktop pilot.</summary>
    public sealed class DesktopServiceBusConnection : IAsyncDisposable
    {
        private readonly ServiceBusClient client;
        private readonly ServiceBusAdministrationClient administration;
        private readonly string entityScope;

        public DesktopServiceBusConnection(string connectionString)
        {
            var properties = ServiceBusConnectionStringProperties.Parse(connectionString);
            entityScope = properties.EntityPath;
            var helper = new ServiceBusHelper2(null) { ConnectionString = connectionString };
            client = helper.CreateServiceBusClient();
            administration = CreateAdministrationClient(properties, helper);
        }

        public DesktopServiceBusConnection(string fullyQualifiedNamespace, TokenCredential credential)
        {
            ArgumentNullException.ThrowIfNull(credential);
            var helper = new ServiceBusHelper2(null)
            {
                FullyQualifiedNamespace = fullyQualifiedNamespace,
                EntraTokenCredential = credential
            };
            client = helper.CreateServiceBusClient();
            administration = helper.CreateAdministrationClient();
        }

        public string FullyQualifiedNamespace => client.FullyQualifiedNamespace;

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

        public async Task<IReadOnlyList<DesktopMessage>> PeekMessagesAsync(
            string queue, int count, CancellationToken cancellationToken = default)
        {
            await using var receiver = client.CreateReceiver(queue);
            var received = await receiver.PeekMessagesAsync(count, cancellationToken: cancellationToken).ConfigureAwait(false);
            return received.Select(message => new DesktopMessage(message)).ToList();
        }

        public async Task SendAsync(string entity, DesktopMessage message, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(message);
            await using var sender = client.CreateSender(entity);
            await sender.SendMessageAsync(message.ToServiceBusMessage(), cancellationToken).ConfigureAwait(false);
        }

        public async Task<bool> QueueRequiresSessionAsync(string queue, CancellationToken cancellationToken)
        {
            if (entityScope != null && !string.Equals(entityScope, queue, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The requested queue is outside the connection's entity scope.", nameof(queue));

            return (await administration.GetQueueAsync(queue, cancellationToken).ConfigureAwait(false)).Value.RequiresSession;
        }

        public ServiceBusProcessor CreateProcessor(string queue, ServiceBusProcessorOptions options) =>
            client.CreateProcessor(queue, options);

        public ServiceBusSessionProcessor CreateSessionProcessor(string queue, ServiceBusSessionProcessorOptions options) =>
            client.CreateSessionProcessor(queue, options);

        public ValueTask DisposeAsync() => client.DisposeAsync();
    }
}
