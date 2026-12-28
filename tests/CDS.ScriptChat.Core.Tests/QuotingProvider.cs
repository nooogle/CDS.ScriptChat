using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Text;

using Anthropic;

using Microsoft.Extensions.AI;

using OpenAI;

namespace CDS.ScriptChat.Core.Tests;

/// <summary>
/// Stands in for a provider that refuses every key and quotes part of it in the reason, reached
/// through the real SDKs so that the exceptions are the real ones.
/// </summary>
internal sealed class QuotingProvider : HttpMessageHandler
{
    /// <summary>The part of the key that comes back.</summary>
    public const string Quoted = "sk-ve***cret";

    public static IChatClient CreateClient(ScriptChatProvider provider)
    {
        var http = new HttpClient(new QuotingProvider());
        return provider == ScriptChatProvider.Claude
            ? new AnthropicClient { ApiKey = "sk-very-secret", HttpClient = http, MaxRetries = 0 }.AsIChatClient("a-model")
            : new OpenAIClient(
                new ApiKeyCredential("sk-very-secret"),
                new OpenAIClientOptions { Transport = new HttpClientPipelineTransport(http) })
                .GetChatClient("a-model").AsIChatClient();
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            RequestMessage = request,
            Content = new StringContent(
                $$$"""{"error":{"message":"Incorrect API key provided: {{{Quoted}}}","type":"authentication_error"}}""",
                Encoding.UTF8,
                "application/json"),
        });
}
