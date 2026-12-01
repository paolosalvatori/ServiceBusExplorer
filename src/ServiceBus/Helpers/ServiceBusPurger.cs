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

        public async Task Purge(PurgeStrategies purgeStrategy, TEntity entity)
        {
            await this.Purge(purgeStrategy, new List<TEntity>() { entity })
                .ConfigureAwait(false);
        }

        public async Task Purge(PurgeStrategies purgeStrategy, List<TEntity> entities)
        {
            foreach (TEntity subscription in entities)
            {
                if ((purgeStrategy & PurgeStrategies.Messages) == PurgeStrategies.Messages)
                {
                    await this.InternalPurge(subscription, purgeDeadLetterQueueInstead: false)
                        .ConfigureAwait(false);
                }

                if ((purgeStrategy & PurgeStrategies.DeadletteredMessages) == PurgeStrategies.DeadletteredMessages)
                {
                    await this.InternalPurge(subscription, purgeDeadLetterQueueInstead: true)
                        .ConfigureAwait(false);
                }
            }
        }

        private async Task InternalPurge(TEntity entity, bool purgeDeadLetterQueueInstead)
        {
            try
            {
                Stopwatch stopwatch = new Stopwatch();
                stopwatch.Start();

                long totalMessagesPurged = 0;
                long remainingMessages = 0;
                for (var attempt = 0; attempt < 3; ++attempt)
                {
                    if (!purgeDeadLetterQueueInstead && this.EntityRequiresSession(entity))
                        totalMessagesPurged += await this.PurgeSessionEntity(entity).ConfigureAwait(false);
                    else
                        totalMessagesPurged += await this.PurgeNonSessionEntity(entity, purgeDeadLetterQueueInstead).ConfigureAwait(false);

                    remainingMessages = await GetMessageCount(entity, purgeDeadLetterQueueInstead).ConfigureAwait(false);
                    if (remainingMessages == 0) break;
                }

                if (remainingMessages > 0)
                    throw new InvalidOperationException($"Purge incomplete for [{GetEntityPath(entity)}]{(purgeDeadLetterQueueInstead ? " dead-letter queue" : string.Empty)}: [{totalMessagesPurged}] messages received and deleted, but [{remainingMessages}] messages remain after three attempts. Messages may be locked, deferred, or new messages may still be arriving.");

                stopwatch.Stop();

                string entityPath = this.GetEntityPath(entity);
                this.PurgeCompleted?.Invoke(this, new PurgeOperationCompletedEventArgs(entityPath, stopwatch.ElapsedMilliseconds, totalMessagesPurged, purgeDeadLetterQueueInstead));
            }
            catch (Exception ex)
            {
                this.PurgeFailed?.Invoke(this, new PurgeOperationFailedEventArgs(ex));
            }
        }

        private async Task<long> PurgeSessionEntity(TEntity entity)
        {
            var receiveDuration = Stopwatch.StartNew();
            long totalMessagesPurged = 0;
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
                                totalMessagesPurged += messages.Count;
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

            return totalMessagesPurged;
        }

        private async Task<long> PurgeNonSessionEntity(TEntity entity, bool purgeDeadLetterQueueInstead)
        {
            long messagesToPurgeCount = await GetMessageCount(entity, purgeDeadLetterQueueInstead).ConfigureAwait(false);
            // Runtime counts are only a concurrency hint, never a receive limit.
            return await DoPurgeNonSessionEntity(entity, messagesToPurgeCount, purgeDeadLetterQueueInstead).ConfigureAwait(false);
        }

        private async Task<long> DoPurgeNonSessionEntity(TEntity entity, long messagesToPurgeCount, bool purgeDeadLetterSubqueueInstead)
        {
            var receiveDuration = Stopwatch.StartNew();
            long totalMessagesPurged = 0;
            var taskCount = (int)Math.Min(messagesToPurgeCount / 1000 + 1, 20);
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
                                    Interlocked.Add(ref totalMessagesPurged, messageCount);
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

            return totalMessagesPurged;
        }

        private void EnsureReceiveDeadline(TEntity entity, Stopwatch receiveDuration)
        {
            // Continuous publishing must not turn a purge into an endless receive loop.
            if (receiveDuration.Elapsed >= TimeSpan.FromMinutes(5))
                throw new TimeoutException($"Purge incomplete for [{GetEntityPath(entity)}]: the receive operation did not become idle within five minutes. Stop publishers and retry.");
        }

        protected abstract Task<long> GetMessageCount(TEntity entity, bool deadLetterQueueData);

        protected abstract bool EntityRequiresSession(TEntity entity);

        protected abstract string GetEntityPath(TEntity entity);

        protected abstract ServiceBusReceiver CreateServiceBusReceiver(TEntity entity, ServiceBusClient client, bool purgeDeadLetterQueueInstead);

        protected abstract Task<ServiceBusSessionReceiver> CreateServiceBusSessionReceiver(TEntity entity, ServiceBusClient client, bool purgeDeadLetterQueueInstead);
    }
}
