using System.Drawing;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using ContentAlignment = System.Drawing.ContentAlignment;

namespace ServiceBusExplorer.UIHelpers.Theming
{
    public static partial class ThemeManager
    {
        // The insets Windows Forms uses, so that text does not move when a control is enabled or disabled.
        private const int FlatButtonTextInset = 4;
        private const int GlyphTextGap = 3;

        private static void AttachDisabledDrawing(Control control)
        {
            if (control is ButtonBase || control is Label)
                control.Paint += PaintDisabledText;
        }

        /// <summary>
        /// Windows Forms ignores ForeColor for disabled controls and derives the text color by darkening
        /// BackColor, which is unreadable on a dark background. Paint the text again in the muted color.
        /// </summary>
        private static void PaintDisabledText(object sender, PaintEventArgs e)
        {
            var control = (Control)sender;
            if (!IsDark || control.Enabled || string.IsNullOrEmpty(control.Text))
                return;

            switch (control)
            {
                case Button button when button.Image == null:
                    var border = button.FlatAppearance.BorderSize;
                    var inside = Rectangle.Inflate(button.ClientRectangle, -border, -border);
                    PaintDisabledText(e.Graphics, button, inside, Rectangle.Inflate(inside, -FlatButtonTextInset, 0),
                        button.TextAlign, button.UseMnemonic, button.AutoEllipsis);
                    break;
                case CheckBox check when check.Appearance == Appearance.Normal && HasLeftGlyph(check, check.CheckAlign):
                    PaintDisabledGlyphText(e.Graphics, check, check.TextAlign,
                        CheckBoxRenderer.GetGlyphSize(e.Graphics, CheckBoxState.UncheckedDisabled).Width, -1);
                    break;
                case RadioButton radio when radio.Appearance == Appearance.Normal && HasLeftGlyph(radio, radio.CheckAlign):
                    PaintDisabledGlyphText(e.Graphics, radio, radio.TextAlign,
                        RadioButtonRenderer.GetGlyphSize(e.Graphics, RadioButtonState.UncheckedDisabled).Width, 0);
                    break;
                case Label label when label.Image == null && label.BorderStyle == BorderStyle.None:
                    PaintDisabledText(e.Graphics, label, label.ClientRectangle, label.ClientRectangle,
                        label.TextAlign, label.UseMnemonic, label.AutoEllipsis);
                    break;
            }
        }

        private static bool HasLeftGlyph(ButtonBase button, ContentAlignment glyph) =>
            button.Image == null && glyph == ContentAlignment.MiddleLeft && button.RightToLeft != RightToLeft.Yes;

        private static void PaintDisabledGlyphText(Graphics graphics, ButtonBase button, ContentAlignment alignment,
            int glyphWidth, int verticalOffset)
        {
            // Keep the native glyph and replace everything to the right of it.
            var client = button.ClientRectangle;
            var background = Rectangle.FromLTRB(button.Padding.Left + glyphWidth + 1, client.Top, client.Right, client.Bottom);
            var text = Rectangle.FromLTRB(glyphWidth + GlyphTextGap, client.Top, client.Right, client.Bottom);
            text.Offset(0, verticalOffset);
            PaintDisabledText(graphics, button, background, text, alignment, button.UseMnemonic, button.AutoEllipsis);
        }

        private static void PaintDisabledText(Graphics graphics, Control control, Rectangle background, Rectangle bounds,
            ContentAlignment alignment, bool useMnemonic, bool ellipsis)
        {
            const ContentAlignment right = ContentAlignment.TopRight | ContentAlignment.MiddleRight | ContentAlignment.BottomRight;
            const ContentAlignment center = ContentAlignment.TopCenter | ContentAlignment.MiddleCenter | ContentAlignment.BottomCenter;
            const ContentAlignment bottom = ContentAlignment.BottomLeft | ContentAlignment.BottomCenter | ContentAlignment.BottomRight;
            const ContentAlignment middle = ContentAlignment.MiddleLeft | ContentAlignment.MiddleCenter | ContentAlignment.MiddleRight;

            using (var brush = new SolidBrush(control.BackColor))
                graphics.FillRectangle(brush, background);

            var flags = TextFormatFlags.TextBoxControl |
                ((alignment & right) != 0 ? TextFormatFlags.Right :
                    (alignment & center) != 0 ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left) |
                (useMnemonic ? TextFormatFlags.HidePrefix : TextFormatFlags.NoPrefix);
            // An auto-sized control always fits its text, so it must not wrap because of rounding.
            if (!control.AutoSize)
                flags |= TextFormatFlags.WordBreak;
            if (ellipsis)
                flags |= TextFormatFlags.EndEllipsis;
            if (control.RightToLeft == RightToLeft.Yes)
                flags |= TextFormatFlags.RightToLeft;

            var padding = control.Padding;
            var area = Rectangle.FromLTRB(bounds.Left + padding.Left, bounds.Top + padding.Top,
                bounds.Right - padding.Right, bounds.Bottom - padding.Bottom);
            // DrawText ignores vertical alignment for wrapped text and rounds it differently from Windows Forms.
            var free = area.Height - TextRenderer.MeasureText(graphics, control.Text, control.Font, area.Size, flags).Height;
            if (free > 0 && (alignment & (middle | bottom)) != 0)
                area.Y += (alignment & bottom) != 0 ? free : free / 2;
            TextRenderer.DrawText(graphics, control.Text, control.Font, area, Palette.MutedText, flags);
        }
    }
}
