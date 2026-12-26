using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows.Forms;
using FluentAssertions;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Enums;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.UIHelpers;
using ServiceBusExplorer.UIHelpers.Theming;
using Xunit;

namespace ServiceBusExplorer.Tests.Forms
{
    [Collection("Theme UI")]
    public class HouseStyleTests
    {
        private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public |
            BindingFlags.NonPublic;

        [Theory]
        [InlineData(ThemeMode.Light)]
        [InlineData(ThemeMode.Dark)]
        public void EveryForm_PaintsItsGroupBoxesLikeTheSurfaceBehindThem(ThemeMode mode)
        {
            RunOnSta(() =>
            {
                var contrast = typeof(ThemeManager).GetProperty("HighContrastProvider", Any);
                var previousContrast = contrast.GetValue(null);
                var previousMode = ThemeManager.Mode;
                try
                {
                    contrast.SetValue(null, (Func<bool>)(() => false));
                    ThemeManager.SetThemeMode(mode);

                    var differences = new List<string>();
                    var checkedForms = new HashSet<string>();
                    foreach (var type in typeof(ThemedForm).Assembly.GetTypes()
                        .Where(type => type.IsSubclassOf(typeof(ThemedForm)) && HasField(type, typeof(Grouper))))
                    {
                        using var form = CreateDesignedForm(type);
                        ThemeManager.Apply(form);
                        foreach (var group in Descendants(form).OfType<Grouper>())
                        {
                            checkedForms.Add(type.Name);
                            var behind = ColorBehind(group);
                            if (group.BackgroundColor.ToArgb() != behind.ToArgb())
                                differences.Add($"{type.Name}.{group.Name}: {group.BackgroundColor} on {behind}");
                        }
                    }

                    checkedForms.Should().Contain(new[]
                    {
                        nameof(EventGridConnectForm), nameof(CreateEventGridTopicForm),
                        nameof(CreateEventGridSubscriptionForm), nameof(PublishEventForm), nameof(ReceiveEventForm)
                    });
                    differences.Should().BeEmpty();
                }
                finally
                {
                    ThemeManager.SetThemeMode(previousMode);
                    contrast.SetValue(null, previousContrast);
                }
            });
        }

        [Fact]
        public void EveryDialogButton_UsesTheHouseStyleInTheLightTheme()
        {
            RunOnSta(() =>
            {
                var differences = new List<string>();
                var types = typeof(ThemedForm).Assembly.GetTypes().Where(type => HasField(type, typeof(Button)) &&
                    type.GetMethod("InitializeComponent", Any) != null &&
                    type.IsSubclassOf(typeof(ThemedForm))).ToList();
                types.Should().Contain(new[] { typeof(ChangeQueueStatusForm), typeof(CreateEventGridSubscriptionForm) });
                foreach (var type in types)
                {
                    using var form = CreateDesignedForm(type);
                    // The small cross inside the search box is not a dialog button.
                    differences.AddRange(Descendants(form).OfType<Button>()
                        .Where(button => button.Name != "clearFilterButton" &&
                            (button.FlatStyle != FlatStyle.Flat ||
                             button.BackColor.ToArgb() != HouseStyle.Background.ToArgb() ||
                             button.FlatAppearance.BorderColor.ToArgb() != HouseStyle.Accent.ToArgb()))
                        .Select(button => $"{type.Name}.{button.Name}"));
                }

                differences.Should().BeEmpty();
            });
        }

        [Fact]
        public void NewForm_StartsWithTheHouseBackground() => RunOnSta(() =>
        {
            using var form = new ThemedForm();
            form.BackColor.Should().Be(HouseStyle.Background);
        });

        [Fact]
        public void HostedViews_HaveTheHouseBackgroundBehindThem() => RunOnSta(() =>
        {
            var previousMode = ThemeManager.Mode;
            var previousContrast = ThemeManager.HighContrastProvider;
            try
            {
                ThemeManager.HighContrastProvider = () => false;
                ThemeManager.SetThemeMode(ThemeMode.Light);
                using var host = new Panel();
                ThemeManager.SetHostedBackground(host);
                host.BackColor.Should().Be(HouseStyle.Background);
            }
            finally
            {
                ThemeManager.SetThemeMode(previousMode);
                ThemeManager.HighContrastProvider = previousContrast;
            }
        });

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void DarkList_HasNoColumnLinesBelowTheLastRow(bool enabled) => RunOnSta(() =>
        {
            var previousMode = ThemeManager.Mode;
            var previousContrast = ThemeManager.HighContrastProvider;
            try
            {
                ThemeManager.HighContrastProvider = () => false;
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                using var form = new ThemedForm { ShowInTaskbar = false, ClientSize = new Size(300, 200) };
                var list = new ListView
                {
                    View = View.Details, Enabled = enabled, OwnerDraw = true, Bounds = new Rectangle(10, 10, 250, 150)
                };
                list.Columns.Add("Name", 100);
                list.Columns.Add("Value", 80);
                list.Items.Add(new ListViewItem(new[] { "Status", "Active" }));
                form.Controls.Add(list);
                form.Show();
                Application.DoEvents();

                using var bitmap = new Bitmap(list.Width, list.Height);
                list.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                var colors = new HashSet<int>();
                for (var x = 4; x < bitmap.Width - 4; x++)
                    for (var y = list.Items[0].Bounds.Bottom + 6; y < bitmap.Height - 4; y++)
                        colors.Add(bitmap.GetPixel(x, y).ToArgb());
                colors.Should().Equal(ThemePalette.Dark.Surface.ToArgb());
            }
            finally
            {
                ThemeManager.SetThemeMode(previousMode);
                ThemeManager.HighContrastProvider = previousContrast;
            }
        });

        [Theory]
        [InlineData(typeof(GroupBox))]
        [InlineData(typeof(CheckedListBox))]
        [InlineData(typeof(NumericUpDown))]
        [InlineData(typeof(TabControl))]
        [InlineData(typeof(ListView))]
        public void DarkTheme_LeavesNoLightEdges(Type type)
        {
            RunOnSta(() =>
            {
                var previousMode = ThemeManager.Mode;
                var previousContrast = ThemeManager.HighContrastProvider;
                try
                {
                    ThemeManager.HighContrastProvider = () => false;
                    ThemeManager.SetThemeMode(ThemeMode.Dark);
                    using var form = new ThemedForm { ShowInTaskbar = false, ClientSize = new Size(300, 200) };
                    var control = (Control)Activator.CreateInstance(type);
                    control.Bounds = new Rectangle(20, 20, 200, 100);
                    if (control is TabControl tabs)
                    {
                        // Enough tabs for a second row.
                        tabs.Multiline = true;
                        tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
                        for (var index = 0; index < 8; index++)
                            tabs.TabPages.Add(string.Empty);
                    }
                    if (control is ListView list)
                    {
                        list.View = View.Details;
                        list.Enabled = false;
                        list.Columns.Add(string.Empty, 50);
                    }
                    if (control is UpDownBase number)
                        number.Text = string.Empty;
                    // The focus rectangle is light by design.
                    control.TabStop = false;
                    form.Controls.Add(new Button { Bounds = new Rectangle(20, 150, 75, 24) });
                    form.Controls.Add(control);
                    form.Show();
                    Application.DoEvents();

                    using var bitmap = new Bitmap(control.Width, control.Height);
                    control.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                    var light = 0;
                    for (var x = 0; x < bitmap.Width; x++)
                        for (var y = 0; y < bitmap.Height; y++)
                        {
                            // White or light gray, not the blue accent line below the selected tab.
                            var pixel = bitmap.GetPixel(x, y);
                            if (Math.Min(pixel.R, Math.Min(pixel.G, pixel.B)) > 170)
                                light++;
                        }

                    // Only the two small arrows of a number box may be light.
                    light.Should().BeLessThan(control is UpDownBase ? 40 : 1);
                }
                finally
                {
                    ThemeManager.SetThemeMode(previousMode);
                    ThemeManager.HighContrastProvider = previousContrast;
                }
            });
        }

        private static bool HasField(Type type, Type fieldType) =>
            type.GetFields(Any).Any(field => field.FieldType == fieldType);

        // Builds only the designed layout, so that no form needs a connection.
        private static Form CreateDesignedForm(Type type)
        {
            var form = (Form)FormatterServices.GetUninitializedObject(type);
            typeof(ThemedForm).GetConstructor(Any & ~BindingFlags.Static, null, Type.EmptyTypes, null).Invoke(form, null);
            type.GetMethod("InitializeComponent", Any)?.Invoke(form, null);
            return form;
        }

        private static IEnumerable<Control> Descendants(Control parent) =>
            parent.Controls.Cast<Control>().SelectMany(child => new[] { child }.Concat(Descendants(child)));

        private static Color ColorBehind(Control control)
        {
            for (var parent = control.Parent; parent != null; parent = parent.Parent)
            {
                var color = parent is Grouper group ? group.BackgroundColor : parent.BackColor;
                if (color.A == 255)
                    return color;
            }

            return SystemColors.Control;
        }

        private static void RunOnSta(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try { action(); }
                catch (Exception exception) { failure = exception; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null)
                ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
