using ServiceBusExplorer.Properties;
using ServiceBusExplorer.UIHelpers;
using ServiceBusExplorer.UIHelpers.Theming;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace ServiceBusExplorer.Forms
{
    public class ThemedForm : Form
    {
        // Shared by every window, so the application icon is changed in one place.
        private static readonly Lazy<Icon> applicationIcon = new Lazy<Icon>(() => Resources.AppIcon);

        public ThemedForm()
        {
            DoubleBuffered = true;
            BackColor = HouseStyle.Background;
            // The designer would otherwise copy the icon into the .resx file of each form.
            if (LicenseManager.UsageMode != LicenseUsageMode.Designtime)
                Icon = applicationIcon.Value;
        }

        protected override void OnLoad(EventArgs e)
        {
            var runtime = !DesignMode && LicenseManager.UsageMode != LicenseUsageMode.Designtime;
            if (runtime)
                ThemeManager.Register(this);
            base.OnLoad(e);
            // Load handlers can populate controls or reset designer colors before the first paint.
            if (runtime)
                ThemeManager.Apply(this);
        }
    }
}
