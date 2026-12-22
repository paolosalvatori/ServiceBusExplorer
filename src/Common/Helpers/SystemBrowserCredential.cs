using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Identity;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Extensibility;

namespace ServiceBusExplorer.Helpers
{
    // Azure.Identity uses separate MSAL applications for CAE and standard requests.
    // Keep one in-memory application per tenant so the first AMQP request after
    // queue discovery can redeem the selected account's refresh token silently.
    internal sealed class SystemBrowserCredential : InteractiveBrowserCredential
    {
        readonly IPublicClientApplication client;
        readonly string tenantId;
        readonly Func<AcquireTokenInteractiveParameterBuilder, CancellationToken, Task<AuthenticationResult>> signIn;
        readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        IAccount account;

        internal SystemBrowserCredential(InteractiveBrowserCredentialOptions options,
            Func<AcquireTokenInteractiveParameterBuilder, CancellationToken, Task<AuthenticationResult>> signIn = null)
            : base(options)
        {
            tenantId = options.TenantId;
            client = PublicClientApplicationBuilder.Create(options.ClientId)
                .WithAuthority(options.AuthorityHost.AbsoluteUri, tenantId)
                .WithRedirectUri(options.RedirectUri?.AbsoluteUri ?? "http://localhost")
                .WithHttpClientFactory(new PipelineHttpClientFactory(options))
                .Build();
            this.signIn = signIn ?? ((request, token) => request.ExecuteAsync(token));
        }

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken = default) =>
            GetTokenAsync(requestContext, cancellationToken).AsTask().GetAwaiter().GetResult();

        public override async ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken = default)
        {
            var result = await AcquireAsync(requestContext, false, cancellationToken).ConfigureAwait(false);
            return new AccessToken(result.AccessToken, result.ExpiresOn, result.AuthenticationResultMetadata.RefreshOn);
        }

        // Explicit authentication through the public factory must seed the same session.
        public override AuthenticationRecord Authenticate(TokenRequestContext requestContext, CancellationToken cancellationToken = default) =>
            AuthenticateAsync(requestContext, cancellationToken).GetAwaiter().GetResult();

        public override async Task<AuthenticationRecord> AuthenticateAsync(TokenRequestContext requestContext, CancellationToken cancellationToken = default)
        {
            var result = await AcquireAsync(requestContext, true, cancellationToken).ConfigureAwait(false);
            return IdentityModelFactory.AuthenticationRecord(result.Account.Username, result.Account.Environment,
                result.Account.HomeAccountId.Identifier, result.TenantId, client.AppConfig.ClientId);
        }

        async Task<AuthenticationResult> AcquireAsync(TokenRequestContext context, bool interactive, CancellationToken token)
        {
            if (!string.IsNullOrEmpty(context.TenantId) && !string.Equals(context.TenantId, tenantId, StringComparison.OrdinalIgnoreCase))
                throw new AuthenticationFailedException("The requested tenant differs from the connected tenant.");
            if (context.IsProofOfPossessionEnabled)
                throw new AuthenticationFailedException("Only bearer tokens are supported.");

            await gate.WaitAsync(token).ConfigureAwait(false);
            try
            {
                var result = await AcquireForAccountAsync(context, interactive, token).ConfigureAwait(false);
                if (result.Account?.HomeAccountId == null ||
                    (account != null && !account.HomeAccountId.Equals(result.Account.HomeAccountId)))
                    throw new AuthenticationFailedException("Log out to change the signed-in account.");
                account = result.Account;
                return result;
            }
            catch (MsalException ex)
            {
                // MSAL exception messages can contain account and tenant details. Keep only the
                // AADSTS code, which identifies causes such as a Conditional Access policy.
                token.ThrowIfCancellationRequested();
                var entraCode = Regex.Match(ex.Message, @"AADSTS\d+").Value;
                var detail = entraCode.Length == 0 ? ex.ErrorCode : $"{ex.ErrorCode}, {entraCode}";
                throw new AuthenticationFailedException($"Microsoft Entra sign-in failed (MSAL error: {detail}).");
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                // Azure.Core retries cancellations without a canceled caller token as timeouts.
                throw new AuthenticationFailedException("Microsoft Entra sign-in was canceled.");
            }
            finally
            {
                gate.Release();
            }
        }

        async Task<AuthenticationResult> AcquireForAccountAsync(TokenRequestContext context, bool interactive, CancellationToken token)
        {
            // Partition access tokens only. MSAL still scopes them by account, tenant and resource.
            var mode = context.IsCaeEnabled ? "cae" : "standard";
            var claims = RequestClaims(context.IsCaeEnabled, context.Claims);
            if (!interactive && account != null)
            {
                try
                {
                    var silent = client.AcquireTokenSilent(context.Scopes, account)
                        .WithCachePartitionKey("mode", mode);
                    // WithClaims bypasses the access-token cache. Only a service challenge
                    // requires that. Advertise CP1 on ordinary refreshes after the cache lookup.
                    if (!string.IsNullOrEmpty(context.Claims))
                    {
                        silent.WithClaims(claims);
                    }
                    else if (context.IsCaeEnabled)
                    {
                        silent.OnBeforeTokenRequest(data =>
                        {
                            data.BodyParameters["claims"] = claims;
                            return Task.CompletedTask;
                        });
                    }
                    return await silent.ExecuteAsync(token).ConfigureAwait(false);
                }
                catch (MsalUiRequiredException ex)
                {
                    // Entra can add requirements of its own. Keep those the service asked for.
                    claims = RequestClaims(context.IsCaeEnabled, MergeClaims(context.Claims, ex.Claims));
                }
            }

            token.ThrowIfCancellationRequested();
            var request = client.AcquireTokenInteractive(context.Scopes)
                .WithUseEmbeddedWebView(false)
                .WithCachePartitionKey("mode", mode)
                .WithClaims(claims);
            if (account == null) request.WithPrompt(Prompt.SelectAccount);
            else request.WithAccount(account).WithPrompt(Prompt.NoPrompt);
            return await signIn(request, token).ConfigureAwait(false);
        }

        // WithClientCapabilities would advertise CP1 for every protocol. Merge it only
        // into CAE requests, preserving any claims challenge from the service.
        static string RequestClaims(bool cae, string claims)
        {
            if (!cae) return claims;
            if (string.IsNullOrEmpty(claims)) return "{\"access_token\":{\"xms_cc\":{\"values\":[\"CP1\"]}}}";
            return EditClaims(claims, root =>
            {
                var access = root["access_token"] ??= new JsonObject();
                var capabilities = access["xms_cc"] ??= new JsonObject();
                var values = (capabilities["values"] ??= new JsonArray()).AsArray();
                if (!values.Any(value => string.Equals(value?.GetValue<string>(), "CP1", StringComparison.OrdinalIgnoreCase)))
                    values.Add("CP1");
            });
        }

        static string MergeClaims(string service, string entra)
        {
            if (string.IsNullOrEmpty(service)) return entra;
            if (string.IsNullOrEmpty(entra)) return service;
            return EditClaims(service, root => Merge(root, ParseClaims(entra)));
        }

        // Combine nested objects and lists. Entra's value wins where a single value differs.
        static void Merge(JsonObject target, JsonObject source)
        {
            foreach (var item in source)
            {
                if (target[item.Key] is JsonObject targetObject && item.Value is JsonObject sourceObject)
                {
                    Merge(targetObject, sourceObject);
                }
                else if (target[item.Key] is JsonArray targetArray && item.Value is JsonArray sourceArray)
                {
                    foreach (var value in sourceArray)
                    {
                        if (!targetArray.Any(existing => JsonNode.DeepEquals(existing, value)))
                            targetArray.Add(value?.DeepClone());
                    }
                }
                else if (item.Value != null || !target.ContainsKey(item.Key))
                {
                    // A null value only requests the claim, so it must not erase a constraint.
                    target[item.Key] = item.Value?.DeepClone();
                }
            }
        }

        static JsonObject ParseClaims(string claims) =>
            JsonNode.Parse(claims) as JsonObject ?? throw new JsonException();

        static string EditClaims(string claims, Action<JsonObject> edit)
        {
            try
            {
                var root = ParseClaims(claims);
                edit(root);
                return root.ToJsonString();
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException || ex is ArgumentException)
            {
                throw new AuthenticationFailedException("Microsoft Entra returned an invalid claims challenge.");
            }
        }
    }
}
