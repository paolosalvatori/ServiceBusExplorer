using FastColoredTextBoxNS;
using FluentAssertions;
using Microsoft.ServiceBus.Messaging;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Enums;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using ServiceBusExplorer.UIHelpers;
using ServiceBusExplorer.UIHelpers.Theming;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;
using Xunit;
using TextStyle = FastColoredTextBoxNS.TextStyle;

namespace ServiceBusExplorer.Tests.Forms
{
    [CollectionDefinition("Theme UI", DisableParallelization = true)]
    public class ThemeUiCollection { }

    [Collection("Theme UI")]
    public class ThemeManagerTests
    {
        [Fact]
        public void Toggle_RestoresOriginalAndInheritedColorsAcrossRepeatedCycles()
        {
            RunOnSta(() =>
            {
                using var panel = new Panel();
                using var form = new ThemedForm();
                form.BackColor = Color.Beige;
                form.ForeColor = Color.Navy;
                using var label = new Label();
                label.Text = "Inherited";
                using var button = new Button();
                button.BackColor = Color.LightBlue;
                button.FlatStyle = FlatStyle.System;

                panel.Controls.Add(label);
                form.Controls.Add(panel);
                form.Controls.Add(button);
                var labelBack = label.BackColor;
                var labelFore = label.ForeColor;
                var visualStyle = button.UseVisualStyleBackColor;
                ThemeManager.Register(form);
                for (var i = 0; i < 3; i++)
                {
                    ThemeManager.SetThemeMode(ThemeMode.Dark);
                    form.BackColor.Should().Be(ThemeManager.Palette.Background);
                    button.FlatStyle.Should().Be(FlatStyle.Flat);
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                    form.BackColor.Should().Be(Color.Beige);
                    label.BackColor.Should().Be(labelBack);
                    label.ForeColor.Should().Be(labelFore);
                    button.BackColor.Should().Be(Color.LightBlue);
                    button.FlatStyle.Should().Be(FlatStyle.System);
                    button.UseVisualStyleBackColor.Should().Be(visualStyle);
                }
                form.BackColor = Color.Pink;
                label.BackColor.Should().Be(Color.Pink);
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void VersionChecker_HidesBackgroundImageAndRestoresLightAppearance(bool initiallyDark)
        {
            RunOnSta(() =>
            {
                using (var form = new NewVersionAvailableForm())
                {
                    var backgroundImage = form.BackgroundImage;
                    var backColor = form.BackColor;
                    var originalColors = form.Controls.Cast<Control>().ToDictionary(
                        control => control, control => new { control.BackColor, control.ForeColor });
                    var link = form.Controls.OfType<LinkLabel>().Single();
                    var linkColor = link.LinkColor;
                    backgroundImage.Should().NotBeNull();
                    ThemeManager.SetThemeMode(initiallyDark ? ThemeMode.Dark : ThemeMode.Light);
                    ThemeManager.Register(form);

                    for (var i = 0; i < 3; i++)
                    {
                        ThemeManager.SetThemeMode(ThemeMode.Dark);
                        form.BackgroundImage.Should().BeNull();
                        form.BackColor.Should().Be(ThemeManager.Palette.Background);
                        foreach (Control control in form.Controls)
                        {
                            control.BackColor.Should().Be(ThemeManager.Palette.Background);
                            Contrast(control.ForeColor, control.BackColor).Should().BeGreaterThanOrEqualTo(4.5);
                        }
                        Contrast(link.LinkColor, link.BackColor).Should().BeGreaterThanOrEqualTo(4.5);
                        using (var image = new Bitmap(form.Width, form.Height))
                        {
                            form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
                            image.GetPixel(form.Width - 24, form.Height - 24).ToArgb()
                                .Should().Be(ThemeManager.Palette.Background.ToArgb());
                        }

                        ThemeManager.SetThemeMode(ThemeMode.Light);
                        form.BackgroundImage.Should().BeSameAs(backgroundImage);
                        form.BackgroundImageLayout.Should().Be(ImageLayout.Stretch);
                        form.BackColor.Should().Be(backColor);
                        foreach (var original in originalColors)
                        {
                            original.Key.BackColor.Should().Be(original.Value.BackColor);
                            original.Key.ForeColor.Should().Be(original.Value.ForeColor);
                        }
                        link.LinkColor.Should().Be(linkColor);
                    }
                }
            });
        }

        [Fact]
        public void FormBackgroundImages_AreHiddenWithoutHidingPictureBoxImages()
        {
            RunOnSta(() =>
            {
                using var image = new Bitmap(20, 20);
                image.Tag = null;
                using var form = new ThemedForm();
                form.BackgroundImage = image;
                using var picture = new PictureBox();
                picture.BackgroundImage = image;
                picture.Image = image;
                form.Controls.Add(picture);
                ThemeManager.Register(form);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                form.BackgroundImage.Should().BeNull();
                picture.BackgroundImage.Should().BeSameAs(image);
                picture.Image.Should().BeSameAs(image);
                ThemeManager.SetThemeMode(ThemeMode.Light);
                form.BackgroundImage.Should().BeSameAs(image);
            });
        }

        [Fact]
        public void DynamicControls_UseThemeAndRestoreTheirOwnOriginalColors()
        {
            RunOnSta(() =>
            {
                using (var form = new ThemedForm())
                {
                    form.Show();
                    ThemeManager.SetThemeMode(ThemeMode.Dark);
                    var panel = new Panel { BackColor = Color.LightBlue };
                    var text = new TextBox { BackColor = Color.White };
                    panel.Controls.Add(text);
                    form.Controls.Add(panel);
                    text.BackColor.Should().Be(ThemeManager.Palette.Surface,
                        "a new control must already be themed when ControlAdded returns");
                    panel.BackColor.Should().Be(ThemeManager.Palette.Background);
                    Application.DoEvents();
                    text.BackColor.Should().Be(ThemeManager.Palette.Surface);
                    panel.BackColor.Should().Be(ThemeManager.Palette.Background);
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                    panel.BackColor.Should().Be(Color.LightBlue);
                    text.BackColor.Should().Be(Color.White);
                    form.Close();
                }
            });
        }

        [Fact]
        public void EmptyMainPanelBackground_FollowsThemeAndPreservesLightAppearance()
        {
            RunOnSta(() =>
            {
                var originalMode = ThemeManager.Mode;
                try
                {
                    using var panel = new Panel();
                    panel.BackColor = Color.White;
                    ThemeManager.SetThemeMode(ThemeMode.Dark);
                    MainForm.SetEmptyMainPanelBackground(panel);
                    panel.BackColor.Should().Be(ThemeManager.Palette.Background);

                    ThemeManager.SetThemeMode(ThemeMode.Light);
                    MainForm.SetEmptyMainPanelBackground(panel);
                    panel.BackColor.Should().Be(ThemeManager.IsThemed
                        ? ThemeManager.Palette.Background
                        : HouseStyle.Background);
                }
                finally
                {
                    ThemeManager.SetThemeMode(originalMode);
                }
            });
        }

        [Fact]
        public void ReplaceHostedContent_AppliesDarkThemeAndKeepsContentVisibleBeforeDrawingResumes()
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                form.Size = new Size(400, 300);
                using var host = new Panel();
                host.Dock = DockStyle.Fill;
                form.Controls.Add(host);
                form.Show();
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                var painted = false;
                host.Paint += (_, _) =>
                {
                    painted = true;
                    host.BackColor.Should().Be(ThemeManager.Palette.Background);
                    var child = host.Controls.Cast<Control>().Single();
                    child.BackColor.Should().Be(ThemeManager.Palette.Background);
                    child.Bounds.Should().Be(new Rectangle(12, 18, 240, 160));
                };

                var content = ThemeManager.ReplaceHostedContent(
                    host,
                    () => new Panel { Size = new Size(240, 160), Visible = true },
                    control => control.Location = new Point(12, 18));

                painted.Should().BeFalse("replacing content must not synchronously paint intermediate layout or theme state");
                Application.DoEvents();
                painted.Should().BeTrue();
                host.BackColor.Should().Be(ThemeManager.Palette.Background);
                content.BackColor.Should().Be(ThemeManager.Palette.Background);
                content.Visible.Should().BeTrue();
                content.Bounds.Should().Be(new Rectangle(12, 18, 240, 160));
                host.Controls.Cast<Control>().Should().ContainSingle().Which.Should().BeSameAs(content);

                form.Close();
            });
        }

        [Theory]
        [InlineData(1200, 700, 1196, 674)]
        [InlineData(400, 200, 816, 345)]
        public void ReplaceHostedContent_SizesExplicitViewsBeforeAttachment(
            int hostWidth, int hostHeight, int viewWidth, int viewHeight)
        {
            RunOnSta(() =>
            {
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                using var form = new ThemedForm { ClientSize = new Size(1300, 800) };
                using var host = new HeaderPanel { Size = new Size(hostWidth, hostHeight) };
                form.Controls.Add(host);
                form.Show();
                var main = (MainForm)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(MainForm));
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(MainForm).GetField("panelMain", flags).SetValue(main, host);
                var sizeControl = typeof(MainForm).GetMethod("SetControlSize", flags);
                // The resize path still does nothing when neither a view nor hosted content exists.
                sizeControl.Invoke(main, new object[] { null });
                var attached = false;
                var expected = new Size(viewWidth, viewHeight);
                host.ControlAdded += (_, e) =>
                {
                    attached = true;
                    e.Control.Size.Should().Be(expected, "the first displayed frame must have its final size");
                };
                var content = ThemeManager.ReplaceHostedContent(host,
                    () => new UserControl { Size = new Size(100, 100) }, view =>
                    {
                        host.Controls.Count.Should().Be(0);
                        sizeControl.Invoke(main, new object[] { view });
                        view.Size.Should().Be(expected);
                    });
                attached.Should().BeTrue();
                content.Size.Should().Be(expected);
                // Retain the existing resize path for the already attached view.
                sizeControl.Invoke(main, new object[] { null });
                content.Size.Should().Be(expected);
                form.Close();
            });
        }

        [Theory]
        [InlineData(ThemeMode.Light)]
        [InlineData(ThemeMode.Dark)]
        public void ReplaceHostedContent_PreservesAnchoredTabsDuringInitialSizingAndRepeatedResizes(ThemeMode mode)
        {
            RunOnSta(() =>
            {
                var originalContrast = ThemeManager.HighContrastProvider;
                try
                {
                    ThemeManager.HighContrastProvider = () => false;
                    ThemeManager.SetThemeMode(mode);
                    using var form = new ThemedForm { ClientSize = new Size(1450, 850) };
                    using var host = new HeaderPanel { Size = new Size(850, 550), AutoScroll = true };
                    form.Controls.Add(host);
                    form.Show();
                    TabControl tabs = null;
                    var content = ThemeManager.ReplaceHostedContent(host, () =>
                    {
                        var view = new UserControl { Size = new Size(1008, 544) };
                        tabs = new TabControl
                        {
                            Bounds = new Rectangle(16, 16, 976, 480),
                            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
                        };
                        tabs.TabPages.Add("Description");
                        tabs.TabPages.Add("Authorization Rules");
                        view.Controls.Add(tabs);
                        return view;
                    }, view => view.Size = new Size(846, 524));
                    tabs.Bounds.Should().Be(new Rectangle(16, 16, 814, 460), "initial sizing must preserve the designer's anchor margins");
                    foreach (var size in new[] { new Size(1400, 800), new Size(816, 345), new Size(1200, 700) })
                    {
                        content.Size = size;
                        tabs.Bounds.Should().Be(new Rectangle(16, 16, size.Width - 32, size.Height - 64),
                            "the tab view must grow and shrink with its parent");
                    }
                    form.Close();
                }
                finally { ThemeManager.HighContrastProvider = originalContrast; }
            });
        }

        [Fact]
        public void ReplaceHostedContent_PublishesThemedContentAfterConfiguration()
        {
            RunOnSta(() =>
            {
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                using var form = new ThemedForm();
                using var host = new Panel { Dock = DockStyle.Fill };
                form.Controls.Add(host);
                form.Show();
                var added = false;
                host.ControlAdded += (_, e) =>
                {
                    added = true;
                    e.Control.BackColor.Should().Be(ThemeManager.Palette.Background);
                    e.Control.Bounds.Should().Be(new Rectangle(12, 18, 240, 160));
                    e.Control.Controls[0].BackColor.Should().Be(ThemeManager.Palette.Surface);
                };
                ThemeManager.ReplaceHostedContent(host,
                    () =>
                    {
                        var view = new Panel { BackColor = Color.White };
                        view.Controls.Add(new TextBox { BackColor = Color.White });
                        return view;
                    },
                    view => view.Bounds = new Rectangle(12, 18, 240, 160));
                added.Should().BeTrue();
                form.Close();
            });
        }

        [Fact]
        public void ReplaceHostedContent_DoesNotExposeLightColorsFromLoadHandler()
        {
            RunOnSta(() =>
            {
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                using var form = new ThemedForm { Size = new Size(400, 300) };
                using var host = new Panel { Dock = DockStyle.Fill };
                form.Controls.Add(host);
                form.Show();
                var view = ThemeManager.ReplaceHostedContent(host,
                    () => new LightResetView(), control => control.Dock = DockStyle.Fill);
                view.Loaded.Should().BeTrue();
                Application.DoEvents();
                view.LightPainted.Should().BeFalse("even a synchronous Refresh during Load must not expose designer colors");
                view.Probe.BackColor.Should().Be(ThemeManager.Palette.Background);
                form.Close();
            });
        }

        private sealed class LightResetView : UserControl
        {
            public Panel Probe { get; } = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            public bool Loaded { get; private set; }
            public bool LightPainted { get; private set; }
            public LightResetView()
            {
                Controls.Add(Probe);
                Probe.Paint += (_, e) =>
                {
                    if (e.ClipRectangle.Width > 0 && e.ClipRectangle.Height > 0 && Probe.BackColor == Color.White)
                        LightPainted = true;
                };
            }
            protected override void OnLoad(EventArgs e)
            {
                base.OnLoad(e);
                Loaded = true;
                Probe.BackColor = Color.White;
                Probe.Refresh();
            }
        }

        [Fact]
        public void ReplaceHostedContent_QueueView_KeepsActionButtonsThemedAndVisibleAfterInitialization()
        {
            RunOnSta(() =>
            {
                var helper = new ServiceBusHelper((_, _) => { })
                {
                    NamespaceUri = new Uri("sb://localhost/")
                };
                typeof(ServiceBusHelper).GetProperty(nameof(ServiceBusHelper.ConnectionString),
                    BindingFlags.Public | BindingFlags.Instance)
                    ?.SetValue(helper,
                    "Endpoint=sb://localhost/;SharedAccessKeyName=test;SharedAccessKey=dGVzdA==;EntityPath=queue-a");
                var queue = new QueueDescription("queue-a");

                using var form = new ThemedForm();
                form.Size = new Size(1200, 800);
                using var host = new Panel();
                host.Dock = DockStyle.Fill;
                form.Controls.Add(host);
                form.Show();
                ThemeManager.SetThemeMode(ThemeMode.Dark);

                var content = ThemeManager.ReplaceHostedContent(
                    host,
                    () => new HandleQueueControl((_, _) => { }, helper, queue, queue.Path, false),
                    control =>
                    {
                        control.Location = new Point(1, 25);
                        control.Size = new Size(host.Width - 4, host.Height - 26);
                    });

                foreach (var processEvents in new[] { false, true })
                {
                    if (processEvents)
                        Application.DoEvents();
                    content.Visible.Should().BeTrue();
                    content.BackColor.Should().Be(ThemeManager.Palette.Background);
                    foreach (var name in new[] { "btnRefresh", "btnChangeStatus", "btnMessages",
                                 "btnDeadletter", "btnCancelUpdate", "btnCreateDelete" })
                    {
                        var button = content.Controls.Find(name, true).Single().Should().BeOfType<Button>().Which;
                        button.Visible.Should().BeTrue("{0} must remain visible after queue initialization", name);
                        button.Parent.ClientRectangle.Contains(button.Bounds).Should().BeTrue();
                        button.BackColor.Should().Be(ThemeManager.Palette.Raised);
                        button.ForeColor.Should().Be(ThemeManager.Palette.Text);
                    }
                }
                form.Close();
            });
        }

        [Fact]
        public void ReplaceHostedContent_DisposesAllPreviousControlsAndTheirChildren()
        {
            RunOnSta(() =>
            {
                using var host = new Panel();
                using var first = new UserControl();
                using var second = new UserControl();
                using var other = new Panel();
                using var label = new Label();
                using var button = new Button();
                using var nested = new Button();
                other.Controls.Add(nested);
                var previous = new Control[] { first, second, other, label, button, nested };
                host.Controls.AddRange([first, second, other, label, button]);
                ThemeManager.Register(host);
                foreach (var child in previous)
                    _ = child.Handle;

                var content = ThemeManager.ReplaceHostedContent(host, () => new UserControl(), null);

                foreach (var child in previous)
                {
                    child.IsDisposed.Should().BeTrue("{0} belonged to the replaced host", child.GetType().Name);
                    child.IsHandleCreated.Should().BeFalse();
                    child.Parent.Should().BeNull();
                }
                host.Controls.Cast<Control>().Should().ContainSingle().Which.Should().BeSameAs(content);
            });
        }

        [Fact]
        public void ReplaceHostedContent_InLightMode_UsesHouseBackgroundAndPreservesContentColors()
        {
            RunOnSta(() =>
            {
                using var host = new Panel();
                ThemeManager.Register(host);
                var content = ThemeManager.ReplaceHostedContent(
                    host, () => new Panel { BackColor = Color.LightBlue }, null);

                host.BackColor.Should().Be(ThemeManager.IsThemed
                    ? ThemeManager.Palette.Background
                    : HouseStyle.Background);
                content.BackColor.Should().Be(ThemeManager.IsThemed
                    ? ThemeManager.Palette.Background
                    : Color.LightBlue);
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReplaceHostedContent_WhenCallbackThrows_PropagatesExceptionAndResumesDrawing(bool configureThrows)
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                form.Size = new Size(400, 300);
                using var host = new Panel();
                host.Dock = DockStyle.Fill;
                form.Controls.Add(host);
                form.Show();
                var expected = new InvalidOperationException("Hosted view initialization failed.");
                using var previous = new Button();
                host.Controls.Add(previous);
                _ = previous.Handle;
                Panel content = null;

                Action replace = () => ThemeManager.ReplaceHostedContent(
                    host,
                    () =>
                    {
                        if (!configureThrows)
                            throw expected;
                        content = new Panel();
                        return content;
                    },
                    _ => throw expected);

                replace.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(expected);
                previous.IsDisposed.Should().BeTrue();
                previous.IsHandleCreated.Should().BeFalse();
                host.Visible.Should().BeTrue();
                if (configureThrows)
                {
                    content.IsDisposed.Should().BeTrue();
                    content.Parent.Should().BeNull("a view that fails configuration must never be shown");
                }
                host.Controls.Count.Should().Be(0);
                form.Close();
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ReplaceHostedContent_WhenLayoutHandlerThrows_ResumesContentAndHost(bool hostThrows)
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm { ClientSize = new Size(400, 300) };
                using var host = new LayoutCleanupPanel { Dock = DockStyle.Fill };
                form.Controls.Add(host);
                form.Show();
                host.RedrawMessages.Clear();
                var expected = new InvalidOperationException("Hosted view layout failed.");
                var throwLayout = false;
                var hostLayouts = 0;
                var contentLayouts = 0;
                LayoutCleanupPanel content = null;
                host.Layout += (_, __) =>
                {
                    ++hostLayouts;
                    if (throwLayout && hostThrows) throw expected;
                };
                Action replace = () => ThemeManager.ReplaceHostedContent(host,
                    () =>
                    {
                        content = new LayoutCleanupPanel();
                        content.Layout += (_, __) =>
                        {
                            ++contentLayouts;
                            if (throwLayout && !hostThrows) throw expected;
                        };
                        return content;
                    }, view =>
                    {
                        _ = view.Handle;
                        view.Size = new Size(200, 100);
                        view.Controls.Add(new Button { Dock = DockStyle.Fill });
                        host.Padding = new Padding(3);
                        throwLayout = true;
                    });

                replace.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(expected);
                throwLayout = false;
                host.RedrawMessages.Should().Equal(false, true);
                content.RedrawMessages.Should().Equal(false, true);
                host.Visible.Should().BeTrue();
                content.Visible.Should().BeTrue();
                var previousHostLayouts = hostLayouts;
                var previousContentLayouts = contentLayouts;
                host.PerformLayout();
                content.PerformLayout();
                hostLayouts.Should().BeGreaterThan(previousHostLayouts, "the host must no longer have layout suspended");
                contentLayouts.Should().BeGreaterThan(previousContentLayouts, "the content must no longer have layout suspended");
                form.Close();
            });
        }

        private sealed class LayoutCleanupPanel : Panel
        {
            public System.Collections.Generic.List<bool> RedrawMessages { get; } = new System.Collections.Generic.List<bool>();
            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0xB) RedrawMessages.Add(message.WParam != IntPtr.Zero);
                base.WndProc(ref message);
            }
        }

        [Fact]
        public void ReplaceHostedContent_WhenFactoryReturnsNull_ThrowsAndResumesHostDrawing()
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                form.Size = new Size(400, 300);
                using var host = new Panel();
                host.Dock = DockStyle.Fill;
                form.Controls.Add(host);
                form.Show();

                Action replace = () => ThemeManager.ReplaceHostedContent<Panel>(host, () => null, null);

                replace.Should().Throw<InvalidOperationException>()
                    .WithMessage("The hosted content factory returned null.");
                host.Visible.Should().BeTrue();
                form.Close();
            });
        }

        [Fact]
        public void ReplaceHostedContent_RejectsNullHostAndFactoryBeforeChangingContent()
        {
            RunOnSta(() =>
            {
                Action nullHost = () => ThemeManager.ReplaceHostedContent(null, () => new Panel(), null);
                nullHost.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("host");

                using var host = new Panel();
                using var original = new UserControl();
                host.Controls.Add(original);
                Action nullFactory = () => ThemeManager.ReplaceHostedContent<Panel>(host, null, null);

                nullFactory.Should().Throw<ArgumentNullException>().Which.ParamName.Should().Be("createContent");
                original.IsDisposed.Should().BeFalse();
                original.Parent.Should().BeSameAs(host);
            });
        }

        [Fact]
        public void OpenWindows_AndLaterModalWindows_ReceiveTheme()
        {
            RunOnSta(() =>
            {
                using var first = new ThemedForm();
                using var second = new ThemedForm();
                first.Show();
                second.Show();
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                first.BackColor.Should().Be(ThemeManager.Palette.Background);
                second.BackColor.Should().Be(ThemeManager.Palette.Background);
                using (var modal = new ThemedForm())
                {
                    modal.Shown += (_, _) =>
                    {
                        modal.BackColor.Should().Be(ThemeManager.Palette.Background);
                        modal.Close();
                    };
                    modal.ShowDialog(first);
                }

                first.Close();
                second.Close();
            });
        }

        [Fact]
        public void Grids_RestoreOriginalStylesWithoutChangingFontsOrFormatting()
        {
            RunOnSta(() =>
            {
                using var grid = new DataGridView();
                grid.Columns.Add("Count", "Count");
                grid.Columns[0].DefaultCellStyle.Format = "N0";
                grid.DefaultCellStyle.BackColor = Color.Bisque;
                grid.AlternatingRowsDefaultCellStyle.BackColor = Color.Lavender;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.Navy;
                var defaultSelection = grid.DefaultCellStyle.SelectionBackColor;
                var headersVisual = grid.EnableHeadersVisualStyles;
                ThemeManager.Register(grid);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                grid.DefaultCellStyle.BackColor.Should().Be(ThemeManager.Palette.Surface);
                grid.ColumnHeadersDefaultCellStyle.ForeColor.Should().Be(ThemeManager.Palette.Text);
                grid.EnableHeadersVisualStyles.Should().BeFalse();
                grid.Columns.Add("New", "New");
                grid.Columns[1].DefaultCellStyle.ForeColor.Should().Be(ThemeManager.Palette.Text);
                ThemeManager.SetThemeMode(ThemeMode.Light);
                grid.DefaultCellStyle.BackColor.Should().Be(Color.Bisque);
                grid.AlternatingRowsDefaultCellStyle.BackColor.Should().Be(Color.Lavender);
                grid.ColumnHeadersDefaultCellStyle.ForeColor.Should().Be(Color.Navy);
                grid.DefaultCellStyle.SelectionBackColor.Should().Be(defaultSelection);
                grid.EnableHeadersVisualStyles.Should().Be(headersVisual);
                grid.Columns[0].DefaultCellStyle.Format.Should().Be("N0");
                grid.Columns[1].DefaultCellStyle.ForeColor.Should().Be(Color.Empty);
            });
        }

        [Fact]
        public void Menus_IncludeDetachedAndDynamicItems_AndRestoreRenderer()
        {
            RunOnSta(() =>
            {
                using (var form = new ThemedForm())
                using (var menu = new ContextMenuStrip())
                {
                    var item = new ToolStripMenuItem("Open");
                    item.DropDownItems.Add("Nested");
                    menu.Items.Add(item);
                    var renderer = menu.Renderer;
                    var renderMode = menu.RenderMode;
                    var originalFore = item.ForeColor;
                    form.ContextMenuStrip = menu;
                    ThemeManager.Register(form);
                    ThemeManager.SetThemeMode(ThemeMode.Dark);
                    item.ForeColor.Should().Be(ThemeManager.Palette.Text);
                    item.DropDownItems[0].ForeColor.Should().Be(ThemeManager.Palette.Text);
                    menu.Items.Add("Added");
                    menu.Items[1].ForeColor.Should().Be(ThemeManager.Palette.Text);
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                    menu.RenderMode.Should().Be(renderMode);
                    menu.Renderer.Should().BeSameAs(renderer);
                    item.ForeColor.Should().Be(originalFore);
                }
            });
        }

        [Fact]
        public void ExplicitToolStripRenderers_RestoreWithoutSettingCustomRenderMode()
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                using var grid = new PropertyGrid();
                using var strip = new ToolStrip { Renderer = new ToolStripSystemRenderer() };
                form.Controls.Add(grid);
                form.Controls.Add(strip);
                var toolbar = grid.Controls.OfType<ToolStrip>().Single();
                var toolbarRenderer = toolbar.Renderer;
                var stripRenderer = strip.Renderer;
                toolbar.RenderMode.Should().Be(ToolStripRenderMode.Custom);
                strip.RenderMode.Should().Be(ToolStripRenderMode.Custom);
                ThemeManager.Register(form);
                for (var i = 0; i < 2; i++)
                {
                    ThemeManager.SetThemeMode(ThemeMode.Dark);
                    toolbar.Renderer.GetType().Name.Should().Be("DarkToolStripRenderer");
                    strip.Renderer.GetType().Name.Should().Be("DarkToolStripRenderer");
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                    toolbar.Renderer.Should().BeSameAs(toolbarRenderer);
                    strip.Renderer.Should().BeSameAs(stripRenderer);
                    strip.RenderMode.Should().Be(ToolStripRenderMode.Custom);
                }
            });
        }

        [Fact]
        public void CustomControls_RestoreTheirPaletteProperties()
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                using var group = new Grouper();
                group.BackgroundColor = Color.Azure;
                group.BorderColor = Color.Blue;
                using var track = new CustomTrackBar();
                track.TickColor = Color.Black;
                track.TrackLineColor = Color.Cyan;
                using var tabs = new TabControl();
                tabs.TabPages.Add("Messages");
                form.Controls.Add(group);
                form.Controls.Add(track);
                form.Controls.Add(tabs);
                ThemeManager.Register(form);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                group.BackgroundColor.Should().Be(ThemeManager.Palette.Background);
                track.TickColor.Should().Be(ThemeManager.Palette.MutedText);
                tabs.DrawMode.Should().Be(TabDrawMode.OwnerDrawFixed);
                ThemeManager.SetThemeMode(ThemeMode.Light);
                group.BackgroundColor.Should().Be(Color.Azure);
                group.BorderColor.Should().Be(Color.Blue);
                track.TickColor.Should().Be(Color.Black);
                track.TrackLineColor.Should().Be(Color.Cyan);
                tabs.DrawMode.Should().Be(TabDrawMode.Normal);
            });
        }

        [Fact]
        public void MessageEditor_UsesReadableSyntaxAndRestoresOriginalBrushes()
        {
            RunOnSta(() =>
            {
                using var editor = new FastColoredTextBox();
                editor.Language = Language.JSON;
                editor.Text = "{\"key\": 42}";
                var brush = ((TextStyle)editor.SyntaxHighlighter.BlueStyle).ForeBrush;
                var indent = editor.IndentBackColor;
                ThemeManager.Register(editor);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                editor.BackColor.Should().Be(ThemeManager.Palette.Surface);
                editor.CaretColor.Should().Be(ThemeManager.Palette.Text);
                ((TextStyle)editor.SyntaxHighlighter.BlueStyle).ForeBrush.Should().NotBeSameAs(brush);
                editor.Language = Language.HTML;
                editor.Text = "<message>value</message>";
                ThemeManager.ApplyEditorStyles(editor);
                ThemeManager.SetThemeMode(ThemeMode.Light);
                editor.IndentBackColor.Should().Be(indent);
                ((TextStyle)editor.SyntaxHighlighter.BlueStyle).ForeBrush.Should().BeSameAs(brush);
            });
        }

        [Fact]
        public void Dashboard_DeadLetterWarningsSurviveThemeSwitchAndRefresh()
        {
            RunOnSta(() =>
            {
                using var dashboard = new DashboardControl();
                dashboard.AddRow("queue", "Queue");
                dashboard.UpdateRow("queue", 1, 2, 3);
                var grid = dashboard.Controls.OfType<DataGridView>().Single();
                ThemeManager.Register(dashboard);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                grid.Rows[0].DefaultCellStyle.BackColor.Should().Be(ThemeManager.Palette.ErrorBackground);
                dashboard.UpdateRow("queue", 2, 3, 4);
                grid.Rows[0].DefaultCellStyle.BackColor.Should().Be(ThemeManager.Palette.ErrorBackground);
                ThemeManager.SetThemeMode(ThemeMode.Light);
                grid.Rows[0].DefaultCellStyle.BackColor.Should().Be(Color.FromArgb(255, 235, 230));
                dashboard.UpdateRow("queue", 2, 0, 4);
                grid.Rows[0].DefaultCellStyle.BackColor.Should().Be(Color.Empty);
            });
        }

        [Fact]
        public void DarkPalette_TextAndSemanticColorsMeetNormalTextContrast()
        {
            var palette = ThemePalette.Dark;
            foreach (var pair in new[] { (palette.Text, palette.Background), (palette.Text, palette.Surface),
                (palette.MutedText, palette.Background), (palette.SelectionText, palette.Selection),
                (palette.WarningText, palette.WarningBackground), (palette.ErrorText, palette.ErrorBackground),
                (palette.Accent, palette.Surface), (palette.SuccessText, palette.Surface) })
                Contrast(pair.Item1, pair.Item2).Should().BeGreaterThanOrEqualTo(4.5);
            ThemePalette.HighContrast.Text.Should().Be(SystemColors.WindowText);
            ThemePalette.HighContrast.Selection.Should().Be(SystemColors.Highlight);
        }

        [Fact]
        public void AllApplicationForms_UseSharedThemedBase()
        {
            var forms = typeof(MainForm).Assembly.GetTypes().Where(type => type.Namespace == typeof(MainForm).Namespace &&
                typeof(Form).IsAssignableFrom(type));
            forms.Should().OnlyContain(type => typeof(ThemedForm).IsAssignableFrom(type));
        }

        [Fact]
        public void Charts_ThemeAxesAndLegendsWithoutChangingSeriesColors()
        {
            RunOnSta(() =>
            {
                using var chart = new Chart();
                chart.ChartAreas.Add(new ChartArea("Area") { BackColor = Color.White });
                chart.Legends.Add(new Legend { ForeColor = Color.Black });
                chart.Series.Add(new Series { Color = Color.Red });
                ThemeManager.Register(chart);
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                chart.ChartAreas[0].BackColor.Should().Be(ThemeManager.Palette.Surface);
                chart.ChartAreas[0].AxisX.LabelStyle.ForeColor.Should().Be(ThemeManager.Palette.Text);
                chart.Legends[0].ForeColor.Should().Be(ThemeManager.Palette.Text);
                chart.Series[0].Color.Should().Be(Color.Red);
                ThemeManager.SetThemeMode(ThemeMode.Light);
                chart.ChartAreas[0].BackColor.Should().Be(Color.White);
                chart.Legends[0].ForeColor.Should().Be(Color.Black);
            });
        }

        [Fact]
        public void TabHeaders_HaveRoomForLabelsAndPaintUnusedStripDark()
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                form.Size = new Size(700, 300);
                var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new Point(3, 3) };
                tabs.TabPages.Add("Dashboard");
                tabs.TabPages.Add("Explorer");
                form.Controls.Add(tabs);
                form.Show();
                ThemeManager.SetThemeMode(ThemeMode.Dark);
                Application.DoEvents();
                var measured = TextRenderer.MeasureText(tabs.TabPages[0].Text, tabs.Font);
                tabs.GetTabRect(0).Width.Should().BeGreaterThanOrEqualTo(measured.Width + 4);
                using var image = new Bitmap(tabs.Width, tabs.Height);
                tabs.DrawToBitmap(image, new Rectangle(Point.Empty, tabs.Size));
                image.GetPixel(tabs.Width - 10, 10).ToArgb().Should().Be(ThemeManager.Palette.Background.ToArgb());
                ThemeManager.SetThemeMode(ThemeMode.Light);
                tabs.Padding.Should().Be(new Point(3, 3));
                form.Close();
            });
        }

        [Fact]
        public void ReaddedTabPages_AreThemedBeforeTheyCanPaint()
        {
            RunOnSta(() =>
            {
                using var form = new ThemedForm();
                var tabs = new TabControl { Dock = DockStyle.Fill };
                tabs.TabPages.Add("Description");
                var hidden = new TabPage("Deadletter");
                var header = new Panel { BackColor = Color.FromArgb(215, 228, 242) };
                hidden.Controls.Add(header);
                tabs.TabPages.Add(hidden);
                form.Controls.Add(tabs);
                tabs.TabPages.Remove(hidden);
                form.Show();
                ThemeManager.SetThemeMode(ThemeMode.Dark);

                tabs.TabPages.Add(hidden);

                hidden.BackColor.Should().Be(ThemeManager.Palette.Background);
                header.BackColor.Should().Be(ThemeManager.Palette.Background);
                Application.DoEvents();
                ThemeManager.SetThemeMode(ThemeMode.Light);
                header.BackColor.Should().Be(Color.FromArgb(215, 228, 242));
                TypeDescriptor.GetProperties(hidden)["BackColor"].ShouldSerializeValue(hidden).Should().BeFalse();
                form.Close();
            });
        }

        [Fact]
        public void RepresentativeWindows_CanPaintDarkAndRestoredLight()
        {
            RunOnSta(() =>
            {
                Application.EnableVisualStyles();
                var settings = new MainSettings();
                settings.SetDefault();
                using var options = new OptionForm(settings, ConfigFileUse.ApplicationConfig);
                PaintWindow(options, "options");
                using var editor = new TextForm("Message", "{\"name\":\"hello\", \"active\":true, \"count\":42}");
                PaintWindow(editor, "editor");
                using var form = new ThemedForm();
                form.Size = new Size(1000, 600);
                var tabs = new TabControl { Dock = DockStyle.Fill };
                var dashboard = new DashboardControl { Dock = DockStyle.Fill };
                dashboard.AddRow("orders", "Queue");
                dashboard.UpdateRow("orders", 18, 0, 3);
                dashboard.AddRow("notifications / emails", "Subscription");
                dashboard.UpdateRow("notifications / emails", 6, 4, 0);
                var page = new TabPage("Dashboard");
                page.Controls.Add(dashboard);
                tabs.TabPages.Add(page);
                tabs.TabPages.Add("Explorer");
                var menu = new MenuStrip();
                var file = new ToolStripMenuItem("File");
                file.DropDownItems.Add("Connect");
                menu.Items.Add(file);
                menu.Items.Add("View");
                form.Controls.Add(tabs);
                form.Controls.Add(menu);
                PaintWindow(form, "dashboard");
            });
        }

        private static void PaintWindow(Form form, string name)
        {
            form.Show();
            Application.DoEvents();
            foreach (var dark in new[] { true, false })
            {
                ThemeManager.SetThemeMode(dark ? ThemeMode.Dark : ThemeMode.Light);
                Application.DoEvents();
                using var image = new Bitmap(form.Width, form.Height);
                form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
                var directory = Environment.GetEnvironmentVariable("SBE_THEME_SCREENSHOTS");
                if (!string.IsNullOrEmpty(directory))
                    image.Save(Path.Combine(directory, name + (dark ? "-dark.png" : "-light.png")), ImageFormat.Png);
            }
            form.Close();
        }

        private static double Contrast(Color first, Color second)
        {
            var a = Luminance(first);
            var b = Luminance(second);
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        private static double Luminance(Color color)
        {
            Func<byte, double> linear = channel =>
            {
                var value = channel / 255.0;
                return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
            };
            return 0.2126 * linear(color.R) + 0.7152 * linear(color.G) + 0.0722 * linear(color.B);
        }

        private static void RunOnSta(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                    action();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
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
