using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests
{
    public sealed class PilotForwardingBatchTests
    {
        [Fact]
        public async Task SplitsByCapacityAndRouteWithoutReorderingMessages()
        {
            var sender = new RecordingSender();
            var items = new[] { Item("a"), Item("b"), Item("c"), Item("d", "first"), Item("e", "second") };
            await DesktopServiceBusConnection.SendPreparedBatchesAsync(sender, items, CancellationToken.None);
            Assert.Equal(new[] { "a,b", "c", "d", "e" }, sender.Acknowledged);
        }

        [Fact]
        public async Task SendsAnItemThatCannotFitABatchIndividually()
        {
            var sender = new RecordingSender();
            var items = new[] { Item("a"), Item("large"), Item("b") };
            await DesktopServiceBusConnection.SendPreparedBatchesAsync(sender, items, CancellationToken.None);
            Assert.Equal(new[] { "a", "single:large", "b" }, sender.Acknowledged);
        }

        [Fact]
        public async Task FailedLaterBatchReportsOnlyAcknowledgedMessages()
        {
            var sender = new RecordingSender { FailAt = 2 };
            var items = new[] { Item("a"), Item("b"), Item("c"), Item("d", "another") };
            var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                DesktopServiceBusConnection.SendPreparedBatchesAsync(sender, items, CancellationToken.None));
            Assert.Contains("acknowledged 2 of 4 messages", failure.Message);
            Assert.Contains("Check the destination", failure.Message);
            Assert.IsType<TimeoutException>(failure.InnerException);
            Assert.Equal(new[] { "a,b" }, sender.Acknowledged);
            Assert.Equal(2, sender.SendAttempts);
        }

        private static ServiceBusMessage Item(string id, string session = null) =>
            new ServiceBusMessage(id) { MessageId = id, SessionId = session };

        private sealed class RecordingSender : ServiceBusSender
        {
            private readonly Dictionary<ServiceBusMessageBatch, List<ServiceBusMessage>> batches = new();
            public List<string> Acknowledged { get; } = new();
            public int FailAt { get; init; }
            public int SendAttempts { get; private set; }

            public override ValueTask<ServiceBusMessageBatch> CreateMessageBatchAsync(CancellationToken cancellationToken = default)
            {
                var contents = new List<ServiceBusMessage>();
                var batch = ServiceBusModelFactory.ServiceBusMessageBatch(0, contents, tryAddCallback:
                    message => contents.Count < 2 && message.MessageId != "large");
                batches.Add(batch, contents);
                return new ValueTask<ServiceBusMessageBatch>(batch);
            }

            public override Task SendMessagesAsync(ServiceBusMessageBatch messageBatch, CancellationToken cancellationToken = default) =>
                Send(string.Join(",", batches[messageBatch].Select(message => message.MessageId)));

            public override Task SendMessageAsync(ServiceBusMessage message, CancellationToken cancellationToken = default) =>
                Send("single:" + message.MessageId);

            private Task Send(string ids)
            {
                if (++SendAttempts == FailAt)
                    return Task.FromException(new TimeoutException("Synthetic send timeout"));
                Acknowledged.Add(ids);
                return Task.CompletedTask;
            }
        }
    }
}
