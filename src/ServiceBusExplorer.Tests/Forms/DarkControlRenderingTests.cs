using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using FluentAssertions;
using ServiceBusExplorer.Enums;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.UIHelpers.Theming;
using Xunit;

namespace ServiceBusExplorer.Tests.Forms
{
    // Windows Forms and Windows draw these parts in system colors whatever ForeColor and BackColor say,
    // so the tests check the painted pixels.
    [Collection("Theme UI")]
    public class DarkControlRenderingTests
    {
        private const int EM_SETCUEBANNER = 0x1501;
        private const double ReadableContrast = 4.5;
        private const float LightBrightness = 0.75f;

        // The application turns compatible text rendering off, which test hosts do not.
        public static IEnumerable<object[]> TextControls => new[]
        {
            new object[] { new Func<Control>(() => new Button { Size = new Size(120, 24) }), 4 },
            new object[] { new Func<Control>(() => new Button { Size = new Size(120, 24), FlatStyle = FlatStyle.System }), 4 },
            new object[] { new Func<Control>(() => new CheckBox { Size = new Size(120, 24), UseCompatibleTextRendering = false }), 18 },
            new object[] { new Func<Control>(() => new RadioButton { Size = new Size(120, 24), UseCompatibleTextRendering = false }), 18 },
            new object[] { new Func<Control>(() => new Label { Size = new Size(120, 24), UseCompatibleTextRendering = false }), 0 },
            new object[] { new Func<Control>(() => new LinkLabel { Size = new Size(120, 24), UseCompatibleTextRendering = false }), 0 }
        };

        [Theory]
        [MemberData(nameof(TextControls))]
        public void DisabledText_IsReadableInDarkTheme(Func<Control> create, int textLeft)
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                var control = create();
                control.Text = "Refresh";
                form.Controls.Add(control);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                form.Show();

                control.Enabled = false;

                using var image = Render(control);
                var text = Rectangle.FromLTRB(textLeft, 4, control.Width - 4, control.Height - 4);
                var pixels = Pixels(image, text);
                pixels.Max(pixel => Contrast(pixel, control.BackColor)).Should().BeGreaterThan(ReadableContrast);
                pixels.Should().NotContain(pixel => pixel.GetBrightness() < control.BackColor.GetBrightness() - 0.02f,
                    "the native dark or embossed text must be replaced");
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DisabledText_KeepsNativeRenderingOutsideDarkTheme(bool highContrast)
        {
            RunOnSta(() =>
            {
                ThemeManager.HighContrastProvider = () => highContrast;
                using var form = new ThemedForm();
                var themed = new CheckBox { Text = "Auto-refresh", Size = new Size(120, 24), Enabled = false };
                form.Controls.Add(themed);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                form.Show();
                if (!highContrast)
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                using var plainForm = new Form { BackColor = form.BackColor };
                var plain = new CheckBox { Text = themed.Text, Size = themed.Size, Enabled = false };
                plainForm.Controls.Add(plain);
                plainForm.Show();
                plain.BackColor = themed.BackColor;

                using var actual = Render(themed);
                using var expected = Render(plain);

                var bounds = new Rectangle(Point.Empty, themed.Size);
                Pixels(actual, bounds).Should().Equal(Pixels(expected, bounds));
            });
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ComboBox_HasNoLightPartsInDarkTheme(bool enabled)
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                // Without items there is no text, so every light pixel belongs to the border or the button.
                var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Enabled = enabled };
                form.Controls.Add(combo);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                form.Show();

                using var image = Render(combo);

                var button = Rectangle.FromLTRB(combo.Width - SystemInformation.HorizontalScrollBarArrowWidth, 2,
                    combo.Width - 2, combo.Height - 2);
                image.GetPixel(button.Left + 2, button.Top + 2).ToArgb()
                    .Should().Be(ThemeManager.Palette.Raised.ToArgb());
                Pixels(image, new Rectangle(0, 0, button.Left - 4, combo.Height))
                    .Should().NotContain(pixel => pixel.GetBrightness() > LightBrightness);
                Pixels(image, button).Max(pixel => Contrast(pixel, ThemeManager.Palette.Raised))
                    .Should().BeGreaterThan(ReadableContrast, "the arrow must stay visible");
            });
        }

        [Fact]
        public void EmptyTextBoxHint_IsReadableInDarkTheme()
        {
            RunOnSta(() =>
            {
                // Only the Common Controls v6 text box, which the application uses, has hints.
                using var nativeControls = new CommonControlsActivationScope();
                using var form = new ThemedForm();
                var focused = new Button { Top = 40 };
                var box = new NativeTextBox { NativeClassName = nativeControls.EditClassName, Width = 160 };
                form.Controls.Add(focused);
                form.Controls.Add(box);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                form.Show();
                form.ActiveControl = focused;
                SendMessage(box.Handle, EM_SETCUEBANNER, IntPtr.Zero, "Filter queues/topics...");

                double HintContrast()
                {
                    using var image = Render(box);
                    return Pixels(image, new Rectangle(3, 3, box.Width - 6, box.Height - 6))
                        .Max(pixel => Contrast(pixel, box.BackColor));
                }

                HintContrast().Should().BeGreaterThan(ReadableContrast);
                box.Enabled = false;
                HintContrast().Should().BeLessThan(1.1, "Windows does not show the hint of a disabled text box");
            });
        }

        [Fact]
        public void UnselectedTab_HasNoLightEdgeInDarkTheme()
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                var tabs = new TabControl { Size = new Size(300, 100) };
                tabs.TabPages.Add("Dashboard");
                tabs.TabPages.Add("Explorer");
                form.Controls.Add(tabs);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                form.Show();

                using var image = Render(tabs);

                var tab = tabs.GetTabRect(1);
                for (var inset = 0; inset < 2; inset++)
                {
                    var edge = Rectangle.Inflate(tab, -inset, -inset);
                    Pixels(image, new Rectangle(edge.X, edge.Y, edge.Width, 1))
                        .Concat(Pixels(image, new Rectangle(edge.Right - 1, edge.Y, 1, edge.Height)))
                        .Should().NotContain(pixel => pixel.GetBrightness() > LightBrightness);
                }
            });
        }

        [Fact]
        public void StatusStrip_HasNoLightLineInDarkTheme()
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                var status = new StatusStrip { SizingGrip = false };
                form.Controls.Add(status);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                form.Show();

                using var image = Render(status);

                Pixels(image, new Rectangle(0, 0, status.Width, status.Height))
                    .Should().NotContain(pixel => pixel.GetBrightness() > LightBrightness);
            });
        }

        [Fact]
        public void GridHeaderBorders_UseGridColorInDarkThemeAndAreRestored()
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                var grid = new DataGridView { RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.None };
                form.Controls.Add(grid);
                form.Show();

                ThemeManager.SetThemeMode(ThemeMode.Dark);
                grid.ColumnHeadersBorderStyle.Should().Be(DataGridViewHeaderBorderStyle.Single);
                grid.RowHeadersBorderStyle.Should().Be(DataGridViewHeaderBorderStyle.None);

                ThemeManager.SetThemeMode(ThemeMode.Light);
                grid.ColumnHeadersBorderStyle.Should().Be(DataGridViewHeaderBorderStyle.Raised);
                grid.RowHeadersBorderStyle.Should().Be(DataGridViewHeaderBorderStyle.None);
            });
        }

        private static Bitmap Render(Control control)
        {
            Application.DoEvents();
            var image = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(image, new Rectangle(Point.Empty, control.Size));
            return image;
        }

        private static List<Color> Pixels(Bitmap image, Rectangle area)
        {
            var pixels = new List<Color>(area.Width * area.Height);
            for (var y = area.Top; y < area.Bottom; y++)
                for (var x = area.Left; x < area.Right; x++)
                    pixels.Add(image.GetPixel(x, y));
            return pixels;
        }

        private static double Contrast(Color first, Color second)
        {
            double Luminance(Color color)
            {
                double Linear(byte channel)
                {
                    var value = channel / 255.0;
                    return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
                }
                return 0.2126 * Linear(color.R) + 0.7152 * Linear(color.G) + 0.0722 * Linear(color.B);
            }

            var a = Luminance(first);
            var b = Luminance(second);
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        private static void RunOnSta(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                var originalHighContrast = ThemeManager.HighContrastProvider;
                try
                {
                    ThemeManager.HighContrastProvider = () => false;
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                    action();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    ThemeManager.HighContrastProvider = originalHighContrast;
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null)
                ExceptionDispatchInfo.Capture(failure).Throw();
        }

        private sealed class NativeTextBox : TextBox
        {
            internal string NativeClassName { get; set; }

            protected override CreateParams CreateParams
            {
                get
                {
                    var parameters = base.CreateParams;
                    if (NativeClassName != null)
                        parameters.ClassName = NativeClassName;
                    return parameters;
                }
            }
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, string text);
    }
}
