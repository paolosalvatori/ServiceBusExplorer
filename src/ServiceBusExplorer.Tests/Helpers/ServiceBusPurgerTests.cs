using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.ServiceBus.Helpers;
using Xunit;

namespace ServiceBusExplorer.Tests.Helpers
{
    public class ServiceBusPurgerTests
    {
        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        public async Task DrainsPastStaleRuntimeCountAndResetsEmptyReceiveCounter(long initialCount)
        {
            var receiver = new Receiver(0, 1, 0, 1, 0, 1, 0, 0, 0);
            var purger = new Purger(new[] { initialCount, 0L }, receiver);
            PurgeOperationCompletedEventArgs completed = null;
            purger.PurgeCompleted += (_, e) => completed = e;
            purger.PurgeFailed += (_, e) => throw e.Exception;

            await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.NotNull(completed);
            Assert.Equal(3L, completed.TotalMessagesPurged);
            Assert.Equal(9, receiver.ReceiveCalls);
            Assert.True(receiver.Closed);
        }

        [Fact]
        public async Task ReportsRemainingMessagesAfterThreeAttemptsWithoutCompletion()
        {
            var purger = new Purger(Enumerable.Repeat(1L, 6), new Receiver(), new Receiver(), new Receiver());
            Exception failure = null;
            var completions = 0;
            purger.PurgeFailed += (_, e) => failure = e.Exception;
            purger.PurgeCompleted += (_, e) => ++completions;

            await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.IsType<InvalidOperationException>(failure);
            Assert.Contains("[1] messages remain", failure.Message);
            Assert.Equal(0, completions);
            Assert.Equal(3, purger.ReceiversCreated);
        }

        [Fact]
        public async Task RetriesRemainingMessagesAndStillPurgesDeadLetterQueue()
        {
            var purger = new Purger(new[] { 1L, 1L, 1L, 0L, 1L, 0L },
                new Receiver(), new Receiver(1), new Receiver(1));
            var completions = new List<PurgeOperationCompletedEventArgs>();
            purger.PurgeCompleted += (_, e) => completions.Add(e);
            purger.PurgeFailed += (_, e) => throw e.Exception;

            await purger.Purge(PurgeStrategies.All, "orders");

            Assert.Equal(2, completions.Count);
            Assert.Equal(1L, completions[0].TotalMessagesPurged);
            Assert.Equal(1L, completions[1].TotalMessagesPurged);
            Assert.True(completions[1].IsDeadLetterQueue);
        }

        [Fact]
        public async Task EmptyWorkerDoesNotStopAnotherWorker()
        {
            var busy = new Receiver(0, 0, 1, 0, 0, 1, 0, 0, 0);
            var purger = new Purger(new[] { 1000L, 0L }, new Receiver(), busy);
            PurgeOperationCompletedEventArgs completed = null;
            purger.PurgeCompleted += (_, e) => completed = e;
            purger.PurgeFailed += (_, e) => throw e.Exception;

            await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.NotNull(completed);
            Assert.Equal(2L, completed.TotalMessagesPurged);
            Assert.Equal(9, busy.ReceiveCalls);
        }

        [Fact]
        public async Task IncompleteQueueDoesNotSkipDeadLettersOrFollowingQueues()
        {
            var purger = new Purger(new[] { 1L, 1L, 1L, 1L, 1L, 1L, 1L, 0L, 1L, 0L, 0L, 0L },
                new Receiver(), new Receiver(), new Receiver(), new Receiver(1), new Receiver(1), new Receiver());
            var failures = new List<Exception>();
            var completions = new List<PurgeOperationCompletedEventArgs>();
            purger.PurgeFailed += (_, e) => failures.Add(e.Exception);
            purger.PurgeCompleted += (_, e) => completions.Add(e);

            await purger.Purge(PurgeStrategies.All, new List<string> { "locked", "available" });

            Assert.Single(failures);
            Assert.Equal(3, completions.Count);
            Assert.Equal("locked", completions[0].EntityPath);
            Assert.True(completions[0].IsDeadLetterQueue);
            Assert.Equal("available", completions[1].EntityPath);
            Assert.Equal(1L, completions[1].TotalMessagesPurged);
        }

        private sealed class Client : ServiceBusClient
        {
            public override ValueTask DisposeAsync() => default;
        }

        [Fact]
        public async Task SessionTimeoutsAreRetriedAndResetAfterAcceptingSession()
        {
            var session = new SessionReceiver();
            var timeout = new ServiceBusException("No session available", ServiceBusFailureReason.ServiceTimeout);
            var purger = new Purger(new[] { 0L });
            purger.SessionResults = new Queue<object>(new object[]
                { new TimeoutException(), timeout, session, timeout, timeout, timeout });
            PurgeOperationCompletedEventArgs completed = null;
            purger.PurgeCompleted += (_, e) => completed = e;
            purger.PurgeFailed += (_, e) => throw e.Exception;

            await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.NotNull(completed);
            Assert.Equal(1L, completed.TotalMessagesPurged);
            Assert.Empty(purger.SessionResults);
            Assert.True(session.Receiver.Closed);
        }

        private sealed class SessionReceiver : ServiceBusSessionReceiver
        {
            public Receiver Receiver { get; } = new Receiver(1);
            public override Task<IReadOnlyList<ServiceBusReceivedMessage>> ReceiveMessagesAsync(
                int maxMessages, TimeSpan? maxWaitTime = null, CancellationToken cancellationToken = default)
                => Receiver.ReceiveMessagesAsync(maxMessages, maxWaitTime, cancellationToken);
            public override Task CloseAsync(CancellationToken cancellationToken = default) => Receiver.CloseAsync(cancellationToken);
        }

        private sealed class Helper : ServiceBusHelper2
        {
            public Helper() : base((_, __) => { }) { }
            public override ServiceBusClient CreateServiceBusClient(bool enableCrossEntityTransactions = false) => new Client();
        }

        private sealed class Receiver : ServiceBusReceiver
        {
            private readonly Queue<int> batches;
            public int ReceiveCalls { get; private set; }
            public bool Closed { get; private set; }
            public Receiver(params int[] batches) => this.batches = new Queue<int>(batches);
            public override Task<IReadOnlyList<ServiceBusReceivedMessage>> ReceiveMessagesAsync(
                int maxMessages, TimeSpan? maxWaitTime = null, CancellationToken cancellationToken = default)
            {
                ++ReceiveCalls;
                var count = batches.Count == 0 ? 0 : batches.Dequeue();
                IReadOnlyList<ServiceBusReceivedMessage> messages = Enumerable.Range(0, count)
                    .Select(_ => ServiceBusModelFactory.ServiceBusReceivedMessage()).ToList();
                return Task.FromResult(messages);
            }
            public override Task CloseAsync(CancellationToken cancellationToken = default)
            {
                Closed = true;
                return Task.CompletedTask;
            }
        }

        private sealed class Purger : ServiceBusPurger<string>
        {
            private readonly Queue<long> counts;
            private readonly Queue<Receiver> receivers;
            public int ReceiversCreated { get; private set; }
            public Queue<object> SessionResults { get; set; }
            public Purger(IEnumerable<long> counts, params Receiver[] receivers) : base(new Helper())
            {
                this.counts = new Queue<long>(counts);
                this.receivers = new Queue<Receiver>(receivers);
            }
            protected override Task<long> GetMessageCount(string entity, bool deadLetterQueueData) => Task.FromResult(counts.Dequeue());
            protected override bool EntityRequiresSession(string entity) => SessionResults != null;
            protected override string GetEntityPath(string entity) => entity;
            protected override ServiceBusReceiver CreateServiceBusReceiver(string entity, ServiceBusClient client, bool purgeDeadLetterQueueInstead)
            {
                lock (receivers)
                {
                    ++ReceiversCreated;
                    return receivers.Dequeue();
                }
            }
            protected override Task<ServiceBusSessionReceiver> CreateServiceBusSessionReceiver(string entity, ServiceBusClient client, bool purgeDeadLetterQueueInstead)
            {
                var result = SessionResults.Dequeue();
                return result is Exception exception
                    ? Task.FromException<ServiceBusSessionReceiver>(exception)
                    : Task.FromResult((ServiceBusSessionReceiver)result);
            }
        }
    }
}
