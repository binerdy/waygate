using System.Text.Json.Serialization;

namespace Waygate.Infrastructure.Ai;

internal sealed record PictureResult([property: JsonPropertyName("b64_json")] string? Base64, [property: JsonPropertyName("url")] string? Address);
