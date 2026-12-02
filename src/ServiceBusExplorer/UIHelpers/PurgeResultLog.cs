using System;
using System.Linq;
using ServiceBusExplorer.ServiceBus.Helpers;

namespace ServiceBusExplorer.UIHelpers
{
    internal static class PurgeResultLog
    {
        internal static void Write(PurgeResult result, Action<string> log, string entityType)
        {
            foreach (var operation in result.Operations)
            {
                var target = $"[{operation.EntityPath}] {entityType}{(operation.IsDeadLetterQueue ? " dead-letter queue" : string.Empty)}";
                if (operation.Succeeded)
                    log($"[{operation.TotalMessagesPurged}] messages have been purged from the {target} in [{operation.ElapsedMilliseconds / 1000}] seconds.");
                else
                {
                    var remaining = operation.RemainingMessages.HasValue
                        ? $" Last reported remaining count: [{operation.RemainingMessages}]."
                        : " The remaining message count could not be verified.";
                    log($"Purge failed for {target} after deleting [{operation.TotalMessagesPurged}] messages.{remaining} {operation.Exception?.Message}");
                }
            }
            var failed = result.Operations.Count(operation => !operation.Succeeded);
            log(result.Succeeded
                ? $"Purge completed: all [{result.Operations.Count}] targets reported empty; [{result.TotalMessagesPurged}] messages deleted."
                : $"Purge incomplete: [{failed}] of [{result.Operations.Count}] targets failed; [{result.TotalMessagesPurged}] messages deleted. See the target errors above.");
        }
    }
}
