using System;
using System.Collections.Generic;
using System.Linq;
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
            administration = entityScope == null ? helper.CreateAdministrationClient() : null;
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

        public ServiceBusProcessor CreateProcessor(string queue, ServiceBusProcessorOptions options) =>
            client.CreateProcessor(queue, options);

        public ValueTask DisposeAsync() => client.DisposeAsync();
    }
}
