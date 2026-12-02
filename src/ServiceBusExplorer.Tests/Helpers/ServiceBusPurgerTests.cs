using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.ServiceBus.Helpers;
using ServiceBusExplorer.UIHelpers;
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
            var purger = new Purger(new[] { 1L, 1L, 1L, 1L, 1L, 0L, 1L, 0L },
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
            var purger = new Purger(Enumerable.Repeat(1L, 13).Concat(new[] { 0L, 1L, 0L, 0L, 0L }),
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

        [Fact]
        public async Task FailureIsReturnedEvenWithoutEventSubscribers()
        {
            var failure = new UnauthorizedAccessException("Listen permission denied");
            var receiver = new Receiver { Outcomes = new Queue<object>(new object[] { failure }) };
            var purger = new Purger(new[] { 0L }, receiver);

            var result = await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.False(result.Succeeded);
            var operation = Assert.Single(result.Operations);
            Assert.Same(failure, operation.Exception);
            Assert.Equal("orders", operation.EntityPath);
            Assert.Null(operation.RemainingMessages);
            Assert.True(receiver.Closed);
            Assert.Empty(purger.RetryDelays);
        }

        [Fact]
        public async Task TransientReceiveFailureRetriesAndKeepsMessagesDeletedBeforeTheFailure()
        {
            var first = new Receiver { Outcomes = new Queue<object>(new object[] { 2, new TimeoutException("temporary") }) };
            var second = new Receiver(1);
            var purger = new Purger(new[] { 0L }, first, second);

            var result = await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.True(result.Succeeded);
            Assert.Equal(3L, result.TotalMessagesPurged);
            Assert.Equal(0L, Assert.Single(result.Operations).RemainingMessages);
            Assert.Equal(new[] { 1 }, purger.RetryDelays);
            Assert.True(first.Closed);
            Assert.True(second.Closed);
        }

        [Fact]
        public async Task TransientCounterFailureAfterDeletionDoesNotLoseTheDeletedCount()
        {
            var purger = new Purger(new[] { 0L }, new Receiver(2), new Receiver());
            purger.CountResults = new Queue<object>(new object[] { 0L, new Azure.RequestFailedException(503, "unavailable"), 0L });

            var result = await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.True(result.Succeeded);
            Assert.Equal(2L, result.TotalMessagesPurged);
            Assert.Equal(2, purger.ReceiversCreated);
            Assert.Equal(new[] { 1 }, purger.RetryDelays);
        }

        [Fact]
        public async Task DelayedCounterSettlesWithoutCreatingAnotherReceiver()
        {
            var purger = new Purger(new[] { 0L, 5L, 3L, 0L }, new Receiver(5));

            var result = await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.True(result.Succeeded);
            Assert.Equal(5L, result.TotalMessagesPurged);
            Assert.Equal(1, purger.ReceiversCreated);
            Assert.Equal(new[] { 1, 2 }, purger.RetryDelays);
        }

        [Fact]
        public async Task PermanentFailureStillPurgesDeadLettersAndFollowingQueuesAndReportsIncompleteBatch()
        {
            var failure = new UnauthorizedAccessException("queue receive denied");
            var receiver = new Receiver { Outcomes = new Queue<object>(new object[] { 1, failure }) };
            var purger = new Purger(new[] { 0L }, receiver, new Receiver(2), new Receiver(3), new Receiver());

            var result = await purger.Purge(PurgeStrategies.All, new List<string> { "failed", "available" });

            Assert.False(result.Succeeded);
            Assert.Equal(4, result.Operations.Count);
            Assert.Equal(6L, result.TotalMessagesPurged);
            Assert.Same(failure, result.Operations[0].Exception);
            Assert.Equal(1L, result.Operations[0].TotalMessagesPurged);
            Assert.True(result.Operations.Skip(1).All(operation => operation.Succeeded));
            Assert.True(result.Operations[1].IsDeadLetterQueue);
            Assert.Equal("available", result.Operations[2].EntityPath);
            var log = new List<string>();
            PurgeResultLog.Write(result, log.Add, "queue");
            Assert.Contains("Purge failed for [failed] queue", log[0]);
            Assert.Contains("Purge incomplete: [1] of [4] targets failed", log.Last());
            Assert.DoesNotContain(log, message => message.StartsWith("Purge completed:"));
        }

        [Fact]
        public async Task CleanupFailureKeepsThePartialDeletedCountAndDoesNotReportSuccess()
        {
            var failure = new InvalidOperationException("receiver close failed");
            var receiver = new Receiver(2) { CloseFailure = failure };
            var purger = new Purger(new[] { 0L }, receiver);

            var result = await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.False(result.Succeeded);
            Assert.Equal(2L, result.TotalMessagesPurged);
            Assert.Same(failure, Assert.Single(result.Operations).Exception);
            Assert.Null(result.Operations[0].RemainingMessages);
        }

        [Fact]
        public async Task PersistentTransientFailureStopsAfterBoundedRetries()
        {
            var failure = new TimeoutException("receive unavailable");
            Func<Receiver> receiver = () => new Receiver { Outcomes = new Queue<object>(new object[] { failure }) };
            var purger = new Purger(new[] { 0L }, receiver(), receiver(), receiver());

            var result = await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.False(result.Succeeded);
            Assert.Same(failure, Assert.Single(result.Operations).Exception);
            Assert.Equal(3, purger.ReceiversCreated);
            Assert.Equal(new[] { 1, 2 }, purger.RetryDelays);
        }

        [Fact]
        public async Task ThrowingFailureObserverCannotSkipFollowingPurgeTargets()
        {
            var failure = new UnauthorizedAccessException("receive denied");
            var purger = new Purger(new[] { 0L },
                new Receiver { Outcomes = new Queue<object>(new object[] { failure }) }, new Receiver(1));
            var observerFailure = new InvalidOperationException("observer failed");
            purger.PurgeFailed += (_, __) => throw observerFailure;

            var thrown = await Assert.ThrowsAsync<InvalidOperationException>(() =>
                purger.Purge(PurgeStrategies.Messages, new List<string> { "failed", "available" }));

            Assert.Same(observerFailure, thrown);
            Assert.Equal(2, purger.ReceiversCreated);
        }

        [Fact]
        public async Task UnavailableCompletionCounterDoesNotReportSuccessfulDeletion()
        {
            var failure = new UnauthorizedAccessException("runtime count denied");
            var purger = new Purger(new[] { 0L }, new Receiver(2));
            purger.CountResults = new Queue<object>(new object[] { 0L, failure });
            var completions = 0;
            purger.PurgeCompleted += (_, __) => ++completions;

            var result = await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.False(result.Succeeded);
            Assert.Equal(2L, result.TotalMessagesPurged);
            Assert.Null(Assert.Single(result.Operations).RemainingMessages);
            Assert.Same(failure, result.Operations[0].Exception);
            Assert.Equal(0, completions);
        }

        [Fact]
        public async Task FailureInOneWorkerKeepsDeletedCountsFromAllWorkers()
        {
            var failure = new UnauthorizedAccessException("worker failed");
            var first = new Receiver { Outcomes = new Queue<object>(new object[] { 2, failure }) };
            var second = new Receiver(3);
            var purger = new Purger(new[] { 1000L }, first, second);

            var result = await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.False(result.Succeeded);
            Assert.Equal(5L, result.TotalMessagesPurged);
            Assert.Same(failure, Assert.Single(result.Operations).Exception);
            Assert.True(first.Closed);
            Assert.True(second.Closed);
        }

        [Fact]
        public async Task SessionReceiveRetryKeepsTheDeletedCountFromTheFailedSession()
        {
            var timeout = new TimeoutException("session receive timed out");
            var first = new SessionReceiver
            {
                Receiver = new Receiver { Outcomes = new Queue<object>(new object[] { 2, timeout }) }
            };
            var second = new SessionReceiver();
            var purger = new Purger(new[] { 0L })
            {
                SessionResults = new Queue<object>(new object[] { first, second, timeout, timeout, timeout })
            };

            var result = await purger.Purge(PurgeStrategies.Messages, "orders");

            Assert.True(result.Succeeded);
            Assert.Equal(3L, result.TotalMessagesPurged);
            Assert.Equal(new[] { 1 }, purger.RetryDelays);
            Assert.True(first.Receiver.Closed);
            Assert.True(second.Receiver.Closed);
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
            public Receiver Receiver { get; set; } = new Receiver(1);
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
            public Queue<object> Outcomes { get; set; }
            public Exception CloseFailure { get; set; }
            public int ReceiveCalls { get; private set; }
            public bool Closed { get; private set; }
            public Receiver(params int[] batches) => Outcomes = new Queue<object>(batches.Cast<object>());
            public override Task<IReadOnlyList<ServiceBusReceivedMessage>> ReceiveMessagesAsync(
                int maxMessages, TimeSpan? maxWaitTime = null, CancellationToken cancellationToken = default)
            {
                ++ReceiveCalls;
                var outcome = Outcomes.Count == 0 ? 0 : Outcomes.Dequeue();
                if (outcome is Exception exception)
                    return Task.FromException<IReadOnlyList<ServiceBusReceivedMessage>>(exception);
                var count = (int)outcome;
                IReadOnlyList<ServiceBusReceivedMessage> messages = Enumerable.Range(0, count)
                    .Select(_ => ServiceBusModelFactory.ServiceBusReceivedMessage()).ToList();
                return Task.FromResult(messages);
            }
            public override Task CloseAsync(CancellationToken cancellationToken = default)
            {
                Closed = true;
                return CloseFailure == null ? Task.CompletedTask : Task.FromException(CloseFailure);
            }
        }

        private sealed class Purger : ServiceBusPurger<string>
        {
            public Queue<object> CountResults { get; set; }
            public List<int> RetryDelays { get; } = new List<int>();
            private readonly Queue<Receiver> receivers;
            public int ReceiversCreated { get; private set; }
            public Queue<object> SessionResults { get; set; }
            public Purger(IEnumerable<long> counts, params Receiver[] receivers) : base(new Helper())
            {
                CountResults = new Queue<object>(counts.Cast<object>());
                this.receivers = new Queue<Receiver>(receivers);
            }
            protected override Task<long> GetMessageCount(string entity, bool deadLetterQueueData)
            {
                var result = CountResults.Count > 1 ? CountResults.Dequeue() : CountResults.Peek();
                return result is Exception exception ? Task.FromException<long>(exception) : Task.FromResult((long)result);
            }
            protected override Task DelayBeforeRetryAsync(int retry)
            {
                RetryDelays.Add(retry);
                return Task.CompletedTask;
            }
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
