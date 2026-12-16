using ServiceBusExplorer.Enums;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.UIHelpers;
using ServiceBusExplorer.UIHelpers.Theming;
using System;
using System.Collections.Generic;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Xunit;

namespace ServiceBusExplorer.Tests.Forms
{
    [Collection("Theme UI")]
    public class TreeViewRedrawTests
    {
        [Fact]
        public void NestedDrawingScopeDoesNotReenableRedrawDuringOuterUpdate()
        {
            RunOnSta(() =>
            {
                using (var tree = new RedrawTreeView())
                {
                    var handle = tree.Handle;
                    tree.RedrawMessages.Clear();
                    tree.BeginUpdate();
                    tree.SuspendDrawing();
                    tree.BeginUpdate();
                    tree.Nodes.Add("Connection").Nodes.Add("Queues");
                    tree.EndUpdate();
                    tree.ResumeDrawing();

                    Assert.Equal(new[] { false }, tree.RedrawMessages);

                    tree.EndUpdate();
                    Assert.Equal(new[] { false, true }, tree.RedrawMessages);
                    Assert.Equal("Queues", tree.Nodes[0].Nodes[0].Text);
                }
            });
        }

        [Fact]
        public void DrawingScopeWithoutOuterUpdateRestoresRedraw()
        {
            RunOnSta(() =>
            {
                using (var tree = new RedrawTreeView())
                {
                    var handle = tree.Handle;
                    tree.RedrawMessages.Clear();
                    tree.SuspendDrawing();
                    tree.Nodes.Add("Connection");
                    tree.ResumeDrawing(false);

                    Assert.Equal(new[] { false, true }, tree.RedrawMessages);
                }
            });
        }

        private sealed class RedrawTreeView : TreeView
        {
            public string NativeClassName { get; set; }
            protected override CreateParams CreateParams
            {
                get
                {
                    var parameters = base.CreateParams;
                    if (NativeClassName != null) parameters.ClassName = NativeClassName;
                    return parameters;
                }
            }
            public List<bool> RedrawMessages { get; } = new List<bool>();
            public void RecreateWindow() => RecreateHandle();
            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0xB)
                    RedrawMessages.Add(message.WParam != IntPtr.Zero);
                base.WndProc(ref message);
            }
        }

        [Fact]
        public void NestedPanelDrawingScopesDoNotPaintOrResumeEarly()
        {
            RunOnSta(() =>
            {
                using (var panel = new RedrawPanel())
                {
                    var handle = panel.Handle;
                    panel.RedrawMessages.Clear();
                    panel.SuspendDrawing();
                    panel.SuspendDrawing();
                    panel.ResumeDrawing();
                    Assert.Equal(new[] { false }, panel.RedrawMessages);
                    panel.ResumeDrawing();
                    Assert.Equal(new[] { false, true }, panel.RedrawMessages);
                    Assert.Equal(0, panel.PaintCalls);
                }
            });
        }

        [Fact]
        public void SuspendingNewContentDoesNotCreateItsHandle()
        {
            RunOnSta(() =>
            {
                using (var content = new Panel())
                {
                    content.SuspendDrawing();
                    Assert.False(content.IsHandleCreated);
                    content.ResumeDrawing();
                    Assert.False(content.IsHandleCreated);
                }
            });
        }

        [Fact]
        public void HiddenControlIsNotMadeVisibleByResumingDrawing()
        {
            RunOnSta(() =>
            {
                using (var panel = new RedrawPanel { Visible = false })
                {
                    var handle = panel.Handle;
                    panel.RedrawMessages.Clear();
                    panel.SuspendDrawing();
                    panel.ResumeDrawing();
                    Assert.Empty(panel.RedrawMessages);
                    Assert.False(panel.Visible);
                }
            });
        }

        private sealed class RedrawPanel : Panel
        {
            public List<bool> RedrawMessages { get; } = new List<bool>();
            public int PaintCalls { get; private set; }
            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0xB) RedrawMessages.Add(message.WParam != IntPtr.Zero);
                if (message.Msg == 0xF) ++PaintCalls;
                base.WndProc(ref message);
            }
        }

        [Fact]
        public void HandleCreatedDuringDrawingScopeRemainsSuppressedUntilResume()
        {
            RunOnSta(() =>
            {
                using (var panel = new RedrawPanel())
                {
                    panel.SuspendDrawing();
                    Assert.False(panel.IsHandleCreated);
                    var handle = panel.Handle;
                    Assert.Equal(new[] { false }, panel.RedrawMessages);
                    panel.ResumeDrawing();
                    Assert.Equal(new[] { false, true }, panel.RedrawMessages);
                }
            });
        }

        [Theory]
        [InlineData(ThemeMode.Dark, true)]
        [InlineData(ThemeMode.Light, false)]
        public void TabPaintUsesOffscreenNativeRenderingOnlyInDarkMode(ThemeMode mode, bool buffered)
        {
            RunOnSta(() =>
            {
                var originalContrast = ThemeManager.HighContrastProvider;
                var originalMode = ThemeManager.Mode;
                try
                {
                    ThemeManager.HighContrastProvider = () => false;
                    ThemeManager.SetThemeMode(mode);
                    using (var form = new ThemedForm())
                    using (var tabs = new PaintTabControl { Dock = DockStyle.Fill })
                    {
                        tabs.TabPages.Add("One");
                        tabs.TabPages.Add("Two");
                        form.Controls.Add(tabs);
                        form.Show();
                        Application.DoEvents();
                        tabs.PrintCalls = 0;
                        tabs.Invalidate();
                        tabs.Update();
                        Assert.Equal(buffered, tabs.PrintCalls > 0);
                        form.Close();
                    }
                }
                finally
                {
                    ThemeManager.HighContrastProvider = originalContrast;
                    ThemeManager.SetThemeMode(originalMode);
                }
            });
        }

        [Fact]
        public void NativeDarkTreeAndListBufferTheirPaints()
        {
            RunOnSta(() =>
            {
                using var nativeControls = new CommonControlsActivationScope();
                var originalMode = ThemeManager.Mode;
                var originalContrast = ThemeManager.HighContrastProvider;
                var originalDark = ThemeManager.SystemDarkThemeProvider;
                var originalColors = ThemeManager.SystemColorsProvider;
                try
                {
                    ThemeManager.HighContrastProvider = () => false;
                    ThemeManager.SystemDarkThemeProvider = () => true;
                    ThemeManager.SystemColorsProvider = () => Array.Empty<int>();
                    ThemeManager.SetThemeMode(ThemeMode.Dark);
                    using (var host = new Form())
                    using (var tree = new RedrawTreeView { NativeClassName = nativeControls.TreeViewClassName })
                    using (var list = new NativeListView(nativeControls.ListViewClassName))
                    using (var timeout = new System.Windows.Forms.Timer { Interval = 10000 })
                    {
                        host.Controls.Add(tree);
                        host.Controls.Add(list);
                        Exception failure = null;
                        timeout.Tick += (_, __) =>
                        {
                            failure = new TimeoutException("Native paint callbacks did not complete on the UI thread.");
                            host.Close();
                        };
                        host.Shown += async (_, __) =>
                        {
                            try
                            {
                                ThemeManager.Apply(tree);
                                ThemeManager.Apply(list);
                                _ = tree.Handle;
                                _ = list.Handle;
                                await AfterPostedCallbacks(tree);
                                await AfterPostedCallbacks(list);
                                AssertBufferFlag(tree, 0x112D, 4, "TreeView after initial creation");
                                AssertBufferFlag(list, 0x1037, 0x10000, "ListView after initial creation");
                                tree.RecreateWindow();
                                await AfterPostedCallbacks(tree);
                                AssertBufferFlag(tree, 0x112D, 4, "TreeView after recreation");
                            }
                            catch (Exception exception) { failure = exception; }
                            finally
                            {
                                timeout.Stop();
                                host.Close();
                            }
                        };
                        timeout.Start();
                        Application.Run(host);
                        if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
                    }
                }
                finally
                {
                    ThemeManager.HighContrastProvider = originalContrast;
                    ThemeManager.SystemDarkThemeProvider = originalDark;
                    ThemeManager.SystemColorsProvider = originalColors;
                    ThemeManager.SetThemeMode(originalMode);
                }
            });
        }

        private static Task AfterPostedCallbacks(Control control)
        {
            var completed = new TaskCompletionSource<bool>();
            // Use the same control queue as the HandleCreated buffer callback.
            control.BeginInvoke(new Action(() => completed.SetResult(true)));
            return completed.Task;
        }

        private sealed class NativeListView : ListView
        {
            private readonly string nativeClassName;
            public NativeListView(string nativeClassName) => this.nativeClassName = nativeClassName;
            protected override CreateParams CreateParams
            {
                get
                {
                    var parameters = base.CreateParams;
                    if (nativeClassName != null) parameters.ClassName = nativeClassName;
                    return parameters;
                }
            }
        }

        private static void AssertBufferFlag(Control control, int message, int flag, string phase)
        {
            var styles = NativeMethods.SendMessage(control.Handle, message, 0, 0);
            Assert.True((styles & flag) != 0,
                $"{phase}: expected buffer flag 0x{flag:X}, actual native styles 0x{styles:X}; theme {ThemeManager.Mode}; {CommonControlsActivationScope.Describe(control)}.");
        }

        [Fact]
        public void NativeBufferingWorksAfterWinFormsClassesWereInitializedBeforeVisualStyles()
        {
            // A fresh domain resets WinForms' static class cache, independently of
            // which controls the Visual Studio testhost has already constructed.
            // Use the original output directory: VS may shadow-copy the test DLL
            // without the referenced ServiceBusExplorer.exe.
            var assembly = new Uri(typeof(TreeViewRedrawTests).Assembly.CodeBase).LocalPath;
            var domain = AppDomain.CreateDomain("Native controls initialized without visual styles", null,
                new AppDomainSetup
                {
                    ApplicationBase = System.IO.Path.GetDirectoryName(assembly),
                    ConfigurationFile = assembly + ".config"
                });
            try
            {
                var runner = (PreviouslyInitializedControlsRunner)domain.CreateInstanceFromAndUnwrap(
                    assembly, typeof(PreviouslyInitializedControlsRunner).FullName);
                runner.VerifyBuffering();
            }
            finally { AppDomain.Unload(domain); }
        }

        public sealed class PreviouslyInitializedControlsRunner : MarshalByRefObject
        {
            public void VerifyBuffering()
            {
                Exception failure = null;
                var thread = new Thread(() =>
                {
                    try
                    {
                        using (var tree = new TreeView())
                        using (var list = new ListView())
                        {
                            _ = tree.Handle;
                            _ = list.Handle;
                        }
                        new TreeViewRedrawTests().NativeDarkTreeAndListBufferTheirPaints();
                    }
                    catch (Exception exception) { failure = exception; }
                });
                thread.SetApartmentState(ApartmentState.STA);
                thread.Start();
                thread.Join();
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
            }
        }

        [Fact]
        public void NativeBufferingWorksWithWindowsVisualStyleRenderingDisabled()
        {
            RunOnSta(() =>
            {
                var originalState = Application.VisualStyleState;
                try
                {
                    Application.VisualStyleState = System.Windows.Forms.VisualStyles.VisualStyleState.NoneEnabled;
                    Assert.False(Application.RenderWithVisualStyles);
                    NativeDarkTreeAndListBufferTheirPaints();
                }
                finally { Application.VisualStyleState = originalState; }
            });
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void NativeBufferingIsIndependentOfPreviousHighContrastProvider(bool highContrast)
        {
            var original = ThemeManager.HighContrastProvider;
            Func<bool> previous = () => highContrast;
            try
            {
                ThemeManager.HighContrastProvider = previous;
                NativeDarkTreeAndListBufferTheirPaints();
                Assert.Same(previous, ThemeManager.HighContrastProvider);
            }
            finally
            {
                ThemeManager.HighContrastProvider = original;
                ThemeManager.SetThemeMode(ThemeMode.Light);
            }
        }

        [Fact]
        public void InputAndTabTestsRestoreAPreviouslyEnabledHighContrastProvider()
        {
            var originalContrast = ThemeManager.HighContrastProvider;
            var originalMode = ThemeManager.Mode;
            Func<bool> enabledContrast = () => true;
            try
            {
                ThemeManager.HighContrastProvider = enabledContrast;
                NativeInputThemeIsChangedOnceAndRestoredInLightMode();
                Assert.Same(enabledContrast, ThemeManager.HighContrastProvider);
                TabPaintUsesOffscreenNativeRenderingOnlyInDarkMode(ThemeMode.Dark, true);
                Assert.Same(enabledContrast, ThemeManager.HighContrastProvider);
                TabPaintUsesOffscreenNativeRenderingOnlyInDarkMode(ThemeMode.Light, false);
                Assert.Same(enabledContrast, ThemeManager.HighContrastProvider);
            }
            finally
            {
                ThemeManager.HighContrastProvider = originalContrast;
                ThemeManager.SetThemeMode(originalMode);
            }
        }

        [Fact]
        public void NativeBufferingWorksAfterInputAndTabThemeTransitions()
        {
            NativeInputThemeIsChangedOnceAndRestoredInLightMode();
            TabPaintUsesOffscreenNativeRenderingOnlyInDarkMode(ThemeMode.Dark, true);
            TabPaintUsesOffscreenNativeRenderingOnlyInDarkMode(ThemeMode.Light, false);
            NativeDarkTreeAndListBufferTheirPaints();
        }

        private sealed class PaintTabControl : TabControl
        {
            public int PrintCalls { get; set; }
            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x0318) ++PrintCalls;
                base.WndProc(ref message);
            }
        }

        [Fact]
        public void NativeInputThemeIsChangedOnceAndRestoredInLightMode()
        {
            RunOnSta(() =>
            {
                var originalContrast = ThemeManager.HighContrastProvider;
                var originalMode = ThemeManager.Mode;
                try
                {
                    ThemeManager.HighContrastProvider = () => false;
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                    using (var input = new ThemeTextBox())
                    {
                        var handle = input.Handle;
                        ThemeManager.Register(input);
                        Assert.Equal(0, input.ThemeChanges);
                        ThemeManager.SetThemeMode(ThemeMode.Dark);
                        Assert.True(input.ThemeChanges > 0);
                        var darkChanges = input.ThemeChanges;
                        ThemeManager.Apply(input);
                        Assert.Equal(darkChanges, input.ThemeChanges);
                        input.RecreateWindow();
                        Assert.True(input.ThemeChanges > darkChanges);
                        var recreatedChanges = input.ThemeChanges;
                        ThemeManager.SetThemeMode(ThemeMode.Light);
                        Assert.True(input.ThemeChanges > recreatedChanges);
                        var lightChanges = input.ThemeChanges;
                        ThemeManager.Apply(input);
                        Assert.Equal(lightChanges, input.ThemeChanges);
                    }
                }
                finally
                {
                    ThemeManager.HighContrastProvider = originalContrast;
                    ThemeManager.SetThemeMode(originalMode);
                }
            });
        }

        private sealed class ThemeTextBox : TextBox
        {
            public int ThemeChanges { get; private set; }
            public void RecreateWindow() => RecreateHandle();
            protected override void WndProc(ref Message message)
            {
                if (message.Msg == 0x031A) ++ThemeChanges;
                base.WndProc(ref message);
            }
        }

        [Fact]
        public void NumericUpDownPaintsWithVisualStylesAcrossDarkAndLightTransitions()
        {
            // Earlier tests can cache unavailable visual styles in WinForms. Start
            // a fresh domain so this regression always exercises the themed paint path.
            var assembly = new Uri(typeof(TreeViewRedrawTests).Assembly.CodeBase).LocalPath;
            var domain = AppDomain.CreateDomain("NumericUpDown visual-style painting", null,
                new AppDomainSetup
                {
                    ApplicationBase = System.IO.Path.GetDirectoryName(assembly),
                    ConfigurationFile = assembly + ".config"
                });
            try
            {
                var runner = (NumericPaintRunner)domain.CreateInstanceFromAndUnwrap(assembly, typeof(NumericPaintRunner).FullName);
                runner.VerifyPainting();
            }
            finally { AppDomain.Unload(domain); }
        }

        public sealed class NumericPaintRunner : MarshalByRefObject
        {
            public void VerifyPainting() => VerifyNumericUpDownPainting();
        }

        private static void VerifyNumericUpDownPainting()
        {
            RunOnSta(() =>
            {
                using var nativeControls = new CommonControlsActivationScope();
                var originalContrast = ThemeManager.HighContrastProvider;
                var originalMode = ThemeManager.Mode;
                var originalStyles = Application.VisualStyleState;
                try
                {
                    Application.VisualStyleState = System.Windows.Forms.VisualStyles.VisualStyleState.ClientAndNonClientAreasEnabled;
                    ThemeManager.HighContrastProvider = () => false;
                    Assert.True(Application.RenderWithVisualStyles, "The regression requires Windows visual-style painting.");
                    ThemeManager.SetThemeMode(ThemeMode.Light);
                    using var input = new PaintNumericUpDown();
                    _ = input.Handle;
                    ThemeManager.Register(input);
                    foreach (var mode in new[] { ThemeMode.Dark, ThemeMode.Light, ThemeMode.Dark })
                    {
                        ThemeManager.SetThemeMode(mode);
                        // Invoke OnPaint directly: the WinForms message loop can swallow
                        // this exception and replace the control with a red error border.
                        Assert.Null(Record.Exception(input.PaintFrame));
                        using var bitmap = new System.Drawing.Bitmap(input.Width, input.Height);
                        input.DrawToBitmap(bitmap, new System.Drawing.Rectangle(System.Drawing.Point.Empty, input.Size));
                    }
                }
                finally
                {
                    ThemeManager.HighContrastProvider = originalContrast;
                    ThemeManager.SetThemeMode(originalMode);
                    Application.VisualStyleState = originalStyles;
                }
            });
        }

        private sealed class PaintNumericUpDown : NumericUpDown
        {
            public void PaintFrame()
            {
                using var bitmap = new System.Drawing.Bitmap(Width, Height);
                using var graphics = System.Drawing.Graphics.FromImage(bitmap);
                using var paint = new PaintEventArgs(graphics, ClientRectangle);
                base.OnPaint(paint);
            }
        }

        private static void RunOnSta(Action action)
        {
            Exception failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    // Match Program.Main: native buffer styles require Common Controls v6.
                    // Do not depend on another test having enabled visual styles first.
                    Application.EnableVisualStyles();
                    action();
                }
                catch (Exception exception) { failure = exception; }
                finally { ThemeManager.SetThemeMode(ThemeMode.Light); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
