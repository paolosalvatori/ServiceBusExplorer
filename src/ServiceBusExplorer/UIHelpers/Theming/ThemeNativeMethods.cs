using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using ServiceBusExplorer.Controls;

namespace ServiceBusExplorer.UIHelpers.Theming
{
    internal static class ThemeNativeMethods
    {
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindowDC(IntPtr window);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr deviceContext);

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
        private static extern int SetWindowTheme(IntPtr window, string applicationName, string classList);

        private static readonly ConditionalWeakTable<Control, InputThemeState> inputThemes =
            new ConditionalWeakTable<Control, InputThemeState>();

        private sealed class InputThemeState
        {
            public IntPtr Handle;
            public bool Dark;
            public bool DarkScrollBars;
        }

        internal static void ApplyInputTheme(Control control, bool newHandle = false)
        {
            if (!control.IsHandleCreated)
                return;
            // UpDownBase.OnPaint requires a native visual-style handle. Disabling
            // its theme causes NumericUpDown to throw while painting its border.
            var input = control is TextBoxBase || control is ComboBox;
            var nativeScrollBars = control is ScrollBar || control is ListBox || control is TreeView || control is ListView ||
                control is FastColoredTextBoxNS.FastColoredTextBox ||
                (control is ScrollableControl container && container.AutoScroll) ||
                (control is TextBox textBox && textBox.Multiline && textBox.ScrollBars != ScrollBars.None) ||
                (control is RichTextBox richTextBox && richTextBox.Multiline && richTextBox.ScrollBars != RichTextBoxScrollBars.None);
            // Also restore a previously themed container when AutoScroll is disabled.
            if (!input && !nativeScrollBars &&
                (!inputThemes.TryGetValue(control, out var previous) || !previous.DarkScrollBars))
                return;
            var state = inputThemes.GetValue(control, _ => new InputThemeState());
            if (newHandle || state.Handle != control.Handle)
            {
                state.Handle = control.Handle;
                state.Dark = false;
                state.DarkScrollBars = false;
            }
            var dark = ThemeManager.IsDark && (input || nativeScrollBars);
            var darkScrollBars = dark && nativeScrollBars;
            if (state.Dark == dark && state.DarkScrollBars == darkScrollBars) return;
            // Preserve native dark scrollbars on editors, AutoScroll containers and
            // standalone scrollbars such as PropertyGrid's internal VScrollBar.
            // Other inputs disable the native hot border; null restores the OS theme.
            var applicationName = darkScrollBars ? "DarkMode_Explorer" : dark ? string.Empty : null;
            var classList = dark && !darkScrollBars ? string.Empty : null;
            var result = SetWindowTheme(control.Handle, applicationName, classList);
            if (result >= 0)
            {
                state.Dark = dark;
                state.DarkScrollBars = darkScrollBars;
            }
            else
                Trace.WriteLine($"Unable to apply input theme (HRESULT 0x{result:X8}).");
        }

        [DllImport("user32.dll")]
        private static extern IntPtr BeginPaint(IntPtr window, out PaintStruct paint);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EndPaint(IntPtr window, ref PaintStruct paint);

        [StructLayout(LayoutKind.Sequential)]
        private struct PaintStruct
        {
            public IntPtr DeviceContext;
            public int Erase;
            public NativeRectangle PaintRectangle;
            public int Restore;
            public int IncrementalUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public byte[] Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRectangle
        {
            public int Left, Top, Right, Bottom;
        }

        internal static void EnableBufferedPainting(Control control)
        {
            if (!control.IsHandleCreated) return;
            if (control is TreeView)
                NativeMethods.SendMessage(control.Handle, 0x112C, 0x0004, 0x0004); // TVS_EX_DOUBLEBUFFER
            else if (control is ListView)
                NativeMethods.SendMessage(control.Handle, 0x1036, 0x10000, 0x10000); // LVS_EX_DOUBLEBUFFER
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RedrawWindow(IntPtr window, IntPtr updateRectangle, IntPtr updateRegion, uint flags);

        public static void ApplyCaption(Form form, bool dark) => ApplyCaption(form, dark, SetCaptionAttribute);

        private static int SetCaptionAttribute(IntPtr window, int attribute, int enabled) =>
            DwmSetWindowAttribute(window, attribute, ref enabled, sizeof(int));

        internal static void ApplyCaption(Form form, bool dark, Func<IntPtr, int, int, int> setAttribute)
        {
            if (!form.IsHandleCreated)
                return;

            var enabled = dark ? 1 : 0;
            var result = setAttribute(form.Handle, 20, enabled);
            // Early Windows 10 dark captions used attribute 19. Probe support rather than
            // relying on OSVersion, which depends on the application's compatibility manifest.
            if (result == unchecked((int)0x80070057))
                result = setAttribute(form.Handle, 19, enabled);
            if (result != 0)
                Trace.WriteLine($"Dark window caption unavailable (HRESULT 0x{result:X8}).");
        }

        public static IDisposable TrackInputBorder(Control control)
        {
            if (HasInputBorder(control))
                return new InputBorderWindow(control);
            return null;
        }

        private static bool HasInputBorder(Control control) => control is TextBoxBase || control is UpDownBase ||
            control is ComboBox || control is ListView || control is ListBox || control is DataGridView ||
            control is DateTimePicker ||
            control is FastColoredTextBoxNS.FastColoredTextBox;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, StringBuilder text, IntPtr length);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, out NativeRectangle rectangle);

        // Windows draws the hint of an empty text box in a system gray that is too faint on a dark background.
        private static void PaintHint(TextBox box, Graphics graphics, Point origin)
        {
            if (!ThemeManager.IsDark || !box.Enabled || box.Multiline || box.Focused || box.TextLength > 0)
                return;
            var hint = new StringBuilder(256);
            if (SendMessage(box.Handle, 0x1502, hint, new IntPtr(hint.Capacity)) == IntPtr.Zero || hint.Length == 0) // EM_GETCUEBANNER
                return;
            SendMessage(box.Handle, 0x00B2, IntPtr.Zero, out var area); // EM_GETRECT
            var client = box.ClientRectangle;
            client.Offset(origin);
            var text = Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom);
            text.Offset(origin);
            using (var background = new SolidBrush(box.BackColor))
            {
                graphics.FillRectangle(background, client);
                TextRenderer.DrawText(graphics, hint.ToString(), box.Font, text, ThemeManager.Palette.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.SingleLine |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }

        // A flat ComboBox always draws its button, and its inner border when disabled, in light system colors.
        private static void PaintComboButton(Graphics graphics, ComboBox combo)
        {
            if (!ThemeManager.IsDark || combo.FlatStyle != FlatStyle.Flat ||
                combo.DropDownStyle == ComboBoxStyle.Simple || combo.RightToLeft == RightToLeft.Yes)
                return;
            var palette = ThemeManager.Palette;
            var size = combo.ClientSize;
            var width = SystemInformation.HorizontalScrollBarArrowWidth;
            var button = new Rectangle(size.Width - width - 1, 1, width, size.Height - 2);
            using (var surface = new Pen(combo.BackColor))
            {
                graphics.DrawRectangle(surface, 1, 1, size.Width - width - 3, size.Height - 3);
                graphics.DrawRectangle(surface, 2, 2, size.Width - width - 5, size.Height - 5);
            }
            using (var background = new SolidBrush(palette.Raised))
                graphics.FillRectangle(background, button);

            var arrow = Math.Max(2, width / 8);
            var center = new Point(button.Left + button.Width / 2, button.Top + button.Height / 2);
            using (var foreground = new SolidBrush(combo.Enabled ? palette.Text : palette.MutedText))
                graphics.FillPolygon(foreground, new[]
                {
                    new Point(center.X - arrow, center.Y - arrow / 2),
                    new Point(center.X + arrow + 1, center.Y - arrow / 2),
                    new Point(center.X, center.Y - arrow / 2 + arrow + 1)
                });
        }

        public static void RefreshInputBorder(Control control)
        {
            if (control.IsHandleCreated && HasInputBorder(control) &&
                !RedrawWindow(control.Handle, IntPtr.Zero, IntPtr.Zero, 0x0405))
                Trace.WriteLine($"Unable to refresh input border (Win32 error {Marshal.GetLastWin32Error()}).");
        }

        private sealed class InputBorderWindow : NativeWindow, IDisposable
        {
            private readonly Control control;
            private HeaderWindow header;

            public InputBorderWindow(Control control)
            {
                this.control = control;
                control.HandleCreated += HandleCreated;
                control.HandleDestroyed += HandleDestroyed;
                if (control.IsHandleCreated)
                    AssignHandle(control.Handle);
            }

            private void HandleCreated(object sender, EventArgs e) => AssignHandle(control.Handle);

            private void HandleDestroyed(object sender, EventArgs e)
            {
                header?.ReleaseHandle();
                header = null;
                ReleaseHandle();
            }

            protected override void WndProc(ref Message m)
            {
                if (m.Msg == 0x000F && control is DateTimePicker && ThemeManager.IsThemed && PaintDatePicker())
                {
                    m.Result = IntPtr.Zero;
                    return;
                }
                base.WndProc(ref m);
                if (m.Msg == 0x000F && header == null && control is ListView details)
                    header = HeaderWindow.Attach(details);
                if (m.Msg == 0x000F && control is ListView painted && NeedsEmptyArea(painted))
                    using (var graphics = Graphics.FromHwnd(Handle))
                        PaintEmptyListArea(painted, graphics, Point.Empty);
                if ((m.Msg == 0x000F || m.Msg == 0x0008) && control is TextBox box) // WM_PAINT, WM_KILLFOCUS
                    using (var graphics = Graphics.FromHwnd(Handle))
                        PaintHint(box, graphics, Point.Empty);
                if (!ThemeManager.IsThemed || control.Width < 4 || control.Height < 4 ||
                    (control is TextBoxBase text && text.BorderStyle == BorderStyle.None) ||
                    (control is ListView list && list.BorderStyle == BorderStyle.None) ||
                    (control is ListBox items && items.BorderStyle == BorderStyle.None) ||
                    (control is DataGridView grid && grid.BorderStyle == BorderStyle.None) ||
                    (control is FastColoredTextBoxNS.FastColoredTextBox editor && editor.BorderStyle == BorderStyle.None))
                    return;

                if (m.Msg == 0x0317 && m.WParam != IntPtr.Zero)
                {
                    using (var graphics = Graphics.FromHdc(m.WParam))
                    {
                        // WM_PRINT draws relative to the window instead of its client area.
                        if (control is TextBox printed)
                            PaintHint(printed, graphics, new Point((printed.Width - printed.ClientSize.Width) / 2,
                                (printed.Height - printed.ClientSize.Height) / 2));
                        if (control is ListView printedList && NeedsEmptyArea(printedList))
                            PaintEmptyListArea(printedList, graphics,
                                new Point((printedList.Width - printedList.ClientSize.Width) / 2,
                                    (printedList.Height - printedList.ClientSize.Height) / 2));
                        PaintBorder(graphics);
                    }
                }
                else if (m.Msg == 0x000F || m.Msg == 0x0085)
                {
                    var context = GetWindowDC(Handle);
                    if (context == IntPtr.Zero)
                    {
                        Trace.WriteLine("Unable to obtain the input border device context.");
                        return;
                    }
                    try
                    {
                        using (var graphics = Graphics.FromHdc(context))
                            PaintBorder(graphics);
                    }
                    finally
                    {
                        ReleaseDC(Handle, context);
                    }
                }
            }

            private void PaintBorder(Graphics graphics)
            {
                if (control is ComboBox combo)
                    PaintComboButton(graphics, combo);
                using (var border = new Pen(ThemeManager.Palette.Border))
                {
                    graphics.DrawRectangle(border, 0, 0, control.Width - 1, control.Height - 1);
                    if (control is ListBox list && list.BorderStyle == BorderStyle.FixedSingle)
                        return;
                    graphics.DrawRectangle(border, 1, 1, control.Width - 3, control.Height - 3);
                }
            }

            // Windows fills a disabled list with the light system color. Its dark style also draws column lines, but
            // only below the last row. Rows and column headers are drawn by the theme.
            private static bool NeedsEmptyArea(ListView list) => list.View == View.Details && list.OwnerDraw &&
                (ThemeManager.IsDark || (ThemeManager.IsThemed && !list.Enabled));

            private static void PaintEmptyListArea(ListView list, Graphics graphics, Point origin)
            {
                using (var surface = new Region(list.ClientRectangle))
                using (var background = new SolidBrush(ThemeManager.Palette.Surface))
                {
                    var headerHandle = SendMessage(list.Handle, 0x101F, null, IntPtr.Zero); // LVM_GETHEADER
                    if (headerHandle != IntPtr.Zero)
                        using (var headerGraphics = Graphics.FromHwnd(headerHandle))
                            surface.Exclude(new Rectangle(0, 0, list.ClientSize.Width,
                                (int)Math.Ceiling(headerGraphics.VisibleClipBounds.Height)));
                    for (var index = list.TopItem?.Index ?? list.Items.Count; index < list.Items.Count; index++)
                    {
                        var row = list.Items[index].Bounds;
                        if (row.Top >= list.ClientSize.Height)
                            break;
                        surface.Exclude(row);
                    }
                    surface.Translate(origin.X, origin.Y);
                    graphics.FillRegion(background, surface);
                }
            }

            // Windows ignores the colors of a date picker. Map its light image to the palette by brightness.
            private bool PaintDatePicker()
            {
                var size = control.ClientSize;
                if (size.Width <= 0 || size.Height <= 0)
                    return false;
                var context = BeginPaint(Handle, out var paint);
                try
                {
                    if (context == IntPtr.Zero)
                        return true;
                    using (var bitmap = new Bitmap(size.Width, size.Height,
                        System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                    using (var buffer = Graphics.FromImage(bitmap))
                    {
                        buffer.Clear(Color.White);
                        var bufferContext = buffer.GetHdc();
                        try
                        {
                            var print = Message.Create(Handle, 0x0318, bufferContext, new IntPtr(0x0C));
                            base.WndProc(ref print); // WM_PRINTCLIENT, PRF_CLIENT | PRF_ERASEBKGND
                        }
                        finally
                        {
                            buffer.ReleaseHdc(bufferContext);
                        }
                        using (var attributes = new System.Drawing.Imaging.ImageAttributes())
                        using (var screen = Graphics.FromHdc(context))
                        {
                            attributes.SetColorMatrix(BrightnessToPalette());
                            screen.DrawImage(bitmap, new Rectangle(Point.Empty, size), 0, 0, size.Width, size.Height,
                                GraphicsUnit.Pixel, attributes);
                            PaintBorder(screen);
                        }
                    }
                }
                finally
                {
                    EndPaint(Handle, ref paint);
                }
                return true;
            }

            private static System.Drawing.Imaging.ColorMatrix BrightnessToPalette()
            {
                var dark = ThemeManager.Palette.Text;
                var light = ThemeManager.Palette.Surface;
                var red = (light.R - dark.R) / 255f;
                var green = (light.G - dark.G) / 255f;
                var blue = (light.B - dark.B) / 255f;
                return new System.Drawing.Imaging.ColorMatrix(new[]
                {
                    new[] { 0.299f * red, 0.299f * green, 0.299f * blue, 0, 0 },
                    new[] { 0.587f * red, 0.587f * green, 0.587f * blue, 0, 0 },
                    new[] { 0.114f * red, 0.114f * green, 0.114f * blue, 0, 0 },
                    new[] { 0f, 0, 0, 1, 0 },
                    new[] { dark.R / 255f, dark.G / 255f, dark.B / 255f, 0, 1 }
                });
            }

            public void Dispose()
            {
                control.HandleCreated -= HandleCreated;
                control.HandleDestroyed -= HandleDestroyed;
                header?.ReleaseHandle();
                ReleaseHandle();
            }
        }

        // Paints the part of a list header that is not covered by a column.
        private sealed class HeaderWindow : NativeWindow
        {
            private readonly ListView list;

            private HeaderWindow(ListView list) => this.list = list;

            public static HeaderWindow Attach(ListView list)
            {
                var handle = SendMessage(list.Handle, 0x101F, null, IntPtr.Zero); // LVM_GETHEADER
                if (handle == IntPtr.Zero)
                    return null;
                var header = new HeaderWindow(list);
                header.AssignHandle(handle);
                RedrawWindow(handle, IntPtr.Zero, IntPtr.Zero, 0x0001); // RDW_INVALIDATE
                return header;
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                var printing = (m.Msg == 0x0317 || m.Msg == 0x0318) && m.WParam != IntPtr.Zero; // WM_PRINT, WM_PRINTCLIENT
                if ((m.Msg != 0x000F && !printing) || !ThemeManager.IsThemed || !list.OwnerDraw)
                    return;
                var right = 0;
                foreach (ColumnHeader column in list.Columns)
                    right += column.Width;
                Rectangle client;
                using (var window = Graphics.FromHwnd(Handle))
                    client = Rectangle.Ceiling(window.VisibleClipBounds);
                using (var graphics = printing ? Graphics.FromHdc(m.WParam) : Graphics.FromHwnd(Handle))
                {
                    if (client.Right <= right)
                        return;
                    using (var background = new SolidBrush(ThemeManager.Palette.Raised))
                    using (var border = new Pen(ThemeManager.Palette.Border))
                    {
                        graphics.FillRectangle(background, right, client.Top, client.Right - right, client.Height);
                        graphics.DrawLine(border, right, client.Bottom - 1, client.Right, client.Bottom - 1);
                    }
                }
            }
        }

        internal sealed class TabWindow : NativeWindow, IDisposable
        {
            private readonly TabControl tabs;

            public TabWindow(TabControl tabs)
            {
                this.tabs = tabs;
                tabs.HandleCreated += HandleCreated;
                tabs.HandleDestroyed += HandleDestroyed;
                if (tabs.IsHandleCreated)
                    AssignHandle(tabs.Handle);
            }

            private void HandleCreated(object sender, EventArgs e) => AssignHandle(tabs.Handle);
            private void HandleDestroyed(object sender, EventArgs e) => ReleaseHandle();

            protected override void WndProc(ref Message m)
            {
                var themed = ThemeManager.IsThemed && tabs.TabCount > 0 &&
                    tabs.Alignment == TabAlignment.Top;
                if (themed && m.Msg == 0x0014) // WM_ERASEBKGND
                {
                    // The complete themed frame is painted below; do not expose a native erase.
                    m.Result = new IntPtr(1);
                    return;
                }
                if (themed && m.Msg == 0x000F && tabs.ClientSize.Width > 0 && tabs.ClientSize.Height > 0)
                {
                    PaintBuffered();
                    m.Result = IntPtr.Zero;
                    return;
                }

                base.WndProc(ref m);
                if (!themed || (m.Msg != 0x0317 && m.Msg != 0x0318) || m.WParam == IntPtr.Zero)
                    return;

                using (var graphics = Graphics.FromHdc(m.WParam))
                    PaintFrame(graphics);
            }

            private void PaintBuffered()
            {
                var context = BeginPaint(Handle, out var paint);
                try
                {
                    if (context == IntPtr.Zero) return;
                    using (var bitmap = new Bitmap(tabs.ClientSize.Width, tabs.ClientSize.Height,
                        System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                    using (var buffer = Graphics.FromImage(bitmap))
                    {
                        var bufferContext = buffer.GetHdc();
                        try
                        {
                            // Print the native tab surface into memory, including owner-drawn tabs.
                            var print = Message.Create(Handle, 0x0318, bufferContext, new IntPtr(0x0C));
                            base.WndProc(ref print); // WM_PRINTCLIENT, PRF_CLIENT | PRF_ERASEBKGND
                        }
                        finally
                        {
                            buffer.ReleaseHdc(bufferContext);
                        }
                        PaintFrame(buffer);
                        using (var screen = Graphics.FromHdc(context))
                        {
                            // Tab pages own their contents; never blit over their child HWNDs.
                            screen.ExcludeClip(tabs.DisplayRectangle);
                            screen.DrawImageUnscaled(bitmap, 0, 0);
                        }
                    }
                }
                finally
                {
                    EndPaint(Handle, ref paint);
                }
            }

            private void PaintFrame(Graphics graphics)
            {
                using (var background = new SolidBrush(ThemeManager.Palette.Background))
                using (var border = new Pen(ThemeManager.Palette.Border))
                {
                    // The tabs can be on several rows.
                    using (var surface = new Region(tabs.ClientRectangle))
                    {
                        surface.Exclude(tabs.DisplayRectangle);
                        for (var index = 0; index < tabs.TabCount; index++)
                            surface.Exclude(tabs.GetTabRect(index));
                        graphics.FillRegion(background, surface);
                    }
                    // Replace the light 3D edge that Windows draws around the tabs that are not selected.
                    using (var edge = new Pen(ThemeManager.Palette.Background, 2)
                        { Alignment = System.Drawing.Drawing2D.PenAlignment.Inset })
                        for (var index = 0; ThemeManager.IsDark && index < tabs.TabCount; index++)
                        {
                            if (index == tabs.SelectedIndex)
                                continue;
                            var tab = tabs.GetTabRect(index);
                            graphics.DrawRectangle(edge, tab);
                            graphics.DrawRectangle(border, tab.X, tab.Y, tab.Width - 1, tab.Height - 1);
                        }
                    var content = tabs.DisplayRectangle;
                    if (!(tabs is BorderlessTabControl))
                        graphics.DrawRectangle(border, content.X - 1, content.Y - 1,
                            content.Width + 1, content.Height + 1);
                }
            }

            public void Dispose()
            {
                tabs.HandleCreated -= HandleCreated;
                tabs.HandleDestroyed -= HandleDestroyed;
                ReleaseHandle();
            }
        }
    }
}
