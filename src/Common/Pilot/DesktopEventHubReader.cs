using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Consumer;

namespace ServiceBusExplorer.Helpers
{
    public static class DesktopEventHubReader
    {
        private static readonly SemaphoreSlim readGate = new SemaphoreSlim(1, 1);

        // A bounded partition read using SAS data-plane access and the same on-disk resume
        // position as the Framework listener. An idle partition completes the read after 5s.
        public static async Task<int> ReadAsync(string connectionString, string hub, string group, string partitionId,
            int maxCount, Func<EventData, Task> process, CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(group);
            ArgumentException.ThrowIfNullOrWhiteSpace(partitionId);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);
            ArgumentNullException.ThrowIfNull(process);

            var properties = EventHubsConnectionStringProperties.Parse(connectionString);
            if (properties.EventHubName != null && !string.Equals(properties.EventHubName, hub, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("The hub is outside the connection's entity scope.", nameof(hub));

            await using var consumer = properties.EventHubName == null
                ? new EventHubConsumerClient(group, connectionString, hub)
                : new EventHubConsumerClient(group, connectionString);
            return await ReadAsync(consumer, partitionId, maxCount, process, cancellationToken);
        }

        // Accept an existing consumer to reuse its configured credential and transport; caller
        // retains ownership. Framework uses the first DNS label for ordinary namespace connections.
        public static async Task<int> ReadAsync(EventHubConsumerClient consumer, string partitionId, int maxCount,
            Func<EventData, Task> process, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(consumer);
            ArgumentException.ThrowIfNullOrWhiteSpace(partitionId);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxCount);
            ArgumentNullException.ThrowIfNull(process);
            return await ReadPartitionAsync(consumer.FullyQualifiedNamespace, consumer.EventHubName, consumer.ConsumerGroup, partitionId,
                maxCount, position => consumer.ReadEventsFromPartitionAsync(partitionId, position,
                    new ReadEventOptions { MaximumWaitTime = TimeSpan.FromSeconds(5) }, cancellationToken), process,
                cancellationToken).ConfigureAwait(false);
        }

        private static async Task<int> ReadPartitionAsync(string fullyQualifiedNamespace, string hub, string group, string partitionId,
            int maxCount, Func<EventPosition, IAsyncEnumerable<PartitionEvent>> read, Func<EventData, Task> process,
            CancellationToken cancellationToken)
        {
            await readGate.WaitAsync(cancellationToken);
            try
            {
                EventProcessorCheckpointHelper.ReadCheckpoints();
                // Framework uses a full host for connection-string listeners and a short
                // name for namespace-connected listeners. Prefer the connection-string key
                // when both exist, but preserve existing short-name checkpoints in place.
                var shortNamespace = fullyQualifiedNamespace.Split('.')[0];
                var ns = fullyQualifiedNamespace;
                var fullLeases = EventProcessorCheckpointHelper.GetLease(ns, hub, group);
                if (fullLeases == null || !fullLeases.TryGetValue(partitionId, out var fullLease) || fullLease == null)
                {
                    var shortLeases = EventProcessorCheckpointHelper.GetLease(shortNamespace, hub, group);
                    if (shortLeases != null && shortLeases.TryGetValue(partitionId, out var shortLease) && shortLease != null)
                        ns = shortNamespace;
                }
                var lease = EventProcessorCheckpointHelper.GetLease(ns, hub, group, partitionId);
                var position = EventHubCheckpointIdentity.ResumeAfter(lease);
                var count = 0;
                await foreach (var item in read(position).WithCancellation(cancellationToken))
                {
                    if (item.Data == null) break;
                    await process(item.Data);
                    // Preserve other lease fields from the original file. Advance only after the
                    // caller successfully processed this event; a failure retries it on restart.
                    lease.Offset = item.Data.OffsetString;
                    lease.SequenceNumber = item.Data.SequenceNumber;
                    EventProcessorCheckpointHelper.SetLease(ns, hub, group, partitionId, lease);
                    EventProcessorCheckpointHelper.WriteCheckpoints();
                    if (++count == maxCount) break;
                }
                return count;
            }
            finally { readGate.Release(); }
        }
    }
}
