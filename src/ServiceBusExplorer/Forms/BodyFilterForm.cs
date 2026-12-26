using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.ServiceBus.Messaging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.UIHelpers;

namespace ServiceBusExplorer.Forms
{
    internal sealed class BodyFilterForm : ThemedForm
    {
        private readonly TextBox propertyFilter = new TextBox { Name = "propertyFilter" };
        private readonly TextBox freeText = new TextBox { Name = "freeText" };
        private readonly ComboBox jsonPath = new ComboBox { Name = "jsonPath", DropDownStyle = ComboBoxStyle.DropDown, FlatStyle = FlatStyle.Flat };
        private readonly TextBox jsonValue = new TextBox { Name = "jsonValue" };
        private readonly CheckBox caseSensitive = new CheckBox { Text = "Case sensitive (body and JSON value)", AutoSize = true };
        private readonly TextBox reason = new TextBox { Name = "deadLetterReason" };
        private readonly Label pathStatus = new Label { Text = "Finding JSON paths in loaded messages…", AutoSize = true };

        internal string PropertyFilterExpression => propertyFilter.Text.Trim();
        internal string FreeTextFilter => freeText.Text.Trim();
        internal string SelectedJsonPath => jsonPath.Text.Trim();
        internal string JsonPathValue => jsonValue.Text.Trim();
        internal string DeadLetterReason => reason.Text.Trim();
        internal bool IsCaseSensitive => caseSensitive.Checked;
        internal Filter PropertyFilter { get; private set; }

        internal BodyFilterForm(string expression, string text, string path, string value, bool matchCase, string deadLetterReason)
        {
            Text = "Message Filter";
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = MaximizeBox = ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            propertyFilter.Text = expression;
            freeText.Text = text;
            jsonPath.Text = path;
            jsonValue.Text = value;
            caseSensitive.Checked = matchCase;
            var layout = new TableLayoutPanel
            {
                AutoSize = true, Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 2
            };
            void AddRow(string label, Control field)
            {
                var row = layout.RowCount++;
                layout.Controls.Add(new Label { Text = label, Anchor = AnchorStyles.Left, AutoSize = true }, 0, row);
                field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                field.MinimumSize = new Size(310, 0);
                layout.Controls.Add(field, 1, row);
            }

            AddRow("Property filter (SQL)", propertyFilter);
            AddRow("Body contains", freeText);
            AddRow("JSON path", jsonPath);
            AddRow("", pathStatus);
            AddRow("Value contains", jsonValue);
            AddRow("", caseSensitive);
            if (deadLetterReason != null)
            {
                reason.Text = deadLetterReason;
                AddRow("Dead-letter reason contains", reason);
            }

            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
            var cancel = new Button { Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel };
            var apply = new Button { Name = "apply", Text = "Apply", AutoSize = true };
            var clear = new Button { Name = "clear", Text = "Clear fields", AutoSize = true };
            apply.Click += (_, __) =>
            {
                try
                {
                    if (SelectedJsonPath.Length > 0) new JObject().SelectTokens(SelectedJsonPath).ToList();
                }
                catch (JsonException ex)
                {
                    MessageBox.Show(this, ex.Message, "Invalid JSON path", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    jsonPath.Focus();
                    return;
                }
                try
                {
                    if (PropertyFilterExpression.Length > 0)
                    {
                        var sql = new SqlFilter(PropertyFilterExpression);
                        sql.Validate();
                        PropertyFilter = sql.Preprocess();
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Invalid SQL filter", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    propertyFilter.Focus();
                    return;
                }
                DialogResult = DialogResult.OK;
            };
            clear.Click += (_, __) =>
            {
                propertyFilter.Clear();
                freeText.Clear();
                jsonPath.Text = string.Empty;
                jsonValue.Clear();
                reason.Clear();
                caseSensitive.Checked = false;
                PropertyFilter = null;
                DialogResult = DialogResult.OK;
            };
            foreach (var button in new[] { cancel, apply, clear })
                buttons.Controls.Add(HouseStyle.Apply(button));
            layout.Controls.Add(buttons, 0, layout.RowCount++);
            layout.SetColumnSpan(buttons, 2);
            Controls.Add(layout);
            AcceptButton = apply;
            CancelButton = cancel;
        }

        internal void ShowPaths(string[] paths)
        {
            // Leave the current edit intact, including paths outside this batch.
            jsonPath.Items.AddRange(paths);
            if (paths.Length == MessageBodyFilterHelper.MaxSuggestions)
                pathStatus.Text = $"Showing {paths.Length} paths. You can enter another.";
            else
                pathStatus.Text = paths.Length == 0 ? "No paths found. You can enter a JSON path." : "Select a path or enter your own.";
        }

        internal void PathDiscoveryFailed() => pathStatus.Text = "Could not list paths. You can enter a JSON path.";
    }
}
