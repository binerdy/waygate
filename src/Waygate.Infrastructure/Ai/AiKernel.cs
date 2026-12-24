using System.ClientModel;
using System.ClientModel.Primitives;
using Microsoft.SemanticKernel;
using OpenAI;
using Waygate.Core;

namespace Waygate.Infrastructure.Ai;

internal static class AiKernel
{
    // Shared or CPU-bound servers can queue a long prompt for minutes before the first byte arrives.
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(5);

    public static Kernel Create(AiSettings settings, HttpClient httpClient)
    {
        if (string.IsNullOrWhiteSpace(settings.ChatModel))
        {
            throw new RuleException("Choose a chat model in the settings.");
        }

        var client = new OpenAIClient(
            new ApiKeyCredential(string.IsNullOrWhiteSpace(settings.ApiKey) ? "not-set" : settings.ApiKey.Trim()),
            new OpenAIClientOptions
            {
                Endpoint = AiEndpoint.Of(settings),
                Transport = new HttpClientPipelineTransport(httpClient),
                NetworkTimeout = RequestTimeout,
                RetryPolicy = new ClientRetryPolicy(maxRetries: 1),
            });

        var builder = Kernel.CreateBuilder();
        builder.AddOpenAIChatCompletion(settings.ChatModel.Trim(), client);
        return builder.Build();
    }
}
