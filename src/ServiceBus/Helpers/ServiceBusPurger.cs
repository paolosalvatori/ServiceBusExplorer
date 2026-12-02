#region Copyright
//=======================================================================================
// Microsoft Azure Customer Advisory Team
//
// This sample is supplemental to the technical guidance published on my personal
// blog at http://blogs.msdn.com/b/paolos/.
//
// Author: Paolo Salvatori
//=======================================================================================
// Copyright (c) Microsoft Corporation. All rights reserved.
//
// LICENSED UNDER THE APACHE LICENSE, VERSION 2.0 (THE "LICENSE"); YOU MAY NOT USE THESE
// FILES EXCEPT IN COMPLIANCE WITH THE LICENSE. YOU MAY OBTAIN A COPY OF THE LICENSE AT
// http://www.apache.org/licenses/LICENSE-2.0
// UNLESS REQUIRED BY APPLICABLE LAW OR AGREED TO IN WRITING, SOFTWARE DISTRIBUTED UNDER THE
// LICENSE IS DISTRIBUTED ON AN "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
// KIND, EITHER EXPRESS OR IMPLIED. SEE THE LICENSE FOR THE SPECIFIC LANGUAGE GOVERNING
// PERMISSIONS AND LIMITATIONS UNDER THE LICENSE.
//=======================================================================================
#endregion

using Azure.Messaging.ServiceBus;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ServiceBusExplorer.ServiceBus.Helpers
{
    public abstract class ServiceBusPurger<TEntity>
        where TEntity : class
    {
        protected readonly ServiceBusHelper2 serviceBusHelper;

        public event EventHandler<PurgeOperationCompletedEventArgs> PurgeCompleted;
        public event EventHandler<PurgeOperationFailedEventArgs> PurgeFailed;

        protected ServiceBusPurger(ServiceBusHelper2 serviceBusHelper)
        {
            this.serviceBusHelper = serviceBusHelper;
        }

        public Task<PurgeResult> Purge(PurgeStrategies purgeStrategy, TEntity entity)
        {
            if (entity == null) throw new ArgumentNullException(nameof(entity));
            return Purge(purgeStrategy, new List<TEntity> { entity });
        }

        public async Task<PurgeResult> Purge(PurgeStrategies purgeStrategy, List<TEntity> entities)
        {
            if (entities == null) throw new ArgumentNullException(nameof(entities));
            if (entities.Any(entity => entity == null)) throw new ArgumentException("Purge targets cannot be null.", nameof(entities));
            if (purgeStrategy == 0 || (purgeStrategy & ~PurgeStrategies.All) != 0)
                throw new ArgumentOutOfRangeException(nameof(purgeStrategy));

            var results = new List<PurgeOperationResult>();
            foreach (var entity in entities)
            {
                if ((purgeStrategy & PurgeStrategies.Messages) != 0)
                    results.Add(await InternalPurge(entity, false).ConfigureAwait(false));
                if ((purgeStrategy & PurgeStrategies.DeadletteredMessages) != 0)
                    results.Add(await InternalPurge(entity, true).ConfigureAwait(false));
            }

            // Finish every target before notifying observers. An observer exception must
            // propagate to its caller without preventing other targets from being purged.
            foreach (var result in results)
            {
                if (result.Succeeded)
                    PurgeCompleted?.Invoke(this, new PurgeOperationCompletedEventArgs(result.EntityPath,
                        result.ElapsedMilliseconds, result.TotalMessagesPurged, result.IsDeadLetterQueue));
                else
                    PurgeFailed?.Invoke(this, new PurgeOperationFailedEventArgs(result.Exception));
            }
            return new PurgeResult(results);
        }

        private async Task<PurgeOperationResult> InternalPurge(TEntity entity, bool purgeDeadLetterQueueInstead)
        {
            var progress = new PurgeProgress();
            long? remainingMessages = null;
            Exception failure = null;
            var entityPath = GetEntityPath(entity);
            try
            {
                for (var attempt = 0; attempt < 3; ++attempt)
                {
                    try
                    {
                        EnsureReceiveDeadline(entity, progress.Duration);
                        // Any previous count describes the previous pass, not a failed new pass.
                        remainingMessages = null;
                        if (!purgeDeadLetterQueueInstead && EntityRequiresSession(entity))
                            await PurgeSessionEntity(entity, progress).ConfigureAwait(false);
                        else
                            await PurgeNonSessionEntity(entity, purgeDeadLetterQueueInstead, progress).ConfigureAwait(false);

                        remainingMessages = await GetMessageCount(entity, purgeDeadLetterQueueInstead).ConfigureAwait(false);
                        // Runtime counters can lag the receive/delete operation. Give the
                        // service time to publish them before draining again or reporting failure.
                        for (var poll = 0; remainingMessages > 0 && poll < 2; ++poll)
                        {
                            await DelayBeforeRetryAsync(poll + 1).ConfigureAwait(false);
                            EnsureReceiveDeadline(entity, progress.Duration);
                            remainingMessages = await GetMessageCount(entity, purgeDeadLetterQueueInstead).ConfigureAwait(false);
                        }
                        if (remainingMessages == 0)
                            return new PurgeOperationResult(entityPath, purgeDeadLetterQueueInstead,
                                progress.Duration.ElapsedMilliseconds, progress.Total, 0, null);

                        failure = new InvalidOperationException($"Purge incomplete for [{entityPath}]{(purgeDeadLetterQueueInstead ? " dead-letter queue" : string.Empty)}: [{progress.Total}] messages received and deleted, but [{remainingMessages}] messages remain. Messages may be locked, deferred, or new messages may still be arriving.");
                    }
                    catch (Exception ex)
                    {
                        failure = ex;
                        if (!IsTransientFailure(ex)) break;
                    }
                    if (attempt < 2)
                        await DelayBeforeRetryAsync(attempt + 1).ConfigureAwait(false);
                }
            }
            catch (Exception ex) { failure = ex; }

            return new PurgeOperationResult(entityPath, purgeDeadLetterQueueInstead,
                progress.Duration.ElapsedMilliseconds, progress.Total, remainingMessages, failure);
        }

        protected virtual Task DelayBeforeRetryAsync(int retry) => Task.Delay(TimeSpan.FromSeconds(retry));

        private static bool IsTransientFailure(Exception exception)
        {
            if (exception is AggregateException aggregate)
                return aggregate.InnerExceptions.Count > 0 && aggregate.InnerExceptions.All(IsTransientFailure);
            if (exception is ReceiveDeadlineExceededException) return false;
            if (exception is TimeoutException) return true;
            if (exception is ServiceBusException serviceBusException) return serviceBusException.IsTransient;
            if (exception is Azure.RequestFailedException request)
                return request.Status == 408 || request.Status == 429 || request.Status == 500 ||
                    request.Status == 502 || request.Status == 503 || request.Status == 504;
            return false;
        }

        private sealed class PurgeProgress
        {
            private long total;
            public Stopwatch Duration { get; } = Stopwatch.StartNew();
            public long Total => Interlocked.Read(ref total);
            public void Add(long count) => Interlocked.Add(ref total, count);
        }

        private async Task PurgeSessionEntity(TEntity entity, PurgeProgress progress)
        {
            var receiveDuration = progress.Duration;
            var consecutiveSessionTimeOuts = 0;
            var client = serviceBusHelper.CreateServiceBusClient();

            try
            {
                const int enoughZeroReceives = 3;

                while (consecutiveSessionTimeOuts < enoughZeroReceives)
                {
                    EnsureReceiveDeadline(entity, receiveDuration);
                    ServiceBusSessionReceiver sessionReceiver;
                    try
                    {
                        sessionReceiver = await CreateServiceBusSessionReceiver(entity,
                            client,
                            purgeDeadLetterQueueInstead: false)
                        .ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is TimeoutException ||
                        (ex is ServiceBusException serviceBusException && serviceBusException.Reason == ServiceBusFailureReason.ServiceTimeout))
                    {
                        ++consecutiveSessionTimeOuts;
                        continue;
                    }

                    consecutiveSessionTimeOuts = 0;
                    try
                    {
                        var consecutiveZeroBatchReceives = 0;
                        while (consecutiveZeroBatchReceives < enoughZeroReceives)
                        {
                            EnsureReceiveDeadline(entity, receiveDuration);
                            var messages = await sessionReceiver.ReceiveMessagesAsync(
                                maxMessages: 1000,
                                maxWaitTime: TimeSpan.FromSeconds(1))
                                .ConfigureAwait(false);

                            if (messages != null && messages.Any())
                            {
                                progress.Add(messages.Count);
                                consecutiveZeroBatchReceives = 0;
                            }
                            else
                            {
                                ++consecutiveZeroBatchReceives;
                            }
                        }
                    }
                    finally
                    {
                        await sessionReceiver.CloseAsync().ConfigureAwait(false);
                    }
                }
            }
            finally
            {
                await client.DisposeAsync().ConfigureAwait(false);
            }

        }

        private async Task PurgeNonSessionEntity(TEntity entity, bool purgeDeadLetterQueueInstead, PurgeProgress progress)
        {
            long messagesToPurgeCount = await GetMessageCount(entity, purgeDeadLetterQueueInstead).ConfigureAwait(false);
            // Runtime counts are only a concurrency hint, never a receive limit.
            await DoPurgeNonSessionEntity(entity, messagesToPurgeCount, purgeDeadLetterQueueInstead, progress).ConfigureAwait(false);
        }

        private async Task DoPurgeNonSessionEntity(TEntity entity, long messagesToPurgeCount, bool purgeDeadLetterSubqueueInstead, PurgeProgress progress)
        {
            var receiveDuration = progress.Duration;
            var taskCount = (int)Math.Max(1, Math.Min(messagesToPurgeCount / 1000 + 1, 20));
            var tasks = new Task[taskCount];

            var client = serviceBusHelper.CreateServiceBusClient();

            try
            {
                for (var taskIndex = 0; taskIndex < tasks.Length; taskIndex++)
                {
                    tasks[taskIndex] = Task.Run(async () =>
                    {
                        ServiceBusReceiver receiver = CreateServiceBusReceiver(entity, client, purgeDeadLetterSubqueueInstead);

                        try
                        {
                            var consecutiveZeroBatchReceives = 0;
                            const int enoughZeroBatchReceives = 3;

                            while (consecutiveZeroBatchReceives < enoughZeroBatchReceives)
                            {
                                EnsureReceiveDeadline(entity, receiveDuration);
                                IEnumerable<ServiceBusReceivedMessage> messages;

                                messages = await receiver.ReceiveMessagesAsync(
                                    maxMessages: 1000,
                                    maxWaitTime: TimeSpan.FromSeconds(5))
                                   .ConfigureAwait(false);

                                // ReSharper disable once PossibleMultipleEnumeration
                                if (messages != null && messages.Any())
                                {
                                    // ReSharper disable once PossibleMultipleEnumeration
                                    long messageCount = messages.Count();
                                    progress.Add(messageCount);
                                    consecutiveZeroBatchReceives = 0;
                                }
                                else
                                {
                                    ++consecutiveZeroBatchReceives;
                                }
                            }
                        }
                        finally
                        {
                            if (null != receiver)
                            {
                                await receiver.CloseAsync().ConfigureAwait(false);
                            }
                        }
                    });  // End of lambda
                }

                await Task.WhenAll(tasks).ConfigureAwait(false);
            }
            finally
            {
                await client.DisposeAsync().ConfigureAwait(false);
            }

        }

        private void EnsureReceiveDeadline(TEntity entity, Stopwatch receiveDuration)
        {
            // Continuous publishing must not turn a purge into an endless receive loop.
            if (receiveDuration.Elapsed >= TimeSpan.FromMinutes(5))
                throw new ReceiveDeadlineExceededException($"Purge incomplete for [{GetEntityPath(entity)}]: the operation did not finish within five minutes. Stop publishers and retry.");
        }

        private sealed class ReceiveDeadlineExceededException : TimeoutException
        {
            public ReceiveDeadlineExceededException(string message) : base(message) { }
        }

        protected abstract Task<long> GetMessageCount(TEntity entity, bool deadLetterQueueData);

        protected abstract bool EntityRequiresSession(TEntity entity);

        protected abstract string GetEntityPath(TEntity entity);

        protected abstract ServiceBusReceiver CreateServiceBusReceiver(TEntity entity, ServiceBusClient client, bool purgeDeadLetterQueueInstead);

        protected abstract Task<ServiceBusSessionReceiver> CreateServiceBusSessionReceiver(TEntity entity, ServiceBusClient client, bool purgeDeadLetterQueueInstead);
    }
}
