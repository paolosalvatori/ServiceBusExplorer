using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using ServiceBusExplorer.Helpers;
#if NETFRAMEWORK
using Microsoft.ServiceBus.Messaging;
#else
using System.Threading;
using Azure.Messaging.EventHubs;
using Azure.Messaging.EventHubs.Consumer;
#endif

namespace Phase3.EventHubsCheckpointFixture
{
    // Run Framework seed, pilot process, Framework reopen against the same fresh directory.
    internal static class Program
    {
        private const string Namespace = "synthetic";
        private const string FullNamespace = Namespace + ".servicebus.windows.net";
        private const string Hub = "events";
        private const string Group = "consumer";
        private const string Partition = "1";

        private static int Main(string[] args)
        {
            if (args.Length != 2 || !Directory.Exists(args[1]))
                throw new ArgumentException("Specify the fixture operation and an isolated working directory.");
            Directory.SetCurrentDirectory(args[1]);
            var parts = args[0].Split('-');
            if (parts.Length > 2 || (parts.Length == 2 && parts[1] != "host" && parts[1] != "both"))
                throw new ArgumentException("Specify an optional host or both checkpoint variant.");
            var ns = parts.Length == 2 ? FullNamespace : Namespace;
            var both = parts.Length == 2 && parts[1] == "both";
            switch (parts[0])
            {
#if NETFRAMEWORK
                case "seed":
                    if (File.Exists("EventHubPartitionCheckpoints.json"))
                        throw new IOException("The seed directory must contain no existing checkpoint file.");
                    EventProcessorCheckpointHelper.ReadCheckpoints();
                    EventProcessorCheckpointHelper.SetLease(ns, Hub, Group, Partition, new Lease
                    { PartitionId = Partition, SequenceNumber = 1, Offset = "10", Owner = "original-owner", Epoch = 42, Token = "synthetic-token" });
                    if (both)
                        EventProcessorCheckpointHelper.SetLease(Namespace, Hub, Group, Partition, new Lease
                        { PartitionId = Partition, SequenceNumber = 9, Offset = "90", Owner = "other-route" });
                    EventProcessorCheckpointHelper.SetLease(ns, Hub, "other-group", Partition, new Lease
                    { PartitionId = Partition, SequenceNumber = 12, Offset = "120", Owner = "other-owner" });
                    EventProcessorCheckpointHelper.WriteCheckpoints();
                    Console.WriteLine("Framework wrote two distinct consumer groups with their original lease metadata.");
                    break;
                case "reopen":
                    EventProcessorCheckpointHelper.ReadCheckpoints();
                    var lease = EventProcessorCheckpointHelper.GetLease(ns, Hub, Group, Partition);
                    Require(lease.SequenceNumber == 3 && lease.Offset == "30", "Final Framework offset");
                    Require(lease.Owner == "original-owner" && lease.Epoch == 42 && lease.Token == "synthetic-token", "Original lease metadata");
                    var other = EventProcessorCheckpointHelper.GetLease(ns, Hub, "other-group", Partition);
                    Require(other.SequenceNumber == 12 && other.Offset == "120" && other.Owner == "other-owner", "Unrelated group");
                    if (both)
                    {
                        var shortLease = EventProcessorCheckpointHelper.GetLease(Namespace, Hub, Group, Partition);
                        Require(shortLease.Offset == "90" && shortLease.Owner == "other-route", "Alternate key was not overwritten");
                    }
                    Console.WriteLine("Framework reopened position 30 exclusively; lease identities and metadata matched.");
                    break;
#else
                case "process":
                    VerifyReaderAsync(ns).GetAwaiter().GetResult();
                    break;
#endif
                default: throw new ArgumentException("Invalid operation for this target.");
            }
            return 0;
        }

#if !NETFRAMEWORK
        private static async Task VerifyReaderAsync(string ns)
        {
            await using var consumer = new FixtureConsumer();
            int observed = 0;
            try
            {
                await DesktopEventHubReader.ReadAsync(consumer, Partition, 4, data =>
                {
                    observed++;
                    if (data.SequenceNumber == 3) throw new InvalidDataException("synthetic delivery failure");
                    return Task.CompletedTask;
                });
                throw new Exception("Expected the synthetic delivery failure.");
            }
            catch (InvalidDataException e) when (e.Message == "synthetic delivery failure") { }
            Require(observed == 2, "Sequence 3 must fail after 2 succeeds");
            Require(consumer.Start.Equals(EventPosition.FromOffset("10", false)), "First resume position");
            EventProcessorCheckpointHelper.ReadCheckpoints();
            Require(EventProcessorCheckpointHelper.GetLease(ns, Hub, Group, Partition).Offset == "20", "Failed event advanced checkpoint");
            int count = await DesktopEventHubReader.ReadAsync(consumer, Partition, 1, data =>
            {
                Require(data.SequenceNumber == 3, "Retry did not resume at failed event");
                return Task.CompletedTask;
            });
            Require(count == 1 && consumer.Start.Equals(EventPosition.FromOffset("20", false)), "Exclusive restart at 20");
            Console.WriteLine("Production reader requested exclusive offsets 10 then 20; callback failure left 20 on disk, retry committed 30.");
        }

        private sealed class FixtureConsumer : EventHubConsumerClient
        {
            public FixtureConsumer() : base(Group, "Endpoint=sb://synthetic.servicebus.windows.net/;SharedAccessKeyName=fixture;SharedAccessKey=synthetic", Hub) { }
            public EventPosition Start { get; private set; }

            public override async IAsyncEnumerable<PartitionEvent> ReadEventsFromPartitionAsync(string partitionId,
                EventPosition startingPosition, ReadEventOptions readOptions, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
            {
                Require(partitionId == Partition, "Wrong partition");
                Start = startingPosition;
                int first = Start.Equals(EventPosition.FromOffset("10", false)) ? 2 : 3;
                for (var number = first; number <= 3; number++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await Task.Yield();
                    var data = EventHubsModelFactory.EventData(new BinaryData("marker"), sequenceNumber: number, offsetString: (number * 10).ToString());
                    yield return new PartitionEvent(EventHubsModelFactory.PartitionContext(partitionId, default), data);
                }
            }
        }
#endif
        private static void Require(bool condition, string description)
        {
            if (!condition) throw new InvalidOperationException(description);
        }
    }
}
