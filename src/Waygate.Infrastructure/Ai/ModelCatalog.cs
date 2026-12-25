using System.Text.Json;
using Waygate.Core;

namespace Waygate.Infrastructure.Ai;

public sealed class ModelCatalog(HttpClient? httpClient = null)
{
    private const string GeminiPrefix = "models/";
    private const int MaxBytes = 4 * 1024 * 1024;
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    public async Task<IReadOnlyList<string>> ListAsync(AiSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        using var request = AiEndpoint.Request(HttpMethod.Get, settings, "models");
        var content = await AiHttp.SendAsync(httpClient ?? AiHttp.Shared, request, settings.ApiKey, MaxBytes, RequestTimeout, cancellationToken);
        try
        {
            if (JsonSerializer.Deserialize<ModelList>(content, WaygateJson.Options)?.Data is { } models)
            {
                return [.. models.Select(m => AiEndpoint.IsGemini(settings) && m.Id.StartsWith(GeminiPrefix, StringComparison.Ordinal) ? m.Id[GeminiPrefix.Length..] : m.Id).Distinct().Order(StringComparer.OrdinalIgnoreCase)];
            }
        }
        catch (JsonException)
        {
            // Web pages instead of JSON mean the address is wrong, just like JSON without models.
        }

        throw new RuleException("There is no list of models at this address. Most addresses end with /v1.");
    }
}
