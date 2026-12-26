using System;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Forms;
using FluentAssertions;
using ServiceBusExplorer.Enums;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.UIHelpers.Theming;
using Xunit;

namespace ServiceBusExplorer.Tests.Forms
{
    // The Dashboard and Explorer tabs must look like the tabs of the entity views, without a visible frame.
    [Collection("Theme UI")]
    public class MainWindowTabsTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        [Theory]
        [InlineData("Light", 0)]
        [InlineData("Light", 1)]
        [InlineData("Dark", 0)]
        [InlineData("Dark", 1)]
        [InlineData("DarkThenLight", 0)]
        [InlineData("DarkThenLight", 1)]
        [InlineData("HighContrast", 0)]
        [InlineData("HighContrast", 1)]
        public void OuterTabs_MatchEntityTabsAndHideTheirFrame(string theme, int selected)
        {
            RunOnSta(theme == "HighContrast", () =>
            {
                using var form = CreateMainWindow();
                var outer = (TabControl)typeof(MainForm).GetField("mainTabControl", Any).GetValue(form);
                var explorer = (Control)typeof(MainForm).GetField("panelMain", Any).GetValue(form);
                using var entity = CreateEntityTabs(selected);
                outer.SelectedIndex = 1;
                explorer.Controls.Add(entity);
                ThemeManager.SetThemeMode(theme.StartsWith("Dark") ? ThemeMode.Dark : ThemeMode.Light);
                form.Show();
                Render(entity).Dispose();
                if (theme == "DarkThenLight")
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                using var expected = Render(entity);
                outer.SelectedIndex = selected;

                using var image = Render(outer);

                for (var index = 0; index < outer.TabCount; index++)
                    TabColor(image, outer, index).Should().Be(TabColor(expected, entity, index));
                outer.SelectedTab.BackColor.ToArgb().Should().Be(form.BackColor.ToArgb());
                FrameColors(image, outer).Should().Equal(form.BackColor.ToArgb());
                form.Hide();
            });
        }

        [Theory]
        [InlineData("Debug Version")]
        [InlineData("New Version 16.14.12 is available")]
        public void VersionText_StaysNextToTheRightEdge(string text)
        {
            RunOnSta(false, () =>
            {
                using var form = CreateMainWindow();
                var link = (LinkLabel)typeof(MainForm).GetField("linkLabelNewVersionAvailable", Any).GetValue(form);
                var gap = form.ClientSize.Width - link.Right;

                typeof(MainForm).GetMethod("SetNewVersionText", Any).Invoke(form, [text]);
                form.Show();

                link.Text.Should().Be(text);
                (form.ClientSize.Width - link.Right).Should().Be(gap).And.BeGreaterThan(0);
                form.Hide();
            });
        }

        [Fact]
        public void NamespaceNode_UsesTheCurrentAzureLogo()
        {
            RunOnSta(false, () =>
            {
                using var form = CreateMainWindow();
                var images = (ImageList)typeof(MainForm).GetField("imageList", Any).GetValue(form);
                using var logo = new Bitmap(images.Images["AzureLogo.ico"]);

                // The light blue right leg of the logo.
                var leg = logo.GetPixel(14, 10);
                leg.G.Should().BeGreaterThan(150);
                leg.B.Should().BeGreaterThan(200);
            });
        }

        // Runs the designer code of the main window only. Its constructor reads the settings and starts the log.
        private static MainForm CreateMainWindow()
        {
            var form = (MainForm)FormatterServices.GetUninitializedObject(typeof(MainForm));
            typeof(ThemedForm).GetConstructor(Any, null, Type.EmptyTypes, null).Invoke(form, null);
            typeof(MainForm).GetMethod("InitializeComponent", Any).Invoke(form, null);
            ((EventHandlerList)typeof(Component).GetProperty("Events", Any).GetValue(form)).Dispose();
            form.ShowInTaskbar = false;
            return form;
        }

        // The same tabs as the queue view.
        private static TabControl CreateEntityTabs(int selected)
        {
            var tabs = new TabControl { Size = new Size(400, 120), DrawMode = TabDrawMode.OwnerDrawFixed };
            foreach (var name in new[] { "Description", "Authorization Rules" })
                tabs.TabPages.Add(new TabPage(name) { BackColor = Color.FromArgb(215, 228, 242) });
            tabs.DrawItem += (sender, e) => UIHelpers.TabControlHelper.DrawTabControlTabs(tabs, e, null);
            tabs.SelectedIndex = selected;
            return tabs;
        }

        private static int TabColor(Bitmap image, TabControl tabs, int index)
        {
            var tab = tabs.GetTabRect(index);
            return image.GetPixel(tab.X + 3, tab.Y + 3).ToArgb();
        }

        private static int[] FrameColors(Bitmap image, TabControl tabs)
        {
            var page = tabs.DisplayRectangle;
            var top = tabs.GetTabRect(0).Bottom;
            return (from y in Enumerable.Range(top, image.Height - top)
                    from x in Enumerable.Range(0, image.Width)
                    where !page.Contains(x, y)
                    select image.GetPixel(x, y).ToArgb()).Distinct().ToArray();
        }

        private static Bitmap Render(Control control)
        {
            Application.DoEvents();
            var image = new Bitmap(control.Width, control.Height);
            control.DrawToBitmap(image, new Rectangle(Point.Empty, control.Size));
            return image;
        }

        private static void RunOnSta(bool highContrast, Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                var originalHighContrast = ThemeManager.HighContrastProvider;
                try
                {
                    ThemeManager.HighContrastProvider = () => highContrast;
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
    }
}
