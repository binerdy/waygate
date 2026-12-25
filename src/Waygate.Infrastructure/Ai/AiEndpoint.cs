using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using Waygate.Core;

namespace Waygate.Infrastructure.Ai;

public static class AiEndpoint
{
    public const string Gemini = $"https://{GeminiHost}/v1beta/openai";

    private const string GeminiHost = "generativelanguage.googleapis.com";

    public static bool TryParse(string? text, [NotNullWhen(true)] out Uri? address)
    {
        // Without the trailing slash, relative addresses would replace the last segment instead of following it.
        var isValid = Uri.TryCreate($"{text?.Trim().TrimEnd('/')}/", UriKind.Absolute, out address) && IsWeb(address);
        address = isValid ? address : null;
        return isValid;
    }

    public static bool IsSame(string left, string right) => TryParse(left, out var first) && TryParse(right, out var second) && first == second;

    public static bool IsGemini(AiSettings settings) => Of(settings).Host.Equals(GeminiHost, StringComparison.OrdinalIgnoreCase);

    public static bool IsWeb(Uri address) => address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps;

    public static Uri Of(AiSettings settings) =>
        TryParse(settings.Endpoint, out var address) ? address : throw new RuleException("Enter the address of an AI service in the settings, for example http://localhost:11434/v1.");

    public static HttpRequestMessage Request(HttpMethod method, AiSettings settings, string path)
    {
        var request = new HttpRequestMessage(method, new Uri(Of(settings), path));
        if (!string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey.Trim());
        }

        return request;
    }
}
