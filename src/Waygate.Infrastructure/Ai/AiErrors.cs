using System.ClientModel;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.SemanticKernel;
using Waygate.Core;

namespace Waygate.Infrastructure.Ai;

internal static partial class AiErrors
{
    private const int MaxDetail = 300;

    public static string Describe(Exception exception, Uri address, string apiKey) => Unwrap(exception) switch
    {
        RuleException known => known.Message,
        HttpOperationException { StatusCode: { } status } wrapped => Describe(status, wrapped.ResponseContent, apiKey),
        ClientResultException { Status: > 0 } raw => Describe((HttpStatusCode)raw.Status, raw.GetRawResponse()?.Content?.ToString(), apiKey),
        HttpRequestException or HttpOperationException or ClientResultException or IOException => $"The AI service at {address.Authority} cannot be reached.",
        OperationCanceledException or TimeoutException => $"The AI service at {address.Authority} did not answer in time.",
        _ => $"The AI service at {address.Authority} sent an answer that Waygate does not understand.",
    };

    public static string Describe(HttpStatusCode status, string? body, string apiKey)
    {
        // These answers often quote the key, so nothing of them is shown.
        if (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return "The AI service refused the API key. Check it in the settings.";
        }

        var summary = status switch
        {
            HttpStatusCode.NotFound => "The AI service does not know this address or model.",
            HttpStatusCode.TooManyRequests => "The AI service allows no more requests at the moment.",
            >= HttpStatusCode.InternalServerError => $"The AI service has a problem ({(int)status}).",
            _ => $"The AI service declined the request ({(int)status}).",
        };
        return $"{summary} {Detail(body, apiKey)}".TrimEnd();
    }

    private static Exception Unwrap(Exception exception) => exception switch
    {
        AggregateException { InnerExceptions: [.., var last] } => Unwrap(last),
        HttpOperationException { StatusCode: null, InnerException: { } inner } => Unwrap(inner),
        ClientResultException { Status: 0, InnerException: { } inner } => Unwrap(inner),
        _ => exception,
    };

    private static string Detail(string? body, string apiKey)
    {
        var message = Spaces().Replace(MessageIn(body), " ").Trim();
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            message = message.Replace(apiKey.Trim(), "***", StringComparison.OrdinalIgnoreCase);
        }

        message = KeyLike().Replace(message, "***");
        return message.Length <= MaxDetail ? message : $"{message[..MaxDetail]}…";
    }

    private static string MessageIn(string? body)
    {
        try
        {
            using var json = JsonDocument.Parse(body ?? string.Empty);

            // Gemini wraps its errors in a list.
            var answer = json.RootElement is { ValueKind: JsonValueKind.Array } list && list.GetArrayLength() > 0 ? list[0] : json.RootElement;
            if (answer.ValueKind != JsonValueKind.Object || !answer.TryGetProperty("error", out var error))
            {
                return string.Empty;
            }

            var text = error.ValueKind == JsonValueKind.Object && error.TryGetProperty("message", out var message) ? message : error;
            return text.ValueKind == JsonValueKind.String ? text.GetString()! : string.Empty;
        }
        catch (JsonException)
        {
            return string.Empty;
        }
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\b((sk|key)-|AIza)[A-Za-z0-9_*\-]{6,}")]
    private static partial Regex KeyLike();
}
