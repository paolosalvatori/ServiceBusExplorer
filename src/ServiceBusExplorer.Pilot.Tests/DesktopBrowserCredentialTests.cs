using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Identity;
using Azure.Messaging.ServiceBus.Administration;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Extensibility;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Pilot.Tests;

public sealed class DesktopBrowserCredentialTests
{
    private const string Tenant = "abcd1234-1234-1234-1234-123456789abc";
    private const string Scope = "https://servicebus.azure.net/.default";
    private static readonly TokenRequestContext Discovery = new([Scope], isCaeEnabled: true);
    private static readonly TokenRequestContext Messaging = new([Scope]);

    [Theory]
    [InlineData("")]
    [InlineData(Tenant)]
    public async Task FirstPeekSilentlyGetsASeparateTokenForTheSelectedAccount(string tenant)
    {
        using var entra = new OfflineEntra();
        var credential = entra.Connect(tenant);

        var discovery = await credential.GetTokenAsync(Discovery, default);
        var peek = await credential.GetTokenAsync(Messaging, default);
        var next = await credential.GetTokenAsync(Messaging, default);

        var login = Assert.Single(entra.BrowserRequests);
        Assert.Equal("select_account", login["prompt"]);
        Assert.Equal(tenant.Length == 0 ? "organizations" : tenant, entra.LoginTenant);
        AssertCae(login);
        Assert.Equal("token-1", discovery.Token);
        Assert.Equal("token-2", peek.Token);
        Assert.Equal(peek.Token, next.Token);
        Assert.Collection(entra.TokenRequests,
            first =>
            {
                Assert.Equal("authorization_code", first["grant_type"]);
                AssertCae(first);
            },
            second =>
            {
                Assert.Equal("refresh_token", second["grant_type"]);
                Assert.Null(second["claims"]);
            });
    }

    [Fact]
    public async Task AdministrationRetriesAClaimsChallengeWithoutReplacingTheMessagingToken()
    {
        using var entra = new OfflineEntra();
        var credential = entra.Connect(Tenant);
        using var service = new QueueEndpoint();
        using var http = new HttpClient(service);
        var admin = new ServiceBusAdministrationClient("offline.invalid", credential,
            new ServiceBusAdministrationClientOptions { Transport = new HttpClientTransport(http) });
        await foreach (var _ in admin.GetQueuesAsync()) { }
        var peek = await credential.GetTokenAsync(Messaging, default);

        await foreach (var _ in admin.GetQueuesAsync()) { }
        var again = await credential.GetTokenAsync(Messaging, default);

        Assert.Single(entra.BrowserRequests);
        Assert.Equal(new[] { "token-1", "token-1", "token-3" }, service.Tokens);
        Assert.Equal(peek.Token, again.Token);
        var request = entra.TokenRequests.Last();
        AssertCae(request);
        Assert.Equal("c1", JsonNode.Parse(request["claims"])["access_token"]["acrs"]["values"][0].GetValue<string>());
    }

    [Fact]
    public async Task EntraCanRequireInteractionForTheSameAccountWithoutForcingAnotherAccountPicker()
    {
        using var entra = new OfflineEntra();
        var credential = entra.Connect(Tenant);
        await credential.GetTokenAsync(Discovery, default);
        entra.RefreshError = "interaction_required";

        const string claims = """{"access_token":{"acrs":{"values":["c1"]}}}""";
        await credential.GetTokenAsync(new TokenRequestContext([Scope], claims: claims, isCaeEnabled: true), default);

        Assert.Equal(2, entra.BrowserRequests.Count);
        var challenge = entra.BrowserRequests.Last();
        Assert.Null(challenge["prompt"]);
        Assert.Equal("user@example.invalid", challenge["login_hint"]);
        AssertCae(challenge);
        Assert.Equal("c1", JsonNode.Parse(challenge["claims"])["access_token"]["acrs"]["values"][0].GetValue<string>());
    }

    [Fact]
    public async Task DenialDoesNotOpenAnotherBrowserOrExposeTheIdentityProviderMessage()
    {
        using var entra = new OfflineEntra();
        var credential = entra.Connect("");
        await credential.GetTokenAsync(Discovery, default);
        entra.RefreshError = "access_denied";

        var error = await Assert.ThrowsAsync<AuthenticationFailedException>(() => credential.GetTokenAsync(Messaging, default).AsTask());

        Assert.Single(entra.BrowserRequests);
        Assert.DoesNotContain("private", error.ToString());
    }

    [Fact]
    public async Task ReauthenticationCannotSilentlyChangeAccounts()
    {
        using var entra = new OfflineEntra();
        var credential = entra.Connect(Tenant);
        await credential.GetTokenAsync(Discovery, default);
        entra.RefreshError = "interaction_required";
        entra.User = Guid.NewGuid().ToString();

        await Assert.ThrowsAsync<AuthenticationFailedException>(() => credential.GetTokenAsync(Messaging, default).AsTask());

        Assert.Equal(2, entra.BrowserRequests.Count);
    }

    [Fact]
    public async Task InvalidChallengeFailsWithoutOpeningTheBrowser()
    {
        using var entra = new OfflineEntra();
        var credential = entra.Connect(Tenant);
        var invalid = new TokenRequestContext([Scope], claims: """{"access_token":"private"}""", isCaeEnabled: true);

        var error = await Assert.ThrowsAsync<AuthenticationFailedException>(() => credential.GetTokenAsync(invalid, default).AsTask());

        Assert.DoesNotContain("private", error.ToString());
        Assert.Empty(entra.BrowserRequests);
        Assert.Empty(entra.TokenRequests);
    }

    [Fact]
    public async Task ConcurrentRequestsWaitForTheFirstSignInAndRespectCancellation()
    {
        using var entra = new OfflineEntra();
        var credential = entra.Connect(Tenant);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        entra.WaitForLogin = release.Task;
        var connect = credential.GetTokenAsync(Discovery, default);
        var peek = credential.GetTokenAsync(Messaging, default);
        using var cancel = new CancellationTokenSource();
        var abandoned = credential.GetTokenAsync(Messaging, cancel.Token);
        cancel.Cancel();
        release.SetResult();

        await connect;
        Assert.Equal("token-2", (await peek).Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => abandoned.AsTask());
        Assert.Single(entra.BrowserRequests);
        Assert.Equal(2, entra.TokenRequests.Count);
    }

    [Fact]
    public async Task ConnectionsHaveIndependentSignInsAndRejectTenantOverrides()
    {
        using var entra = new OfflineEntra();
        var first = entra.Connect(Tenant);
        var second = entra.Connect(Tenant);
        await first.GetTokenAsync(Discovery, default);
        await second.GetTokenAsync(Discovery, default);
        var otherTenant = new TokenRequestContext([Scope], tenantId: Guid.NewGuid().ToString());

        await Assert.ThrowsAsync<AuthenticationFailedException>(() => first.GetTokenAsync(otherTenant, default).AsTask());

        Assert.Equal(2, entra.BrowserRequests.Count);
        Assert.All(entra.TokenRequests, request => Assert.Equal("authorization_code", request["grant_type"]));
    }

    private static void AssertCae(NameValueCollection request) =>
        Assert.Equal("CP1", JsonNode.Parse(request["claims"])["access_token"]["xms_cc"]["values"][0].GetValue<string>());

    private sealed class QueueEndpoint : HttpMessageHandler
    {
        internal readonly List<string> Tokens = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Tokens.Add(request.Headers.Authorization.Parameter);
            if (Tokens.Count == 2)
            {
                const string claims = """{"access_token":{"acrs":{"values":["c1"]}}}""";
                var challenge = Convert.ToBase64String(Encoding.UTF8.GetBytes(claims));
                var response = new HttpResponseMessage(HttpStatusCode.Unauthorized);
                response.Headers.WwwAuthenticate.ParseAdd($"Bearer error=\"insufficient_claims\", claims=\"{challenge}\"");
                return Task.FromResult(response);
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""<feed xmlns="http://www.w3.org/2005/Atom"><title>Queues</title></feed>""",
                    Encoding.UTF8, "application/atom+xml")
            });
        }
    }

    // Exercise MSAL's real silent acquisition and in-memory token cache. Only the browser
    // redirect and identity provider are simulated. No user account or network is needed.
    private sealed class OfflineEntra : HttpMessageHandler, IMsalHttpClientFactory, ICustomWebUi
    {
        // MSAL throttles interaction-required responses across clients in the same process.
        internal string User = Guid.NewGuid().ToString();
        private readonly HttpClient client;
        internal readonly List<NameValueCollection> BrowserRequests = [];
        internal readonly List<NameValueCollection> TokenRequests = [];
        internal string LoginTenant;
        internal string RefreshError;
        internal Task WaitForLogin = Task.CompletedTask;

        public OfflineEntra() => client = new HttpClient(this, disposeHandler: false);

        internal DesktopBrowserCredential Connect(string tenant)
        {
            var options = DesktopEntraConnection.CredentialOptions(tenant, false, IntPtr.Zero);
            options.AuthorityHost = AzureAuthorityHosts.AzurePublicCloud;
            return new DesktopBrowserCredential(options, this, (request, token) => request.WithCustomWebUi(this).ExecuteAsync(token));
        }

        public HttpClient GetHttpClient() => client;

        public async Task<Uri> AcquireAuthorizationCodeAsync(Uri authorizationUri, Uri redirectUri, CancellationToken cancellationToken)
        {
            var request = HttpUtility.ParseQueryString(authorizationUri.Query);
            LoginTenant = authorizationUri.Segments[1].TrimEnd('/');
            BrowserRequests.Add(request);
            await WaitForLogin.WaitAsync(cancellationToken);
            return new Uri(redirectUri, "?code=offline&state=" + Uri.EscapeDataString(request["state"]));
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.EndsWith("/oauth2/v2.0/token", request.RequestUri.AbsolutePath);
            var form = HttpUtility.ParseQueryString(await request.Content.ReadAsStringAsync(cancellationToken));
            TokenRequests.Add(form);
            if (form["grant_type"] == "refresh_token" && RefreshError != null)
            {
                return new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent(JsonSerializer.Serialize(new { error = RefreshError, error_description = "private" }),
                        Encoding.UTF8, "application/json")
                };
            }
            var id = Encode(new { tid = Tenant, oid = User, preferred_username = "user@example.invalid" });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new
                {
                    token_type = "Bearer", expires_in = 3600, scope = Scope,
                    access_token = "token-" + TokenRequests.Count, refresh_token = "offline-" + User,
                    id_token = $"e30.{id}.offline", client_info = Encode(new { uid = User, utid = Tenant })
                }), Encoding.UTF8, "application/json")
            };
        }

        private static string Encode(object value) => System.Buffers.Text.Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(value));

        protected override void Dispose(bool disposing)
        {
            if (disposing) client.Dispose();
            base.Dispose(disposing);
        }
    }
}
