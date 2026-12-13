using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Identity;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Extensibility;

namespace ServiceBusExplorer.Helpers
{
    /// <summary>One in-memory MSAL session per system-browser connection.</summary>
    internal sealed class DesktopBrowserCredential : TokenCredential
    {
        private readonly IPublicClientApplication client;
        private readonly string tenantId;
        private readonly Func<AcquireTokenInteractiveParameterBuilder, CancellationToken, Task<AuthenticationResult>> signIn;
        private readonly SemaphoreSlim gate = new(1, 1);
        private IAccount account;

        internal DesktopBrowserCredential(InteractiveBrowserCredentialOptions options,
            IMsalHttpClientFactory http = null,
            Func<AcquireTokenInteractiveParameterBuilder, CancellationToken, Task<AuthenticationResult>> signIn = null)
        {
            tenantId = options.TenantId;
            var builder = PublicClientApplicationBuilder.Create(options.ClientId)
                .WithAuthority(options.AuthorityHost.AbsoluteUri, tenantId)
                .WithRedirectUri(options.RedirectUri?.AbsoluteUri ?? "http://localhost");
            if (http != null) builder.WithHttpClientFactory(http);
            client = builder.Build();
            this.signIn = signIn ?? ((request, token) => request.ExecuteAsync(token));
        }

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            GetTokenAsync(requestContext, cancellationToken).AsTask().GetAwaiter().GetResult();

        public override async ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            if (!string.IsNullOrEmpty(requestContext.TenantId) &&
                !string.Equals(requestContext.TenantId, tenantId, StringComparison.OrdinalIgnoreCase))
                throw new AuthenticationFailedException("The requested tenant differs from the connected tenant.");
            if (requestContext.IsProofOfPossessionEnabled)
                throw new AuthenticationFailedException("The Service Bus pilot supports bearer tokens only.");

            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                var result = await AcquireAsync(requestContext, cancellationToken).ConfigureAwait(false);
                if (result.Account?.HomeAccountId == null ||
                    (account != null && !account.HomeAccountId.Equals(result.Account.HomeAccountId)))
                    throw new AuthenticationFailedException("Reconnect to change the signed-in account.");
                account = result.Account;
                return new AccessToken(result.AccessToken, result.ExpiresOn, result.AuthenticationResultMetadata.RefreshOn);
            }
            catch (MsalException)
            {
                // The message viewer logs exception messages, which can include account details.
                cancellationToken.ThrowIfCancellationRequested();
                throw new AuthenticationFailedException("Microsoft Entra sign-in failed. Reconnect to try again.");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // Azure.Core treats cancellation without a cancelled request as a retryable timeout.
                throw new AuthenticationFailedException("Microsoft Entra sign-in was cancelled.");
            }
            finally
            {
                gate.Release();
            }
        }

        private async Task<AuthenticationResult> AcquireAsync(TokenRequestContext context, CancellationToken token)
        {
            // The REST client supports CAE and AMQP does not. Partition access tokens only,
            // leaving MSAL free to redeem the same account's refresh token for either mode.
            var partition = context.IsCaeEnabled ? "cae" : "standard";
            var claims = RequestClaims(context.IsCaeEnabled, context.Claims);
            if (account != null)
            {
                try
                {
                    return await client.AcquireTokenSilent(context.Scopes, account)
                        .WithCachePartitionKey("mode", partition)
                        .WithClaims(claims)
                        .ExecuteAsync(token).ConfigureAwait(false);
                }
                catch (MsalUiRequiredException ex)
                {
                    if (!string.IsNullOrEmpty(ex.Claims)) claims = RequestClaims(context.IsCaeEnabled, ex.Claims);
                }
            }

            token.ThrowIfCancellationRequested();
            var request = client.AcquireTokenInteractive(context.Scopes)
                .WithUseEmbeddedWebView(false)
                .WithCachePartitionKey("mode", partition)
                .WithClaims(claims);
            if (account == null) request.WithPrompt(Prompt.SelectAccount);
            else request.WithAccount(account).WithPrompt(Prompt.NoPrompt);
            return await signIn(request, token).ConfigureAwait(false);
        }

        // WithClientCapabilities applies to the entire MSAL application. Advertise CP1 only
        // on CAE requests, including when Azure.Core forwards a claims challenge.
        private static string RequestClaims(bool cae, string claims)
        {
            if (!cae) return claims;
            if (string.IsNullOrEmpty(claims)) return """{"access_token":{"xms_cc":{"values":["CP1"]}}}""";
            try
            {
                var root = JsonNode.Parse(claims) as JsonObject ?? throw new JsonException();
                var access = root["access_token"] ??= new JsonObject();
                var capabilities = access["xms_cc"] ??= new JsonObject();
                var values = (capabilities["values"] ??= new JsonArray()).AsArray();
                if (!values.Any(value => string.Equals(value?.GetValue<string>(), "CP1", StringComparison.OrdinalIgnoreCase)))
                    values.Add("CP1");
                return root.ToJsonString();
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
            {
                throw new AuthenticationFailedException("Microsoft Entra returned an invalid claims challenge.");
            }
        }
    }
}
