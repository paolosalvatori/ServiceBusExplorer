using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.ServiceBus.Messaging;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.Utilities.Helpers;

namespace ServiceBusExplorer.Controls
{
    internal sealed class MessageListFilter : IDisposable
    {
        private readonly TextBox body;
        private readonly TextBox reason;
        private readonly System.Windows.Forms.Timer debounce = new System.Windows.Forms.Timer { Interval = 400 };
        private readonly BindingSource binding;
        private readonly DataGridView grid;
        private readonly Func<BrokeredMessage, bool, string> decode;
        private readonly WriteToLogDelegate log;
        private readonly Action clearDetails;
        private BrokeredMessage[] rows;
        private MessageBodyCache<BrokeredMessage> cache;
        private bool cacheAscii;
        private CancellationTokenSource filtering;
        private CancellationTokenSource discovery;
        private bool disposed;
        private Form dialog;

        private string expression = string.Empty;
        private Filter sql;
        private DateTime? from;
        private DateTime? to;
        private string path = string.Empty;
        private string value = string.Empty;
        private bool caseSensitive;

        internal MessageListFilter(PictureBox dateButton, BindingSource binding, DataGridView grid, bool deadletter,
            Func<BrokeredMessage, bool, string> decode, WriteToLogDelegate log, Action clearDetails)
        {
            this.binding = binding;
            this.grid = grid;
            this.decode = decode;
            this.log = log;
            this.clearDetails = clearDetails;
            body = AddSearchBox(dateButton, "bodySearch", "Search body…");
            if (deadletter) reason = AddSearchBox(body, "reasonSearch", "Search dead-letter reason…");
            debounce.Tick += async (_, __) => await Apply(true);
        }

        private TextBox AddSearchBox(Control previous, string name, string hint)
        {
            var box = new TextBox
            {
                Name = name, AccessibleName = hint, Location = new Point(previous.Right + 8, 1), Width = 160
            };
            box.HandleCreated += (_, __) => UIHelpers.NativeMethods.SendMessage(box.Handle, UIHelpers.NativeMethods.EM_SETCUEBANNER, IntPtr.Zero, hint);
            box.TextChanged += (_, __) =>
            {
                if (disposed) return;
                Cancel(ref filtering);
                debounce.Stop();
                if (rows != null) debounce.Start();
            };
            previous.Parent.Controls.Add(box);
            box.BringToFront();
            return box;
        }

        internal Task SetMessages(IEnumerable<BrokeredMessage> messages, bool clearSelection = false)
        {
            Cancel(ref discovery);
            Cancel(ref filtering);
            dialog?.Close();
            rows = messages.ToArray();
            cache = null;
            // While an active body query scans new rows, old rows must no longer be actionable.
            if (HasBodyQuery) Bind(Array.Empty<BrokeredMessage>());
            return Apply(false, clearSelection);
        }

        internal void RemoveMessages(IEnumerable<long> sequenceNumbers)
        {
            var removed = new HashSet<long>(sequenceNumbers);
            if (removed.Count == 0 || rows == null) return;
            _ = SetMessages(rows.Where(m => !removed.Contains(ServiceBusReceivedMessageAdapter.GetSourceSequenceNumber(m))),
                clearSelection: true);
        }

        private bool HasBodyQuery => !string.IsNullOrWhiteSpace(body.Text) || path.Length != 0;

        private MessageBodyCache<BrokeredMessage> Cache(bool ascii)
        {
            if (cache == null || cacheAscii != ascii)
            {
                cache = new MessageBodyCache<BrokeredMessage>();
                cacheAscii = ascii;
            }
            return cache;
        }

        internal void EditDates()
        {
            if (rows == null) return;
            var source = rows;
            using (var form = new DateTimeRangeForm(from, to))
            {
                if (!Accept(form, source)) return;
                from = form.DateTimeFrom;
                to = form.DateTimeTo;
            }
            _ = Apply(true);
        }

        internal void EditCriteria()
        {
            if (rows == null) return;
            var source = rows;
            using (var form = new BodyFilterForm(expression, body.Text, path, value, caseSensitive, reason?.Text))
            {
                form.Shown += async (_, __) => await DiscoverPaths(form, source);
                try
                {
                    if (!Accept(form, source)) return;
                    expression = form.PropertyFilterExpression;
                    sql = form.PropertyFilter;
                    path = form.SelectedJsonPath;
                    value = form.JsonPathValue;
                    caseSensitive = form.IsCaseSensitive;
                    body.Text = form.FreeTextFilter;
                    if (reason != null) reason.Text = form.DeadLetterReason;
                }
                finally { Cancel(ref discovery); }
            }
            _ = Apply(true);
        }

        private bool Accept(Form form, BrokeredMessage[] source)
        {
            dialog = form;
            try { return form.ShowDialog(grid.FindForm()) == DialogResult.OK && !disposed && source == rows; }
            finally { dialog = null; }
        }

        private async Task DiscoverPaths(BodyFilterForm form, BrokeredMessage[] source)
        {
            Cancel(ref discovery);
            var operation = discovery = new CancellationTokenSource();
            var token = operation.Token;
            try
            {
                var ascii = MainForm.SingletonMainForm.UseAscii;
                var currentCache = Cache(ascii);
                var paths = await Task.Run(() =>
                {
                    var choices = new HashSet<string>(StringComparer.Ordinal);
                    foreach (var row in source)
                    {
                        token.ThrowIfCancellationRequested();
                        MessageBodyFilterHelper.DiscoverPaths(currentCache.Read(row, m => decode(m, ascii)), choices);
                        if (choices.Count >= MessageBodyFilterHelper.MaxSuggestions) break;
                    }
                    return choices.OrderBy(p => p, StringComparer.Ordinal).ToArray();
                }, token);
                if (!token.IsCancellationRequested)
                {
                    form.ShowPaths(paths);
                    ReportLimit(currentCache);
                }
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                form.PathDiscoveryFailed();
                log("Could not discover JSON paths: " + ex.Message);
            }
            catch (Exception) when (token.IsCancellationRequested) { }
            finally
            {
                if (discovery == operation) discovery = null;
                operation.Dispose();
            }
        }

        private async Task Apply(bool report, bool clearSelection = false)
        {
            debounce.Stop();
            Cancel(ref filtering);
            if (rows == null || disposed) return;
            var operation = filtering = new CancellationTokenSource();
            var token = operation.Token;
            try
            {
                var candidates = rows.AsEnumerable();
                if (sql != null) candidates = candidates.Where(sql.Match);
                if (from.HasValue) candidates = candidates.Where(m => m.EnqueuedTimeUtc >= from.Value);
                if (to.HasValue) candidates = candidates.Where(m => m.EnqueuedTimeUtc <= to.Value);
                var reasonText = reason?.Text.Trim();
                if (!string.IsNullOrEmpty(reasonText))
                    candidates = candidates.Where(m => MatchesReason(m, reasonText));

                var snapshot = candidates.ToArray();
                var result = snapshot;
                if (HasBodyQuery)
                {
                    var ascii = MainForm.SingletonMainForm.UseAscii;
                    var currentCache = Cache(ascii);
                    var text = body.Text.Trim();
                    var jsonPath = path;
                    var jsonValue = value;
                    var matchCase = caseSensitive;
                    result = await Task.Run(() => snapshot.Where(row =>
                    {
                        token.ThrowIfCancellationRequested();
                        return MessageBodyFilterHelper.Matches(currentCache.Read(row, m => decode(m, ascii)),
                            text, jsonPath, jsonValue, matchCase);
                    }).ToArray(), token);
                    if (token.IsCancellationRequested) return;
                    ReportLimit(currentCache);
                }
                Bind(result);
                if (clearSelection) grid.ClearSelection();
                if (report)
                {
                    if (sql != null || from.HasValue || to.HasValue)
                        log($"The filter expression [{expression}] from {from ?? DateTime.MinValue} to {to ?? DateTime.MaxValue} has been successfully applied. [{result.Length}] messages retrieved.");
                    else if (HasBodyQuery || !string.IsNullOrEmpty(reasonText))
                        log($"Message filter applied. [{result.Length}] messages matched.");
                    else log("The filter expression has been removed.");
                }
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                Bind(Array.Empty<BrokeredMessage>());
                log("Could not filter messages: " + ex.Message);
            }
            catch (Exception) when (token.IsCancellationRequested) { }
            finally
            {
                if (filtering == operation) filtering = null;
                operation.Dispose();
            }
        }

        private static bool MatchesReason(BrokeredMessage message, string text)
        {
            var reason = message.Properties.TryGetValue("DeadLetterReason", out var property)
                ? property?.ToString() : ServiceBusReceivedMessageAdapter.GetReceivedMetadata(message)?.DeadLetterReason;
            return reason != null && reason.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ReportLimit(MessageBodyCache<BrokeredMessage> currentCache)
        {
            if (currentCache.TakeLimitWarning())
                log("Body filter cache reached its 64 MiB budget. Remaining bodies are searched without caching.");
        }

        private void Bind(BrokeredMessage[] messages)
        {
            binding.DataSource = new SortableBindingList<BrokeredMessage>(messages)
            {
                AllowEdit = false, AllowNew = false, AllowRemove = reason != null
            };
            grid.DataSource = binding;
            if (messages.Length == 0) clearDetails();
        }

        private static void Cancel(ref CancellationTokenSource pending)
        {
            pending?.Cancel();
            pending = null;
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            dialog?.Close();
            debounce.Dispose();
            body.Dispose();
            reason?.Dispose();
            Cancel(ref filtering);
            Cancel(ref discovery);
            cache = null;
            rows = null;
        }
    }
}
