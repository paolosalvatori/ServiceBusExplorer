using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace ServiceBusExplorer.UIHelpers.Theming
{
    public static partial class ThemeManager
    {
        static Color HostedBackground => IsThemed ? Palette.Background : HouseStyle.Background;

        public static void SetHostedBackground(Control host)
        {
            if (host == null)
                throw new ArgumentNullException(nameof(host));
            EnsureUiThread(host);
            controls.GetValue(host, CreateState).IsContentHost = true;
            host.BackColor = HostedBackground;
        }

        /// <summary>
        /// Replaces content on the host's UI thread. Register handleless hosts on that thread first.
        /// </summary>
        public static T ReplaceHostedContent<T>(
            Control host,
            Func<T> createContent,
            Action<T> configureContent)
            where T : Control
        {
            if (host == null)
                throw new ArgumentNullException(nameof(host));
            if (createContent == null)
                throw new ArgumentNullException(nameof(createContent));
            EnsureUiThread(host);
            if (!host.IsHandleCreated && !controls.TryGetValue(host, out _))
                throw new InvalidOperationException("Register handleless hosts on their UI thread before replacing content.");

            T content = null;
            var hostDrawingSuspended = false;
            var contentDrawingSuspended = false;
            var contentLayoutSuspended = false;
            host.SuspendLayout();
            try
            {
                host.SuspendDrawing();
                hostDrawingSuspended = true;
                foreach (var child in host.Controls.Cast<Control>().ToArray())
                    child.Dispose();
                host.Controls.Clear();
                SetHostedBackground(host);

                content = createContent();
                if (content == null)
                    throw new InvalidOperationException("The hosted content factory returned null.");

                content.SuspendDrawing();
                contentDrawingSuspended = true;
                // Let configured sizes update child anchors before theme changes
                // (such as TabControl.Padding) capture their new layout baseline.
                // Drawing remains suppressed until the configured view is attached.
                configureContent?.Invoke(content);
                content.SuspendLayout();
                contentLayoutSuspended = true;
                Apply(content);
                host.Controls.Add(content);
                // Attaching a UserControl invokes Load handlers, which can reset colors.
                // Keep it suppressed until their final state is themed too.
                Apply(content);
                return content;
            }
            catch
            {
                // Failed views must never be published in a partially initialized state.
                content?.Dispose();
                throw;
            }
            finally
            {
                try
                {
                    try
                    {
                        if (contentLayoutSuspended && !content.IsDisposed)
                            content.ResumeLayout(true);
                    }
                    finally
                    {
                        if (contentDrawingSuspended && !content.IsDisposed)
                            content.ResumeDrawing();
                    }
                }
                finally
                {
                    try
                    {
                        host.ResumeLayout(true);
                    }
                    finally
                    {
                        if (hostDrawingSuspended)
                            host.ResumeDrawing();
                    }
                }
            }
        }
    }
}
