using System.Threading;
using System.Threading.Tasks;

namespace ServiceBusExplorer.UIHelpers
{
    internal static class CancelableUiLoad
    {
        // Release the UI continuation on connection changes/close even when a legacy
        // SDK query cannot be canceled. Observe late failures without posting to the UI.
        internal static async Task<T> AwaitAsync<T>(Task<T> query, CancellationToken cancellationToken)
        {
            var canceled = new TaskCompletionSource<bool>();
            using (cancellationToken.Register(() => canceled.TrySetResult(true)))
            {
                if (await Task.WhenAny(query, canceled.Task).ConfigureAwait(false) != query)
                {
                    _ = query.ContinueWith(task => { var ignored = task.Exception; },
                        CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted |
                        TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                    cancellationToken.ThrowIfCancellationRequested();
                }
                var result = await query.ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                return result;
            }
        }
    }
}
