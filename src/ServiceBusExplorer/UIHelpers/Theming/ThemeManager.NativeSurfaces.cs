using System;
using System.Drawing;
using System.Windows.Forms;

namespace ServiceBusExplorer.UIHelpers.Theming
{
    // Repaints the parts that Windows draws in light colors, whatever the colors of the control are.
    public static partial class ThemeManager
    {
        private static void AttachNativeSurfaceDrawing(Control control)
        {
            if (control is GroupBox)
                control.Paint += PaintGroupBox;
            else if (control.Parent is UpDownBase && !(control is TextBoxBase))
                control.Paint += PaintSpinButtons;
        }

        private static void PaintGroupBox(object sender, PaintEventArgs e)
        {
            if (!IsThemed)
                return;

            var group = (GroupBox)sender;
            var textHeight = group.Text.Length == 0 ? 0 : group.Font.Height;
            using (var background = new SolidBrush(Palette.Background))
            using (var border = new Pen(Palette.Border))
            {
                e.Graphics.FillRectangle(background, group.ClientRectangle);
                // Without a caption, Windows also leaves room for half a line of text above the frame.
                var top = group.Font.Height / 2;
                e.Graphics.DrawRectangle(border, 0, top, group.Width - 1, group.Height - top - 1);
                if (textHeight == 0)
                    return;
                var size = TextRenderer.MeasureText(e.Graphics, group.Text, group.Font);
                var bounds = new Rectangle(6, 0, Math.Min(size.Width, Math.Max(0, group.Width - 12)), textHeight);
                e.Graphics.FillRectangle(background, bounds);
                TextRenderer.DrawText(e.Graphics, group.Text, group.Font, bounds,
                    group.Enabled ? group.ForeColor : Palette.MutedText, TextFormatFlags.EndEllipsis);
            }
        }

        private static void PaintSpinButtons(object sender, PaintEventArgs e)
        {
            if (!IsThemed)
                return;

            var buttons = (Control)sender;
            var half = buttons.Height / 2;
            var pointer = buttons.PointToClient(Cursor.Position);
            using (var border = new Pen(Palette.Border))
                for (var index = 0; index < 2; index++)
                {
                    var bounds = new Rectangle(0, index * half, buttons.Width, index == 0 ? half : buttons.Height - half);
                    using (var background = new SolidBrush(
                        buttons.Enabled && bounds.Contains(pointer) ? Palette.Hover : Palette.Raised))
                        e.Graphics.FillRectangle(background, bounds);
                    e.Graphics.DrawRectangle(border, bounds.X, bounds.Y, bounds.Width - 1, bounds.Height - 1);

                    var x = bounds.X + bounds.Width / 2;
                    var y = bounds.Y + bounds.Height / 2;
                    var direction = index == 0 ? -1 : 1;
                    using (var arrow = new SolidBrush(buttons.Enabled ? Palette.Text : Palette.MutedText))
                        e.Graphics.FillPolygon(arrow, new[]
                        {
                            new Point(x - 3, y - direction), new Point(x + 3, y - direction), new Point(x, y + 2 * direction)
                        });
                }
        }
    }
}
