using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Core;
using Azure.Core.Pipeline;
using Microsoft.Identity.Client;

namespace ServiceBusExplorer.Helpers
{
    // Sends MSAL requests through the Azure.Core pipeline, as Azure.Identity does. MSAL's own
    // client neither retries connection failures nor reads HTTPS_PROXY on .NET Framework.
    internal sealed class PipelineHttpClientFactory : IMsalHttpClientFactory
    {
        readonly HttpClient client;

        internal PipelineHttpClientFactory(ClientOptions options) =>
            client = new HttpClient(new PipelineHandler(HttpPipelineBuilder.Build(options)));

        public HttpClient GetHttpClient() => client;

        sealed class PipelineHandler : HttpMessageHandler
        {
            readonly HttpPipeline pipeline;

            public PipelineHandler(HttpPipeline pipeline) => this.pipeline = pipeline;

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                using (var message = pipeline.CreateMessage())
                {
                    message.Request.Method = RequestMethod.Parse(request.Method.Method);
                    message.Request.Uri.Reset(request.RequestUri);
                    foreach (var header in request.Headers)
                        message.Request.Headers.Add(header.Key, string.Join(",", header.Value));
                    if (request.Content != null)
                    {
                        // A byte array can be sent again when the pipeline retries.
                        var body = await request.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        message.Request.Content = RequestContent.Create(body);
                        foreach (var header in request.Content.Headers)
                        {
                            // The transport computes the length from the content.
                            if (!string.Equals(header.Key, "Content-Length", StringComparison.OrdinalIgnoreCase))
                                message.Request.Headers.Add(header.Key, string.Join(",", header.Value));
                        }
                    }

                    await pipeline.SendAsync(message, cancellationToken).ConfigureAwait(false);
                    return await ToHttpResponseAsync(message.Response, request).ConfigureAwait(false);
                }
            }

            static async Task<HttpResponseMessage> ToHttpResponseAsync(Response source, HttpRequestMessage request)
            {
                // Copy the body because disposing the pipeline message disposes its response.
                var body = new MemoryStream();
                if (source.ContentStream != null) await source.ContentStream.CopyToAsync(body).ConfigureAwait(false);
                var response = new HttpResponseMessage((HttpStatusCode)source.Status)
                {
                    ReasonPhrase = source.ReasonPhrase,
                    RequestMessage = request,
                    Content = new ByteArrayContent(body.ToArray())
                };
                foreach (var header in source.Headers)
                {
                    if (string.Equals(header.Name, "Content-Length", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!response.Headers.TryAddWithoutValidation(header.Name, header.Value))
                        response.Content.Headers.TryAddWithoutValidation(header.Name, header.Value);
                }
                return response;
            }
        }
    }
}
