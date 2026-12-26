using System;
using System.Reflection;
using Azure.Identity;
using FluentAssertions;
using Microsoft.Identity.Client;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Tests.Helpers
{
    public class EntraBrokerFallbackTests
    {
        [Fact]
        public void IsBrokerUnavailable_BrokerLibraryMissing_ReturnsTrue()
        {
            // The exception chain that MSAL and Azure.Identity produce when msalruntime.dll is not deployed.
            var missing = new DllNotFoundException("Unable to load DLL 'msalruntime': The specified module could not be found.");
            var client = new MsalClientException("wam_runtime_init_failed", missing.Message, missing);
            var failure = new AuthenticationFailedException("InteractiveBrowserCredential authentication failed", client);

            var method = typeof(EntraCredentialFactory).GetMethod("IsBrokerUnavailable", BindingFlags.Static | BindingFlags.NonPublic);

            method.Should().NotBeNull();
            method.Invoke(null, new object[] { failure }).Should().Be(true);
        }
    }
}
