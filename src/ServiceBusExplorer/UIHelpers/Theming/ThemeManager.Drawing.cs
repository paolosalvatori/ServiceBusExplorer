using System;
using System.Drawing;
using System.Windows.Forms;
using ServiceBusExplorer.Controls;

namespace ServiceBusExplorer.UIHelpers.Theming
{
    public static partial class ThemeManager
    {
        private static void AttachDrawing(Control control, ControlState state)
        {
            if (!IsThemeExcludedControl(control))
            {
                control.EnabledChanged += EnabledChanged;
                if (control is ButtonBase || control is Label || control is GroupBox)
                    control.Paint += PaintDisabledControl;
                if (control is ButtonBase button)
                    button.ForeColorChanged += ButtonForeColorChanged;
                if (control is Button)
                {
                    control.MouseEnter += ButtonMouseEnter;
                    control.MouseLeave += ButtonMouseLeave;
                }
            }
            switch (control)
            {
                case TabControl tabs:
                    tabs.DrawItem += DrawTab;
                    state.TabWindow = new ThemeNativeMethods.TabWindow(tabs);
                    break;
                case ComboBox combo:
                    combo.DrawItem += DrawCombo;
                    if (combo is PopupComboBox popup)
                        popup.DropDown += PopupOpening;
                    break;
                case TreeView tree:
                    tree.DrawNode += DrawNode;
                    tree.NodeMouseClick += TreeNodeMouseClick;
                    break;
                case ListView list:
                    list.DrawColumnHeader += DrawColumnHeader;
                    list.DrawItem += DrawListItem;
                    list.DrawSubItem += DrawListSubItem;
                    break;
                case DataGridView grid:
                    grid.CellFormatting += FormatCell;
                    grid.EditingControlShowing += EditingControlShowing;
                    grid.ColumnAdded += ColumnAdded;
                    break;
                case ToolStrip strip:
                    strip.ItemAdded += ItemAdded;
                    if (strip is ToolStripDropDown menu)
                        menu.Opening += MenuOpening;
                    break;
            }
        }

        private static void EnabledChanged(object sender, EventArgs e)
        {
            if (!IsThemed)
                return;
            var control = (Control)sender;
            if (IsThemeExcludedControl(control))
                return;
            var snapshot = controls.GetValue(control, CreateState).Snapshot;
            CaptureControl(control, snapshot);
            // This event may apply a themed color before the queued full refresh runs.
            snapshot.Applied = true;
            ApplyThemedForeColor(control);
            control.Invalidate();
        }

        private static void PaintDisabledControl(object sender, PaintEventArgs e)
        {
            var control = (Control)sender;
            if (!IsDark || control.Enabled || string.IsNullOrEmpty(control.Text))
                return;

            switch (control)
            {
                case CheckBox check when check.Appearance == Appearance.Normal:
                    PaintDisabledToggle(check, e.Graphics, GetCheckGlyphSize(check, e.Graphics), check.CheckAlign, isCheckBox: true);
                    break;
                case RadioButton radio when radio.Appearance == Appearance.Normal:
                    PaintDisabledToggle(radio, e.Graphics, GetRadioGlyphSize(radio, e.Graphics), radio.CheckAlign, isCheckBox: false);
                    break;
                case ButtonBase button:
                    PaintDisabledButton(button, e.Graphics);
                    break;
                case Label label:
                    PaintDisabledLabel(label, e.Graphics);
                    break;
                case GroupBox groupBox:
                    PaintDisabledGroupBox(groupBox, e.Graphics);
                    break;
            }
        }

        private static Size GetCheckGlyphSize(CheckBox check, Graphics graphics)
        {
            var state = check.CheckState switch
            {
                CheckState.Checked => System.Windows.Forms.VisualStyles.CheckBoxState.CheckedDisabled,
                CheckState.Indeterminate => System.Windows.Forms.VisualStyles.CheckBoxState.MixedDisabled,
                _ => System.Windows.Forms.VisualStyles.CheckBoxState.UncheckedDisabled
            };
            return CheckBoxRenderer.GetGlyphSize(graphics, state);
        }

        private static Size GetRadioGlyphSize(RadioButton radio, Graphics graphics)
        {
            var state = radio.Checked
                ? System.Windows.Forms.VisualStyles.RadioButtonState.CheckedDisabled
                : System.Windows.Forms.VisualStyles.RadioButtonState.UncheckedDisabled;
            return RadioButtonRenderer.GetGlyphSize(graphics, state);
        }

        private static void PaintDisabledToggle(
            ButtonBase toggle,
            Graphics graphics,
            Size glyph,
            ContentAlignment checkAlign,
            bool isCheckBox)
        {
            var rightToLeft = toggle.RightToLeft == RightToLeft.Yes;
            var effectiveCheck = FlipHorizontalAlignment(checkAlign, rightToLeft);
            var client = DeflatePadding(toggle.ClientRectangle, toggle.Padding);
            var gap = isCheckBox ? 4 : 3;
            var yAdjust = isCheckBox && toggle.FlatStyle == FlatStyle.Standard && Application.RenderWithVisualStyles ? -1 : 0;

            Rectangle eraseBounds;
            Rectangle textBounds;
            switch (effectiveCheck)
            {
                case ContentAlignment.TopRight:
                case ContentAlignment.MiddleRight:
                case ContentAlignment.BottomRight:
                    eraseBounds = new Rectangle(0, 0, Math.Max(0, client.Right - glyph.Width - 2), toggle.ClientSize.Height);
                    textBounds = new Rectangle(
                        client.X + 2,
                        client.Y + 2 + yAdjust,
                        Math.Max(0, client.Width - glyph.Width - gap - 2),
                        Math.Max(0, client.Height - 4));
                    break;
                case ContentAlignment.TopCenter:
                    eraseBounds = new Rectangle(
                        0,
                        client.Y + glyph.Height + 2,
                        toggle.ClientSize.Width,
                        Math.Max(0, toggle.ClientSize.Height - (client.Y + glyph.Height + 2)));
                    textBounds = new Rectangle(
                        client.X + 2,
                        client.Y + glyph.Height + 3,
                        Math.Max(0, client.Width - 4),
                        Math.Max(0, client.Height - glyph.Height - 5));
                    break;
                case ContentAlignment.BottomCenter:
                    eraseBounds = new Rectangle(0, 0, toggle.ClientSize.Width, Math.Max(0, client.Bottom - glyph.Height - 2));
                    textBounds = new Rectangle(
                        client.X + 2,
                        client.Y + 2,
                        Math.Max(0, client.Width - 4),
                        Math.Max(0, client.Height - glyph.Height - 5));
                    break;
                case ContentAlignment.MiddleCenter:
                    eraseBounds = Rectangle.Empty;
                    textBounds = new Rectangle(
                        client.X + 2,
                        client.Y + 2 + yAdjust,
                        Math.Max(0, client.Width - 4),
                        Math.Max(0, client.Height - 4));
                    break;
                default:
                    var textStart = client.X + glyph.Width + 2;
                    eraseBounds = new Rectangle(
                        textStart,
                        0,
                        Math.Max(0, toggle.ClientSize.Width - textStart),
                        toggle.ClientSize.Height);
                    textBounds = new Rectangle(
                        client.X + glyph.Width + gap,
                        client.Y + 2 + yAdjust,
                        Math.Max(0, client.Width - glyph.Width - gap - 2),
                        Math.Max(0, client.Height - 4));
                    break;
            }

            if (!HasButtonImage(toggle) && eraseBounds.Width > 0 && eraseBounds.Height > 0)
            {
                using (var background = new SolidBrush(EffectiveBackColor(toggle)))
                    graphics.FillRectangle(background, eraseBounds);
            }

            if (textBounds.Width > 0 && textBounds.Height > 0)
            {
                TextRenderer.DrawText(
                    graphics,
                    toggle.Text,
                    toggle.Font,
                    textBounds,
                    Palette.MutedText,
                    ControlTextFormatFlags(toggle.TextAlign, rightToLeft, toggle.AutoEllipsis, toggle.UseMnemonic));
            }
        }

        private static void PaintDisabledButton(ButtonBase button, Graphics graphics)
        {
            var border = button.FlatStyle == FlatStyle.Flat ? Math.Max(0, button.FlatAppearance.BorderSize) : 2;
            var interior = Rectangle.Inflate(button.ClientRectangle, -border, -border);
            if (!HasButtonImage(button) && interior.Width > 0 && interior.Height > 0)
            {
                using (var background = new SolidBrush(EffectiveBackColor(button)))
                    graphics.FillRectangle(background, interior);
            }

            var textBounds = DeflatePadding(Rectangle.Inflate(button.ClientRectangle, -4, -4), button.Padding);
            if (textBounds.Width > 0 && textBounds.Height > 0)
            {
                TextRenderer.DrawText(
                    graphics,
                    button.Text,
                    button.Font,
                    textBounds,
                    Palette.MutedText,
                    ControlTextFormatFlags(button.TextAlign, button.RightToLeft == RightToLeft.Yes, button.AutoEllipsis, button.UseMnemonic));
            }
        }

        private static void PaintDisabledLabel(Label label, Graphics graphics)
        {
            if (label.Image == null && (label.ImageList == null || (label.ImageIndex < 0 && string.IsNullOrEmpty(label.ImageKey))))
            {
                using (var background = new SolidBrush(EffectiveBackColor(label)))
                    graphics.FillRectangle(background, label.ClientRectangle);
            }

            var textBounds = DeflatePadding(label.ClientRectangle, label.Padding);
            if (textBounds.Width > 0 && textBounds.Height > 0)
            {
                TextRenderer.DrawText(
                    graphics,
                    label.Text,
                    label.Font,
                    textBounds,
                    Palette.MutedText,
                    ControlTextFormatFlags(label.TextAlign, label.RightToLeft == RightToLeft.Yes, label.AutoEllipsis, label.UseMnemonic));
            }
        }

        private static void PaintDisabledGroupBox(GroupBox groupBox, Graphics graphics)
        {
            var flags = TextFormatFlags.TextBoxControl | TextFormatFlags.WordBreak | TextFormatFlags.HidePrefix;
            if (groupBox.RightToLeft == RightToLeft.Yes)
                flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
            using (var background = new SolidBrush(EffectiveBackColor(groupBox)))
                graphics.FillRectangle(background, groupBox.ClientRectangle);
            GroupBoxRenderer.DrawGroupBox(graphics, groupBox.ClientRectangle, groupBox.Text, groupBox.Font,
                Palette.MutedText, flags, System.Windows.Forms.VisualStyles.GroupBoxState.Disabled);
        }

        private static bool HasButtonImage(ButtonBase button) =>
            button.Image != null ||
            (button.ImageList != null && (button.ImageIndex >= 0 || !string.IsNullOrEmpty(button.ImageKey)));

        private static Color EffectiveBackColor(Control control)
        {
            for (var current = control; current != null; current = current.Parent)
                if (current.BackColor.A == 255)
                    return current.BackColor;
            return Palette.Background;
        }

        private static Rectangle DeflatePadding(Rectangle bounds, Padding padding) =>
            new Rectangle(
                bounds.X + padding.Left,
                bounds.Y + padding.Top,
                Math.Max(0, bounds.Width - padding.Horizontal),
                Math.Max(0, bounds.Height - padding.Vertical));

        private static ContentAlignment FlipHorizontalAlignment(ContentAlignment alignment, bool rightToLeft)
        {
            if (!rightToLeft)
                return alignment;
            return alignment switch
            {
                ContentAlignment.TopLeft => ContentAlignment.TopRight,
                ContentAlignment.TopRight => ContentAlignment.TopLeft,
                ContentAlignment.MiddleLeft => ContentAlignment.MiddleRight,
                ContentAlignment.MiddleRight => ContentAlignment.MiddleLeft,
                ContentAlignment.BottomLeft => ContentAlignment.BottomRight,
                ContentAlignment.BottomRight => ContentAlignment.BottomLeft,
                _ => alignment
            };
        }

        private static TextFormatFlags ControlTextFormatFlags(
            ContentAlignment alignment,
            bool rightToLeft,
            bool autoEllipsis,
            bool useMnemonic)
        {
            var effective = FlipHorizontalAlignment(alignment, rightToLeft);
            var flags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl;
            flags |= effective switch
            {
                ContentAlignment.TopCenter => TextFormatFlags.Top | TextFormatFlags.HorizontalCenter,
                ContentAlignment.TopRight => TextFormatFlags.Top | TextFormatFlags.Right,
                ContentAlignment.MiddleLeft => TextFormatFlags.VerticalCenter | TextFormatFlags.Left,
                ContentAlignment.MiddleCenter => TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter,
                ContentAlignment.MiddleRight => TextFormatFlags.VerticalCenter | TextFormatFlags.Right,
                ContentAlignment.BottomLeft => TextFormatFlags.Bottom | TextFormatFlags.Left,
                ContentAlignment.BottomCenter => TextFormatFlags.Bottom | TextFormatFlags.HorizontalCenter,
                ContentAlignment.BottomRight => TextFormatFlags.Bottom | TextFormatFlags.Right,
                _ => TextFormatFlags.Top | TextFormatFlags.Left
            };
            if (rightToLeft)
                flags |= TextFormatFlags.RightToLeft;
            if (autoEllipsis)
                flags |= TextFormatFlags.EndEllipsis;
            flags |= useMnemonic ? TextFormatFlags.HidePrefix : TextFormatFlags.NoPrefix;
            return flags;
        }

        private static void DrawTab(object sender, DrawItemEventArgs e)
        {
            if (!IsThemed)
                return;
            var tabs = (TabControl)sender;
            if (e.Index < 0 || e.Index >= tabs.TabCount)
                return;
            var page = tabs.TabPages[e.Index];
            var selected = tabs.SelectedIndex == e.Index;
            using (var brush = new SolidBrush(selected ? Palette.Raised : Palette.Background))
                e.Graphics.FillRectangle(brush, e.Bounds);
            var text = Rectangle.Inflate(e.Bounds, -2, -2);
            if (tabs.ImageList != null)
            {
                Image image = null;
                if (page.ImageIndex >= 0 && page.ImageIndex < tabs.ImageList.Images.Count)
                    image = tabs.ImageList.Images[page.ImageIndex];
                else if (!string.IsNullOrEmpty(page.ImageKey) && tabs.ImageList.Images.ContainsKey(page.ImageKey))
                    image = tabs.ImageList.Images[page.ImageKey];
                if (image != null)
                {
                    e.Graphics.DrawImage(image, text.Left, text.Top + (text.Height - image.Height) / 2);
                    text.X += image.Width + 4;
                    text.Width -= image.Width + 4;
                }
            }
            TextRenderer.DrawText(e.Graphics, page.Text, tabs.Font, text, Palette.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            if (selected)
            {
                using (var accent = new Pen(Palette.Accent, 2))
                    e.Graphics.DrawLine(accent, e.Bounds.Left + 2, e.Bounds.Bottom - 2, e.Bounds.Right - 2, e.Bounds.Bottom - 2);
                if (tabs.Focused)
                    ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(e.Bounds, -3, -4), Palette.Text, Palette.Raised);
            }
        }

        private static void DrawCombo(object sender, DrawItemEventArgs e)
        {
            if (!IsThemed)
                return;
            var combo = (ComboBox)sender;
            var selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(selected ? Palette.Selection : Palette.Surface))
                e.Graphics.FillRectangle(brush, e.Bounds);
            var text = e.Index >= 0 && e.Index < combo.Items.Count ? combo.GetItemText(combo.Items[e.Index]) : combo.Text;
            TextRenderer.DrawText(e.Graphics, text, e.Font, Rectangle.Inflate(e.Bounds, -2, 0),
                !combo.Enabled ? Palette.MutedText : selected ? Palette.SelectionText : Palette.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            e.DrawFocusRectangle();
        }

        private static void PopupOpening(object sender, EventArgs e)
        {
            var popup = (PopupComboBox)sender;
            if (popup.DropDownControl != null)
                Register(popup.DropDownControl);
        }

        private static void DrawNode(object sender, DrawTreeNodeEventArgs e)
        {
            if (!IsThemed)
            {
                e.DrawDefault = true;
                return;
            }
            var tree = (TreeView)sender;
            var selected = (e.State & TreeNodeStates.Selected) != 0;
            var background = selected ? Palette.Selection : Palette.Surface;
            var foreground = selected ? Palette.SelectionText :
                e.Node.ForeColor.IsEmpty ? Palette.Text : ReadableTreeNodeText(e.Node.ForeColor, background);
            using (var brush = new SolidBrush(background))
                e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, e.Node.Text, e.Node.NodeFont ?? tree.Font, e.Bounds, foreground,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if ((e.State & TreeNodeStates.Focused) != 0 && tree.Focused)
                ControlPaint.DrawFocusRectangle(e.Graphics, e.Bounds, foreground, background);
        }

        private static Color ReadableTreeNodeText(Color original, Color background)
        {
            if (!IsThemed || original.IsEmpty)
                return original;
            if (IsHighContrast || original.IsSystemColor)
                return ReadableText(original);
            return EnsureContrastPreservingHue(original, background);
        }

        private static Color EnsureContrastPreservingHue(Color original, Color background)
        {
            if (ColorContrast.Ratio(original, background) >= 4.5)
                return original;

            for (var step = 1; step <= 8; step++)
            {
                var candidate = BlendTowards(original, Color.White, step / 8d);
                if (ColorContrast.Ratio(candidate, background) >= 4.5)
                    return candidate;
            }

            return Color.White;
        }

        private static Color BlendTowards(Color from, Color to, double amount)
        {
            return Color.FromArgb(
                255,
                (int)Math.Round(from.R + ((to.R - from.R) * amount)),
                (int)Math.Round(from.G + ((to.G - from.G) * amount)),
                (int)Math.Round(from.B + ((to.B - from.B) * amount)));
        }

        private static void DrawColumnHeader(object sender, DrawListViewColumnHeaderEventArgs e)
        {
            if (!IsThemed)
                return;
            e.DrawDefault = false;
            using (var background = new SolidBrush(Palette.Raised))
            using (var border = new Pen(Palette.Border))
            {
                e.Graphics.FillRectangle(background, e.Bounds);
                e.Graphics.DrawLine(border, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
                e.Graphics.DrawLine(border, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
            }
            var alignment = e.Header.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right :
                e.Header.TextAlign == HorizontalAlignment.Center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;
            TextRenderer.DrawText(e.Graphics, e.Header.Text, e.Font, Rectangle.Inflate(e.Bounds, -4, 0),
                Palette.Text, alignment | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private static void DrawListItem(object sender, DrawListViewItemEventArgs e)
        {
            if (IsThemed)
                e.DrawDefault = ((ListView)sender).View != View.Details;
        }

        private static void DrawListSubItem(object sender, DrawListViewSubItemEventArgs e)
        {
            if (!IsThemed)
                return;
            e.DrawDefault = false;
            var selected = e.Item.Selected;
            using (var brush = new SolidBrush(selected ? Palette.Selection : Palette.Surface))
                e.Graphics.FillRectangle(brush, e.Bounds);
            var list = (ListView)sender;
            var bounds = Rectangle.Inflate(e.Bounds, -4, 0);
            if (e.ColumnIndex == 0 && list.CheckBoxes)
            {
                var box = new Rectangle(bounds.Left, bounds.Top + (bounds.Height - 13) / 2, 13, 13);
                using (var background = new SolidBrush(Palette.Surface))
                using (var border = new Pen(Palette.Border))
                using (var check = new Pen(Palette.Accent, 2))
                {
                    e.Graphics.FillRectangle(background, box);
                    e.Graphics.DrawRectangle(border, box);
                    if (e.Item.Checked)
                        e.Graphics.DrawLines(check, new[] { new Point(box.X + 2, box.Y + 6),
                            new Point(box.X + 5, box.Y + 9), new Point(box.X + 11, box.Y + 3) });
                }
                bounds.X += 18;
                bounds.Width -= 18;
            }
            if (e.ColumnIndex == 0 && list.SmallImageList != null)
            {
                Image image = null;
                if (e.Item.ImageIndex >= 0 && e.Item.ImageIndex < list.SmallImageList.Images.Count)
                    image = list.SmallImageList.Images[e.Item.ImageIndex];
                else if (!string.IsNullOrEmpty(e.Item.ImageKey) && list.SmallImageList.Images.ContainsKey(e.Item.ImageKey))
                    image = list.SmallImageList.Images[e.Item.ImageKey];
                if (image != null)
                {
                    e.Graphics.DrawImage(image, bounds.Left, bounds.Top + (bounds.Height - image.Height) / 2);
                    bounds.X += image.Width + 4;
                    bounds.Width -= image.Width + 4;
                }
            }
            var alignment = e.Header.TextAlign == HorizontalAlignment.Right ? TextFormatFlags.Right :
                e.Header.TextAlign == HorizontalAlignment.Center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left;
            TextRenderer.DrawText(e.Graphics, e.SubItem.Text, e.SubItem.Font, bounds,
                selected ? Palette.SelectionText :
                e.SubItem.ForeColor == SystemColors.GrayText ? Palette.MutedText : ReadableText(e.SubItem.ForeColor),
                alignment | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        private static void FormatCell(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (!IsThemed)
                return;
            var grid = (DataGridView)sender;
            var color = e.CellStyle.BackColor;
            var semantic = ClassifySemanticColor(color);
            if (semantic == SemanticColor.Error)
                e.CellStyle.BackColor = Palette.ErrorBackground;
            else if (semantic == SemanticColor.Warning)
                e.CellStyle.BackColor = Palette.WarningBackground;
            else if (color.GetBrightness() > 0.5)
                e.CellStyle.BackColor = e.RowIndex % 2 == 0 ? Palette.Surface : Palette.Background;
            e.CellStyle.ForeColor = ReadableText(e.CellStyle.ForeColor);
            e.CellStyle.SelectionBackColor = Palette.Selection;
            e.CellStyle.SelectionForeColor = Palette.SelectionText;
        }

        private static void EditingControlShowing(object sender, DataGridViewEditingControlShowingEventArgs e)
        {
            if (!IsThemeExcludedControl(e.Control))
                Apply(e.Control);
        }

        private static void ColumnAdded(object sender, DataGridViewColumnEventArgs e)
        {
            if (IsThemed)
            {
                CaptureStyle(e.Column.DefaultCellStyle);
                ApplyStyle(e.Column.DefaultCellStyle, Palette.Surface);
            }
        }

        private static void ItemAdded(object sender, ToolStripItemEventArgs e) => ApplyItems((ToolStrip)sender);
        private static void MenuOpening(object sender, System.ComponentModel.CancelEventArgs e) => Apply((Control)sender);

        private static void ButtonForeColorChanged(object sender, EventArgs e)
        {
            if (!IsThemed || IsThemeExcludedControl((Control)sender))
                return;

            var button = (ButtonBase)sender;
            var state = controls.GetValue(button, CreateState);
            if (state.UpdatingButtonForeground)
                return;
            if (IsSemanticButtonColor(button.ForeColor))
                state.ButtonSemanticForeColor = button.ForeColor;
            // Legacy hover handlers write White on entry and ControlText before our leave handler.
            // Outside that feedback, a neutral assignment resets the runtime semantic override.
            else if (!state.ButtonHovered && button.ForeColor.ToArgb() != Color.White.ToArgb())
                state.ButtonSemanticForeColor = null;
            UpdateButtonForeground(button, ExpectedThemedForeColor(button));
        }

        private static void ButtonMouseEnter(object sender, EventArgs e) => SetButtonHovered((Button)sender, true);
        private static void ButtonMouseLeave(object sender, EventArgs e) => SetButtonHovered((Button)sender, false);

        private static void SetButtonHovered(Button button, bool hovered)
        {
            controls.GetValue(button, CreateState).ButtonHovered = hovered;
            if (IsThemed)
                ApplyThemedForeColor(button);
        }

        private static void TreeNodeMouseClick(object sender, TreeNodeMouseClickEventArgs e)
        {
            if (e.Button == MouseButtons.Right && e.Node?.ContextMenuStrip != null)
                Register(e.Node.ContextMenuStrip);
        }
    }
}
