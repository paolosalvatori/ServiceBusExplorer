using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Core.Pipeline;
using Azure.Identity;
using Azure.Messaging.ServiceBus.Administration;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Extensibility;
using Microsoft.IdentityModel.Tokens;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using ServiceBusExplorer.Helpers;
using Xunit;

namespace ServiceBusExplorer.Tests.Helpers
{
    [Collection("Entra credential cache")]
    public class SystemBrowserCredentialTests
    {
        const string Tenant = "abcd1234-1234-1234-1234-123456789abc";
        const string Scope = EntraCredentialFactory.ServiceBusAudience + "/.default";
        static readonly TokenRequestContext Discovery = new TokenRequestContext(new[] { Scope }, isCaeEnabled: true);
        static readonly TokenRequestContext Messaging = new TokenRequestContext(new[] { Scope });

        [Theory]
        [InlineData(null)]
        [InlineData(Tenant)]
        public async Task QueueDiscoveryThenFirstPeekUsesOneSignInAndSeparateAccessTokens(string tenant)
        {
            using var entra = new OfflineEntra();
            var previous = EntraCredentialFactory.UseSystemBrowserOnly;
            try
            {
                EntraCredentialFactory.UseSystemBrowserOnly = true;
                Assert.IsType<SystemBrowserCredential>(EntraCredentialFactory.CreateInteractiveBrowserCredential(tenant));
                var normalized = tenant ?? "organizations";
                ServiceBusHelperEntraTests.CacheCredential("systemBrowserCredentials", normalized, entra.Connect(normalized));
                var credential = EntraCredentialFactory.CreateNewSdkTokenCredential(tenant);
                var options = new ServiceBusAdministrationClientOptions { Transport = new HttpClientTransport(entra.GetHttpClient()) };
                var admin = new ServiceBusAdministrationClient("offline.invalid", credential, options);
                await foreach (var _ in admin.GetQueuesAsync()) { }
                // Bypass the administration client's own bearer token cache.
                Assert.Equal(entra.DiscoveryToken, (await credential.GetTokenAsync(Discovery, default)).Token);

                // AMQP requests the same scope without the REST client's CAE capability.
                var peek = await credential.GetTokenAsync(Messaging, default);
                var again = await credential.GetTokenAsync(Messaging, default);
                var legacy = EntraCredentialFactory.CreateOldSdkAuthenticationCallback(tenant);

                Assert.Equal("token-1", entra.DiscoveryToken);
                Assert.Equal("token-2", peek.Token);
                Assert.Equal(peek.Token, again.Token);
                Assert.Equal(peek.Token, await legacy(null, null, null));
                Assert.Equal(entra.DiscoveryToken, (await credential.GetTokenAsync(Discovery, default)).Token);
                Assert.Equal("select_account", Assert.Single(entra.BrowserRequests)["prompt"]);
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
            finally
            {
                EntraCredentialFactory.UseSystemBrowserOnly = previous;
                EntraCredentialFactory.ClearCache();
            }
        }

        [Fact]
        public async Task ExplicitAuthenticationIsReusedForMessaging()
        {
            using var entra = new OfflineEntra();
            InteractiveBrowserCredential credential = entra.Connect(Tenant);

            var account = await credential.AuthenticateAsync(Discovery);
            var peek = await credential.GetTokenAsync(Messaging, default);

            Assert.Equal("user@example.invalid", account.Username);
            Assert.Equal("token-2", peek.Token);
            Assert.Single(entra.BrowserRequests);
            Assert.Equal("refresh_token", entra.TokenRequests.Last()["grant_type"]);
        }

        [Fact]
        public async Task ClaimsChallengeKeepsCaeAndDoesNotReplaceTheMessagingToken()
        {
            using var entra = new OfflineEntra();
            var credential = entra.Connect(Tenant);
            var peek = await credential.GetTokenAsync(Messaging, default);
            var discovery = await credential.GetTokenAsync(Discovery, default);
            Assert.NotEqual(peek.Token, discovery.Token);
            Assert.Equal("refresh_token", entra.TokenRequests.Last()["grant_type"]);
            AssertCae(entra.TokenRequests.Last());
            Assert.Equal(discovery.Token, (await credential.GetTokenAsync(Discovery, default)).Token);

            const string claims = @"{""access_token"":{""acrs"":{""values"":[""c1""]}}}";
            var challenge = new TokenRequestContext(new[] { Scope }, claims: claims, isCaeEnabled: true);

            var challenged = await credential.GetTokenAsync(challenge, default);

            Assert.NotEqual(discovery.Token, challenged.Token);
            Assert.Equal(peek.Token, (await credential.GetTokenAsync(Messaging, default)).Token);
            Assert.Single(entra.BrowserRequests);
            var refresh = entra.TokenRequests.Last();
            AssertCae(refresh);
            Assert.Equal("c1", (string)JObject.Parse(refresh["claims"])["access_token"]["acrs"]["values"][0]);
        }

        [Fact]
        public async Task RequiredInteractionCannotSwitchAccounts()
        {
            using var entra = new OfflineEntra();
            var credential = entra.Connect(Tenant);
            await credential.GetTokenAsync(Discovery, default);
            entra.RequireDifferentAccount = true;

            await Assert.ThrowsAsync<AuthenticationFailedException>(() => credential.GetTokenAsync(Messaging, default).AsTask());

            Assert.Equal(2, entra.BrowserRequests.Count);
            Assert.Null(entra.BrowserRequests.Last()["prompt"]);
            Assert.Equal("user@example.invalid", entra.BrowserRequests.Last()["login_hint"]);
        }

        [Fact]
        public async Task ConnectionFailureDuringRefreshIsRetried()
        {
            using var entra = new OfflineEntra();
            var credential = entra.Connect(Tenant);
            await credential.GetTokenAsync(Discovery, default);
            entra.ConnectionFailures = 1;

            var peek = await credential.GetTokenAsync(Messaging, default);

            Assert.Equal("token-2", peek.Token);
            Assert.Equal(0, entra.ConnectionFailures);
            Assert.Single(entra.BrowserRequests);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task RequiredInteractionKeepsClaimsFromTheServiceAndEntra(bool cae)
        {
            using var entra = new OfflineEntra();
            var credential = entra.Connect(Tenant);
            await credential.GetTokenAsync(Discovery, default);
            entra.RefreshError = new
            {
                error = "interaction_required", error_description = "AADSTS50076: Verify account",
                claims = @"{""access_token"":{""capolids"":{""essential"":true,""values"":[""policy""]},""acrs"":{""values"":[""c1"",""c2""]}}}"
            };
            const string claims = @"{""access_token"":{""acrs"":{""essential"":true,""values"":[""c1""]}}}";

            await credential.GetTokenAsync(new TokenRequestContext(new[] { Scope }, claims: claims, isCaeEnabled: cae), default);

            var access = JObject.Parse(entra.BrowserRequests.Last()["claims"])["access_token"];
            Assert.Equal(new[] { "c1", "c2" }, access["acrs"]["values"].Values<string>());
            Assert.True((bool)access["acrs"]["essential"]);
            Assert.Equal("policy", (string)access["capolids"]["values"][0]);
            Assert.Equal(cae, access["xms_cc"] != null);
        }

        [Fact]
        public async Task SignInFailureReportsTheEntraCodeWithoutAccountDetails()
        {
            using var entra = new OfflineEntra { BrowserError = "AADSTS53003: Access blocked for user@example.invalid" };

            var error = await Assert.ThrowsAsync<AuthenticationFailedException>(
                () => entra.Connect(Tenant).GetTokenAsync(Discovery, default).AsTask());

            Assert.Equal("Microsoft Entra sign-in failed (MSAL error: access_denied, AADSTS53003).", error.Message);
            Assert.Null(error.InnerException);
        }

        static void AssertCae(NameValueCollection request) =>
            Assert.Equal("CP1", (string)JObject.Parse(request["claims"])["access_token"]["xms_cc"]["values"][0]);

        // Exercise MSAL's actual in-memory cache. Only HTTP and the browser redirect are simulated.
        sealed class OfflineEntra : HttpMessageHandler, ICustomWebUi
        {
            readonly HttpClient client;
            readonly string user = Guid.NewGuid().ToString();
            public readonly List<NameValueCollection> BrowserRequests = new List<NameValueCollection>();
            public readonly List<NameValueCollection> TokenRequests = new List<NameValueCollection>();
            public string DiscoveryToken;
            public bool RequireDifferentAccount;
            public int ConnectionFailures;
            public object RefreshError;
            public string BrowserError;

            public OfflineEntra() => client = new HttpClient(this, disposeHandler: false);

            public SystemBrowserCredential Connect(string tenant) =>
                new SystemBrowserCredential(
                    new InteractiveBrowserCredentialOptions { TenantId = tenant, Transport = new HttpClientTransport(client) },
                    (request, token) => request.WithCustomWebUi(this).ExecuteAsync(token));

            public HttpClient GetHttpClient() => client;

            public Task<Uri> AcquireAuthorizationCodeAsync(Uri authorizationUri, Uri redirectUri, CancellationToken cancellationToken)
            {
                var request = Parse(authorizationUri.Query);
                BrowserRequests.Add(request);
                var result = BrowserError == null ? "code=offline" : "error=access_denied&error_description=" + Uri.EscapeDataString(BrowserError);
                return Task.FromResult(new Uri(redirectUri, $"?{result}&state=" + Uri.EscapeDataString(request["state"])));
            }

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                if (request.RequestUri.Host == "offline.invalid")
                {
                    DiscoveryToken = request.Headers.Authorization.Parameter;
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("<feed xmlns='http://www.w3.org/2005/Atom'><title>Queues</title></feed>",
                            Encoding.UTF8, "application/atom+xml")
                    };
                }

                Assert.EndsWith("/oauth2/v2.0/token", request.RequestUri.AbsolutePath);
                if (ConnectionFailures > 0)
                {
                    ConnectionFailures--;
                    throw new HttpRequestException("Simulated connection reset");
                }
                var form = Parse(await request.Content.ReadAsStringAsync());
                TokenRequests.Add(form);
                if (RefreshError != null && form["grant_type"] == "refresh_token")
                    return Json(HttpStatusCode.BadRequest, RefreshError);
                if (RequireDifferentAccount && form["grant_type"] == "refresh_token")
                    return Json(HttpStatusCode.BadRequest, new { error = "interaction_required", error_description = "Verify account" });

                var uid = RequireDifferentAccount ? Guid.NewGuid().ToString() : user;
                var id = Encode(new { tid = Tenant, oid = uid, preferred_username = "user@example.invalid" });
                return Json(HttpStatusCode.OK, new
                {
                    token_type = "Bearer", expires_in = 3600, scope = Scope,
                    access_token = "token-" + TokenRequests.Count, refresh_token = "offline-" + uid,
                    id_token = $"e30.{id}.offline", client_info = Encode(new { uid, utid = Tenant })
                });
            }

            static NameValueCollection Parse(string encoded)
            {
                var fields = new NameValueCollection();
                foreach (var part in encoded.TrimStart('?').Split('&'))
                {
                    var pair = part.Split(new[] { '=' }, 2);
                    fields.Add(WebUtility.UrlDecode(pair[0]), WebUtility.UrlDecode(pair[1]));
                }
                return fields;
            }

            static string Encode(object value) => Base64UrlEncoder.Encode(JsonConvert.SerializeObject(value));

            static HttpResponseMessage Json(HttpStatusCode status, object value) =>
                new HttpResponseMessage(status) { Content = new StringContent(JsonConvert.SerializeObject(value), Encoding.UTF8, "application/json") };

            protected override void Dispose(bool disposing)
            {
                if (disposing) client.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
