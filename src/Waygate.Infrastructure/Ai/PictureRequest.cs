using System.Text.Json.Serialization;

namespace Waygate.Infrastructure.Ai;

internal sealed record PictureRequest(string Model, string Prompt, int N = 1, [property: JsonPropertyName("response_format")] string? ResponseFormat = null);
