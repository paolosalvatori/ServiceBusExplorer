using System;
using System.Drawing;
using System.Windows.Forms;
using ServiceBusExplorer.UIHelpers;

namespace ServiceBusExplorer.Controls
{
    /// <summary>
    /// A tab control with the same tabs as the entity views, whose frame has the color of the surface
    /// behind it. Windows has no option to hide the frame around the tab pages, so it is painted over.
    /// </summary>
    public class BorderlessTabControl : TabControl
    {
        private const int WM_PAINT = 0x000F;
        private const int WM_PRINTCLIENT = 0x0318;

        public BorderlessTabControl()
        {
            DrawMode = TabDrawMode.OwnerDrawFixed;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (SelectedIndex >= 0)
                TabControlHelper.DrawTabControlTabs(this, e, null);

            // The dark and high contrast themes draw their tabs from this event.
            base.OnDrawItem(e);
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == WM_PAINT)
            {
                using (var graphics = Graphics.FromHwnd(Handle))
                    HideFrame(graphics);
            }
            else if (m.Msg == WM_PRINTCLIENT && m.WParam != IntPtr.Zero)
            {
                using (var graphics = Graphics.FromHdc(m.WParam))
                    HideFrame(graphics);
            }
        }

        private void HideFrame(Graphics graphics)
        {
            if (TabCount == 0 || Alignment != TabAlignment.Top || Parent == null)
                return;

            var top = GetTabRect(TabCount - 1).Bottom;
            using (var background = new SolidBrush(Parent.BackColor))
            {
                // The page paints its own area.
                graphics.ExcludeClip(DisplayRectangle);
                graphics.FillRectangle(background, 0, top, Width, Math.Max(0, Height - top));
            }
        }
    }
}
