using System;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Messaging.ServiceBus;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests
{
    public class SavedConnectionScopeTests
    {
        private const string Host = "example.servicebus.windows.net";

        [Fact]
        public async Task ScopedEntraPreservesEntityAndWebSocketsWithoutRequestingAToken()
        {
            await using var connection = new DesktopServiceBusConnection(Host, new NoLoginCredential(),
                "topic/Subscriptions/sub", ServiceBusTransportType.AmqpWebSockets);
            Assert.Equal("topic/Subscriptions/sub", connection.EntityScope);
            Assert.Equal(ServiceBusTransportType.AmqpWebSockets, connection.TransportType);
            Assert.Equal(new[] { connection.EntityScope }, await connection.GetQueuesAsync());
            Assert.Empty(await connection.GetTopicsAsync());
            await Assert.ThrowsAsync<ArgumentException>(() => connection.BrowseSessionsAsync("topic", "other"));
            await Assert.ThrowsAsync<ArgumentException>(() => connection.PeekMessagesAsync("other", null, 1));
            await Assert.ThrowsAsync<ArgumentException>(() => connection.GetSubscriptionsAsync("other"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("../queue")]
        [InlineData("/queue")]
        [InlineData("queue//sub")]
        [InlineData("queue%2Fother")]
        public void RejectMalformedEntraEntityScopeInsteadOfFallingBackToNamespace(string scope)
        {
            Assert.ThrowsAny<ArgumentException>(() => new DesktopServiceBusConnection(Host, new NoLoginCredential(), scope));
        }

        [Fact]
        public async Task ScopedSasUsesChosenTransportAndKeepsItsEntity()
        {
            await using var connection = new DesktopServiceBusConnection(
                $"Endpoint=sb://{Host};SharedAccessKeyName=fixture;SharedAccessKey=synthetic;EntityPath=queue",
                ServiceBusTransportType.AmqpWebSockets);
            Assert.Equal(ServiceBusTransportType.AmqpWebSockets, connection.TransportType);
            Assert.Equal("queue", connection.EntityScope);
        }

        private sealed class NoLoginCredential : TokenCredential
        {
            public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
                throw new InvalidOperationException("An offline scope check must not request a token.");

            public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
                throw new InvalidOperationException("An offline scope check must not request a token.");
        }
    }
}
