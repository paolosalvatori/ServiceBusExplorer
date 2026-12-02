using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ServiceBusExplorer.Pilot.Tests;

internal static class DesktopTestThread
{
    internal static Task Run(Func<Task> action)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            Exception failure = null;
            try
            {
                using var dispatcher = new Control();
                dispatcher.CreateControl();
                dispatcher.BeginInvoke(new Action(async () =>
                {
                    try { await action(); }
                    catch (Exception error) { failure = error; }
                    finally { Application.ExitThread(); }
                }));
                Application.Run();
            }
            catch (Exception error) { failure ??= error; }

            // Only release the next desktop test after this message loop and dispatcher are gone.
            if (failure == null)
                completion.SetResult();
            else
                completion.SetException(failure);
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task.WaitAsync(TimeSpan.FromSeconds(30));
    }
}
