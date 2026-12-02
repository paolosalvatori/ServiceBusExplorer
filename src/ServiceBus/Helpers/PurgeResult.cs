using System;
using System.Collections.Generic;
using System.Linq;

namespace ServiceBusExplorer.ServiceBus.Helpers
{
    public sealed class PurgeOperationResult
    {
        public string EntityPath { get; }
        public bool IsDeadLetterQueue { get; }
        public long ElapsedMilliseconds { get; }
        public long TotalMessagesPurged { get; }
        public long? RemainingMessages { get; }
        public Exception Exception { get; }
        public bool Succeeded => Exception == null && RemainingMessages == 0;

        internal PurgeOperationResult(string entityPath, bool isDeadLetterQueue, long elapsedMilliseconds,
            long totalMessagesPurged, long? remainingMessages, Exception exception)
        {
            EntityPath = entityPath;
            IsDeadLetterQueue = isDeadLetterQueue;
            ElapsedMilliseconds = elapsedMilliseconds;
            TotalMessagesPurged = totalMessagesPurged;
            RemainingMessages = remainingMessages;
            Exception = exception;
        }
    }

    public sealed class PurgeResult
    {
        public IReadOnlyList<PurgeOperationResult> Operations { get; }
        public bool Succeeded => Operations.All(operation => operation.Succeeded);
        public long TotalMessagesPurged => Operations.Sum(operation => operation.TotalMessagesPurged);

        internal PurgeResult(IEnumerable<PurgeOperationResult> operations)
        {
            Operations = Array.AsReadOnly(operations.ToArray());
        }
    }
}
