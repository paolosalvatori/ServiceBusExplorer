using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using ServiceBusExplorer.Common.Helpers;
using ServiceBusExplorer.Forms;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests;

[CollectionDefinition(PilotDesktopCollection.Name, DisableParallelization = true)]
public sealed class PilotDesktopCollection { public const string Name = "Pilot desktop"; }

[Collection(PilotDesktopCollection.Name)]
public sealed class PilotEntraPreferencesTests
{
    [Fact]
    public Task StartupAppliesThePersistedBrowserChoice() => DesktopTestThread.Run(() =>
    {
        var previous = EntraCredentialFactory.UseSystemBrowserOnly;
        try
        {
            var settings = ConfigurationHelper.GetMainProperties(TwoFilesConfiguration.GetCurrentConfigFileUse(),
                new MainSettings(), (_, _) => { });
            EntraCredentialFactory.UseSystemBrowserOnly = !settings.EntraSystemBrowserOnly;

            using var main = new MainForm("");
            Assert.Equal(settings.EntraSystemBrowserOnly, EntraCredentialFactory.UseSystemBrowserOnly);
        }
        finally { EntraCredentialFactory.UseSystemBrowserOnly = previous; }
        return Task.CompletedTask;
    });

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task LogoutMenuClearsTheAppCredentialCacheAndPreservesBrowserChoice(bool browserOnly) => DesktopTestThread.Run(() =>
    {
        var previous = EntraCredentialFactory.UseSystemBrowserOnly;
        try
        {
            using var main = new MainForm("");
            var menu = (MenuStrip)main.Controls.Find("mainMenuStrip", true).Single();
            var logout = Assert.Single(menu.Items.Find("logOutFromEntraToolStripMenuItem", true));
            Assert.True(logout.Available);
            var tenant = Guid.NewGuid().ToString();
            Assert.NotEqual(IntPtr.Zero, main.Handle);
            EntraCredentialFactory.UseSystemBrowserOnly = browserOnly;
            var interactive = EntraCredentialFactory.CreateInteractiveBrowserCredential(tenant);
            Assert.Same(interactive, EntraCredentialFactory.CreateInteractiveBrowserCredential(tenant));
            var first = EntraCredentialFactory.CreateNewSdkTokenCredential(tenant);
            Assert.Same(first, EntraCredentialFactory.CreateNewSdkTokenCredential(tenant));

            logout.PerformClick();

            Assert.NotSame(first, EntraCredentialFactory.CreateNewSdkTokenCredential(tenant));
            Assert.Equal(browserOnly, EntraCredentialFactory.UseSystemBrowserOnly);
            Assert.NotSame(interactive, EntraCredentialFactory.CreateInteractiveBrowserCredential(tenant));
        }
        finally
        {
            EntraCredentialFactory.ClearCache();
            EntraCredentialFactory.UseSystemBrowserOnly = previous;
        }
        return Task.CompletedTask;
    });
}
