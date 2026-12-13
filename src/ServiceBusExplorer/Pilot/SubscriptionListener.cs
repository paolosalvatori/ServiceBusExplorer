using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.UIHelpers;

namespace ServiceBusExplorer.Controls
{
    internal sealed class SubscriptionListener : UserControl
    {
        private sealed class Delivery
        {
            public Delivery(ProcessMessageEventArgs owner) => Owner = owner;
            public ProcessMessageEventArgs Owner { get; }
            public TaskCompletionSource<bool> Decision { get; } = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public override string ToString() => $"{Owner.Message.SequenceNumber}   {Owner.Message.MessageId}";
        }

        private readonly DesktopServiceBusConnection connection;
        private readonly string topic;
        private readonly string subscription;
        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly ListBox deliveries = new ListBox() { Name = "deliveries", HorizontalScrollbar = true, Dock = DockStyle.Fill };
        private readonly Button start = new Button() { Name = "start", Text = "Start", AutoSize = true };
        private readonly Button complete = new Button() { Name = "complete", Text = "Complete selected", AutoSize = true, Enabled = false };
        private readonly Label status = new Label() { Text = "Start to receive locked deliveries.", Dock = DockStyle.Bottom, AutoSize = true };
        private readonly TextBox outcomes = new TextBox
        {
            Name = "outcomes", ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Bottom, Height = 48
        };
        private ServiceBusProcessor processor;
        private Task starting = Task.CompletedTask;
        private Task shutdown;

        internal SubscriptionListener(DesktopServiceBusConnection connection, string topic, string subscription)
        {
            this.connection = connection;
            this.topic = topic;
            this.subscription = subscription;
            Size = new Size(540, 320);
            Dock = DockStyle.Fill;
            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top };
            actions.Controls.AddRange(new Control[] { start, complete });
            Controls.AddRange(new Control[] { deliveries, actions, outcomes, status });
            start.Click += async (_, __) => await (starting = StartAsync());
            deliveries.SelectedIndexChanged += (_, __) => UpdateAction();
            complete.Click += (_, __) =>
            {
                if (!lifetime.IsCancellationRequested && deliveries.SelectedItem is Delivery delivery)
                {
                    if (IsLocked(delivery)) delivery.Decision.TrySetResult(true);
                    else RecordOutcome(delivery, "not completed (lock unavailable)");
                }
                UpdateAction();
            };
            ListenerShutdownCoordinator.Shared.Register(ShutdownAsync);
        }

        private async Task StartAsync()
        {
            start.Enabled = false;
            try
            {
                processor = await connection.CreateSubscriptionProcessorAsync(topic, subscription, lifetime.Token);
                processor.ProcessMessageAsync += ReceiveAsync;
                processor.ProcessErrorAsync += args => ReportAsync(args.Exception.Message);
                await processor.StartProcessingAsync(lifetime.Token);
                if (!lifetime.IsCancellationRequested) status.Text = "Listening. Select a locked delivery to complete it. Close to stop.";
            }
            catch (Exception ex)
            {
                try
                {
                    if (processor != null) await processor.DisposeAsync();
                    processor = null;
                }
                catch (Exception cleanupError)
                {
                    // The processor may still own a receiver. Keep it for shutdown and reject further deliveries.
                    lifetime.Cancel();
                    complete.Enabled = false;
                    status.Text = "Close this listener to retry cleanup.";
                    outcomes.AppendText($"Start failed: {ex.Message}{Environment.NewLine}Cleanup failed: {cleanupError.Message}{Environment.NewLine}");
                    try { await processor.StopProcessingAsync(); }
                    catch (Exception stopError) { outcomes.AppendText($"Stop failed: {stopError.Message}{Environment.NewLine}"); }
                    return;
                }
                if (!lifetime.IsCancellationRequested)
                {
                    status.Text = ex.Message;
                    start.Enabled = true;
                }
            }
        }

        private bool IsLocked(Delivery delivery) => !lifetime.IsCancellationRequested &&
            !delivery.Owner.CancellationToken.IsCancellationRequested &&
            delivery.Owner.Message.LockedUntil > DateTimeOffset.UtcNow;

        private void UpdateAction() => complete.Enabled = deliveries.SelectedItem is Delivery delivery &&
            IsLocked(delivery) && !delivery.Decision.Task.IsCompleted;

        private Task ReportAsync(string message) => InvokeAsync(() => { status.Text = message; });

        private void RecordOutcome(Delivery delivery, string result)
        {
            outcomes.AppendText($"Delivery {delivery.Owner.Message.SequenceNumber}: {result}.{Environment.NewLine}");
        }

        private async Task PauseAfterExpiryAsync()
        {
            await InvokeAsync(() =>
            {
                if (lifetime.IsCancellationRequested) return;
                status.Text = "Lock expired. Close this listener and reopen it to receive again.";
                // Start the drain on the UI thread. The processor waits for this callback to return.
                _ = ObservePauseAsync();
            });
        }

        private async Task ObservePauseAsync()
        {
            try { await ShutdownAsync(); }
            catch (Exception ex) { status.Text = ex.Message; }
        }

        private async Task ReceiveAsync(ProcessMessageEventArgs args)
        {
            if (lifetime.IsCancellationRequested) return;
            if (!string.Equals(args.EntityPath, $"{topic}/Subscriptions/{subscription}", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(args.FullyQualifiedNamespace, connection.FullyQualifiedNamespace, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Received a delivery from an unexpected subscription.");

            var delivery = new Delivery(args);
            var remaining = args.Message.LockedUntil - DateTimeOffset.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                await PauseAfterExpiryAsync();
                return;
            }

            using var deadline = new CancellationTokenSource(remaining);
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token, lifetime.Token, args.CancellationToken);
            using var registration = wait.Token.Register(() => delivery.Decision.TrySetResult(false));
            bool settlementStarted = false;
            try
            {
                await InvokeAsync(() =>
                {
                    if (!wait.IsCancellationRequested) deliveries.Items.Add(delivery);
                });
                if (!await delivery.Decision.Task) return;

                // A winning click owns the request until this lock expires, including during shutdown.
                await connection.RequireNonSessionSubscriptionAsync(topic, subscription, deadline.Token);
                deadline.Token.ThrowIfCancellationRequested();
                if (args.Message.LockedUntil <= DateTimeOffset.UtcNow) throw new OperationCanceledException();
                settlementStarted = true;
                await args.CompleteMessageAsync(args.Message, deadline.Token);
                await InvokeAsync(() => RecordOutcome(delivery, "completed"));
            }
            catch (Exception ex)
            {
                var result = settlementStarted ? "completion unconfirmed" : "not completed";
                await InvokeAsync(() => RecordOutcome(delivery, $"{result} ({ex.Message})"));
            }
            finally
            {
                if (deadline.IsCancellationRequested || args.Message.LockedUntil <= DateTimeOffset.UtcNow)
                    await PauseAfterExpiryAsync();
                await InvokeAsync(() => { deliveries.Items.Remove(delivery); UpdateAction(); });
            }
        }

        internal Task ShutdownAsync() => shutdown ??= StopAsync();

        private async Task StopAsync()
        {
            start.Enabled = complete.Enabled = false;
            lifetime.Cancel();
            await starting;
            if (processor != null)
            {
                try { await processor.StopProcessingAsync(); }
                finally { await processor.DisposeAsync(); }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ListenerShutdownCoordinator.Shared.Unregister(ShutdownAsync);
                lifetime.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
