using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Security;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using ServiceBusExplorer.Controls;
using ServiceBusExplorer.Enums;

namespace ServiceBusExplorer.UIHelpers.Theming
{
    public partial class ThemeManager
    {
        private static readonly ConditionalWeakTable<Control, ControlState> controls =
            new ConditionalWeakTable<Control, ControlState>();
        private static readonly ConditionalWeakTable<object, ThemeSnapshot> snapshots =
            new ConditionalWeakTable<object, ThemeSnapshot>();
        private static readonly List<WeakReference<Control>> roots = new List<WeakReference<Control>>();
        private static readonly object rootsLock = new object();
        private static readonly object themeLock = new object();
        private static bool initialized;
        private static bool usesDarkTheme = ReadSystemDarkTheme();
        private static int[] effectiveTheme;

        public static ThemeMode Mode { get; private set; } = ThemeMode.FollowOperatingSystem;
        internal static Func<bool> SystemDarkThemeProvider { get; set; } = ReadSystemDarkTheme;
        internal static Func<bool> HighContrastProvider { get; set; } = () => SystemInformation.HighContrast;
        internal static Func<int[]> SystemColorsProvider { get; set; } = ReadSystemColors;
        internal static bool IsHighContrast => HighContrastProvider();
        public static bool IsDark => usesDarkTheme && !IsHighContrast;
        public static bool IsThemed => usesDarkTheme || IsHighContrast;
        public static ThemePalette Palette => IsHighContrast ? ThemePalette.HighContrast : ThemePalette.Dark;

        public static void Initialize()
        {
            if (initialized)
                return;
            initialized = true;
            SystemEvents.UserPreferenceChanged += PreferencesChanged;
            Application.ApplicationExit += ApplicationExit;
        }

        public static void SetThemeMode(ThemeMode mode)
        {
            if (!Enum.IsDefined(typeof(ThemeMode), mode))
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown theme mode.");

            bool themeChanged;
            lock (themeLock)
            {
                Mode = mode;
                themeChanged = UpdateTheme();
            }
            if (themeChanged)
                RefreshWindows();
        }

        private static bool UpdateTheme()
        {
            usesDarkTheme = Mode switch
            {
                ThemeMode.FollowOperatingSystem => SystemDarkThemeProvider(),
                ThemeMode.Light => false,
                ThemeMode.Dark => true,
                _ => throw new InvalidOperationException("Unknown theme mode.")
            };
            var highContrast = IsHighContrast;
            var theme = new[] { highContrast ? 2 : usesDarkTheme ? 1 : 0 }
                .Concat(highContrast || !usesDarkTheme ? SystemColorsProvider() : Array.Empty<int>()).ToArray();
            var changed = effectiveTheme == null || !effectiveTheme.SequenceEqual(theme);
            effectiveTheme = theme;
            return changed;
        }

        private static int[] ReadSystemColors() => Enum.GetValues(typeof(KnownColor)).Cast<KnownColor>()
            .Select(Color.FromKnownColor).Where(color => color.IsSystemColor).Select(color => color.ToArgb()).ToArray();

        private static bool ReadSystemDarkTheme()
        {
            return ReadSystemDarkTheme(() =>
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return key?.GetValue("AppsUseLightTheme", 1);
            });
        }

        private static bool ReadSystemDarkTheme(Func<object> readPreference)
        {
            try
            {
                // Older Windows versions without this preference use the light theme.
                return Equals(readPreference(), 0);
            }
            catch (Exception exception) when (exception is SecurityException ||
                exception is UnauthorizedAccessException || exception is IOException)
            {
                Trace.WriteLine($"Windows application theme unavailable; using the light theme: {exception.Message}");
                return false;
            }
        }

        public static void Register(Control root)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));
            if (root.IsDisposed || root.Disposing || IsThemeExcludedControl(root))
                return;
            Apply(root);
            lock (rootsLock)
            {
                roots.RemoveAll(reference => !IsLiveRoot(reference));
                if (!roots.Any(reference => reference.TryGetTarget(out var target) && target == root))
                    roots.Add(new WeakReference<Control>(root));
            }
        }

        public static void RegisterComponents(IContainer components)
        {
            if (components == null)
                throw new ArgumentNullException(nameof(components));

            foreach (IComponent component in components.Components)
                if (component is Control control)
                    Register(control);
        }

        public static void Apply(Control root)
        {
            if (root == null)
                throw new ArgumentNullException(nameof(root));
            if (root.IsDisposed || root.Disposing)
                return;
            if (IsThemeExcludedControl(root))
                return;
            EnsureUiThread(root);

            lock (themeLock)
            {
                root.SuspendLayout();
                try
                {
                    // Capture and apply against the same theme before changing inherited parent colors.
                    PrepareTree(root);
                    ApplyTree(root);
                }
                finally
                {
                    root.ResumeLayout(true);
                }
                root.Invalidate(true);
            }
        }

        private static void EnsureUiThread(Control control)
        {
            if (control.InvokeRequired ||
                controls.TryGetValue(control, out var state) && state.UiThread != Thread.CurrentThread)
                throw new InvalidOperationException("Apply themes on the control's UI thread.");
        }

        private static void PrepareTree(Control control)
        {
            if (IsThemeExcludedControl(control))
                return;

            var state = controls.GetValue(control, CreateState);
            if (IsThemed)
            {
                CaptureControl(control, state.Snapshot);
                if (control is TreeView tree)
                    RegisterTreeNodeMenus(tree);
            }
            foreach (Control child in control.Controls)
                PrepareTree(child);
        }

        private static void ApplyTree(Control control)
        {
            if (IsThemeExcludedControl(control))
                return;

            var state = controls.GetValue(control, CreateState);
            if (IsThemed)
            {
                state.Snapshot.Applied = true;
                ApplyControl(control);
                ThemeNativeMethods.EnableBufferedPainting(control);
            }
            else
            {
                state.Snapshot.Restore();
                RestoreExtraColors(control);
            }
            if (state.IsContentHost)
                control.BackColor = HostedBackground;
            if (state.IsBrandLogo && control is PictureBox logo)
                ApplyHeaderBrandLogo(logo);
            if (state.IsBrandText)
                control.ForeColor = HeaderBrandColor;
            ThemeNativeMethods.ApplyInputTheme(control);
            ThemeNativeMethods.RefreshInputBorder(control);
            if (control is Form form)
                ThemeNativeMethods.ApplyCaption(form, IsDark);
            foreach (Control child in control.Controls)
                ApplyTree(child);
            if (control.ContextMenuStrip != null)
                Register(control.ContextMenuStrip);
            if (control is ToolStrip strip)
                ApplyItems(strip);
            if (control is IThemeAware aware)
                aware.ApplyTheme();
        }

        private static ControlState CreateState(Control control)
        {
            control.ControlAdded += ControlAdded;
            control.ContextMenuStripChanged += ContextMenuChanged;
            control.HandleCreated += ControlHandleCreated;
            control.Disposed += ControlDisposed;
            var state = new ControlState
            {
                InputBorder = ThemeNativeMethods.TrackInputBorder(control)
            };
            AttachDrawing(control, state);
            return state;
        }

        private static void ControlAdded(object sender, ControlEventArgs e)
        {
            // ControlAdded runs on the owning UI thread. Do not leave a newly
            // visible control in its designer colors until a later posted callback.
            Apply(e.Control);
        }

        private static void ContextMenuChanged(object sender, EventArgs e)
        {
            var menu = ((Control)sender).ContextMenuStrip;
            if (menu != null)
                Register(menu);
        }

        private static void ControlHandleCreated(object sender, EventArgs e)
        {
            var control = (Control)sender;
            ThemeNativeMethods.ApplyInputTheme(control, newHandle: true);
            if (IsThemed && (control is TreeView || control is ListView))
            {
                // Native controls finish applying their styles after HandleCreated returns.
                // Apply the buffer flag afterwards, before the queued first paint.
                control.BeginInvoke(new Action(() =>
                {
                    if (!control.IsDisposed && control.IsHandleCreated && IsThemed)
                        ThemeNativeMethods.EnableBufferedPainting(control);
                }));
            }
            if (control is Form form)
                ThemeNativeMethods.ApplyCaption(form, IsDark);
        }

        private static void ControlDisposed(object sender, EventArgs e)
        {
            var control = (Control)sender;
            if (controls.TryGetValue(control, out var state))
                state.Dispose();
            controls.Remove(control);
            lock (rootsLock)
                roots.RemoveAll(reference => !reference.TryGetTarget(out var target) || target == control);
        }

        private static void RefreshWindows()
        {
            Control[] live;
            lock (rootsLock)
            {
                roots.RemoveAll(reference => !IsLiveRoot(reference));
                live = roots.Select(reference =>
                {
                    reference.TryGetTarget(out var target);
                    return target;
                }).Where(target => target != null).ToArray();
            }
            foreach (var root in live)
            {
                if (!controls.TryGetValue(root, out var state))
                    continue;
                if (state.UiThread != Thread.CurrentThread)
                    QueueApply(state, root);
                else
                    ApplyRegisteredRoot(root);
            }
        }

        private static void ApplyRegisteredRoot(Control root)
        {
            // Keep registrations for detached hosts, but inspect ancestry only on their UI thread.
            lock (rootsLock)
                for (var parent = root.Parent; parent != null; parent = parent.Parent)
                    if (roots.Any(reference => IsLiveRoot(reference) &&
                        reference.TryGetTarget(out var target) && target == parent))
                        return;
            Apply(root);
        }

        private static bool IsLiveRoot(WeakReference<Control> reference) =>
            reference.TryGetTarget(out var target) && !target.IsDisposed &&
            controls.TryGetValue(target, out var state) && state.UiThread.IsAlive;

        private static void QueueApply(ControlState state, Control target)
        {
            if (target.IsDisposed || target.Disposing)
                return;
            try
            {
                // A detached menu may never have a handle; dispatch through its captured UI context.
                state.UiContext.Post(_ =>
                {
                    if (!target.IsDisposed && !target.Disposing)
                        ApplyRegisteredRoot(target);
                }, null);
            }
            catch (InvalidOperationException exception) when (target.IsDisposed || target.Disposing || !state.UiThread.IsAlive)
            {
                Trace.WriteLine($"Theme update cancelled for a closing window: {exception.Message}");
            }
        }

        private static void QueueApply(Control host, Control target)
        {
            if (host.IsDisposed || host.Disposing || !host.IsHandleCreated)
                return;
            try
            {
                host.BeginInvoke(new Action(() =>
                {
                    if (!target.IsDisposed && !target.Disposing)
                        Apply(target);
                }));
            }
            catch (InvalidOperationException exception) when (host.IsDisposed || host.Disposing || !host.IsHandleCreated)
            {
                Trace.WriteLine($"Theme update cancelled for a closing window: {exception.Message}");
            }
        }

        private static void PreferencesChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.Color &&
                e.Category != UserPreferenceCategory.General &&
                e.Category != UserPreferenceCategory.Accessibility &&
                e.Category != UserPreferenceCategory.VisualStyle)
                return;

            lock (themeLock)
                if (!UpdateTheme())
                    return;
            RefreshWindows();
        }

        private static void ApplicationExit(object sender, EventArgs e)
        {
            SystemEvents.UserPreferenceChanged -= PreferencesChanged;
            Application.ApplicationExit -= ApplicationExit;
            initialized = false;
        }

        private sealed class ControlState : IDisposable
        {
            public Thread UiThread { get; } = Thread.CurrentThread;
            public SynchronizationContext UiContext { get; } =
                SynchronizationContext.Current as WindowsFormsSynchronizationContext ?? new WindowsFormsSynchronizationContext();
            public ThemeSnapshot Snapshot { get; } = new ThemeSnapshot();
            public ThemeNativeMethods.TabWindow TabWindow { get; set; }
            public IDisposable InputBorder { get; set; }
            public HashSet<FastColoredTextBoxNS.TextStyle> EditorStyles { get; } = new HashSet<FastColoredTextBoxNS.TextStyle>();
            public bool UpdatingButtonForeground { get; set; }
            public bool ButtonHovered { get; set; }
            public Color? ButtonSemanticForeColor { get; set; }
            public bool IsContentHost { get; set; }
            public bool IsBrandLogo { get; set; }
            public bool IsBrandText { get; set; }
            public void Dispose()
            {
                InputBorder?.Dispose();
                TabWindow?.Dispose();
            }
        }

        private static bool IsThemeExcludedControl(Control control) => control is ColorEditingControl;

        private static void RegisterTreeNodeMenus(TreeView treeView)
        {
            if (treeView == null)
                return;

            RegisterTreeNodeMenus(treeView.Nodes, new HashSet<ContextMenuStrip>());
        }

        private static void RegisterTreeNodeMenus(TreeNodeCollection nodes, ISet<ContextMenuStrip> registeredMenus)
        {
            foreach (TreeNode node in nodes)
            {
                if (node.ContextMenuStrip != null && registeredMenus.Add(node.ContextMenuStrip))
                    Register(node.ContextMenuStrip);
                if (node.Nodes.Count > 0)
                    RegisterTreeNodeMenus(node.Nodes, registeredMenus);
            }
        }

        private static ThemeSnapshot Snapshot(object owner) => snapshots.GetValue(owner, _ => new ThemeSnapshot());
    }
}
