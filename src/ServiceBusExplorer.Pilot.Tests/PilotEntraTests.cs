using System;
using Azure.Identity;
using Azure.Identity.Broker;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests;

public class PilotEntraTests
{
    [Fact]
    public void BrowserUsesOrganizationsWithoutAnOwner()
    {
        var options = DesktopEntraConnection.CredentialOptions("", false, IntPtr.Zero);
        Assert.IsType<InteractiveBrowserCredentialOptions>(options);
        Assert.Equal("organizations", options.TenantId);
        Assert.Equal("sample-ns.servicebus.windows.net", DesktopEntraConnection.NamespaceHost("sample-ns"));
        Assert.Throws<ArgumentException>(() => DesktopEntraConnection.NamespaceHost("example.com"));
    }

    [Fact]
    public void BrokerRequiresAnOwnerAndPreservesTheTenant()
    {
        var tenant = Guid.NewGuid().ToString();
        Assert.Throws<ArgumentException>(() => DesktopEntraConnection.CredentialOptions(tenant, true, IntPtr.Zero));
        var options = DesktopEntraConnection.CredentialOptions(tenant, true, new IntPtr(42));
        Assert.IsType<InteractiveBrowserCredentialBrokerOptions>(options);
        Assert.Equal(tenant, options.TenantId);
    }
}
