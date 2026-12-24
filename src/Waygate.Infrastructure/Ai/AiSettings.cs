using System.Text.Json.Serialization;

namespace Waygate.Infrastructure.Ai;

public sealed record AiSettings
{
    public string Endpoint { get; init; } = string.Empty;

    public string ApiKey { get; init; } = string.Empty;

    public string ChatModel { get; init; } = string.Empty;

    public string PictureModel { get; init; } = string.Empty;

    [JsonIgnore]
    public bool IsChatReady => AiEndpoint.TryParse(this.Endpoint, out _) && !string.IsNullOrWhiteSpace(this.ChatModel);

    [JsonIgnore]
    public bool IsPictureReady => AiEndpoint.TryParse(this.Endpoint, out _) && !string.IsNullOrWhiteSpace(this.PictureModel);

    // The generated version would print the API key into any log or crash report.
    public override string ToString() => $"{nameof(AiSettings)} {{ {nameof(this.ChatModel)} = {this.ChatModel}, {nameof(this.PictureModel)} = {this.PictureModel} }}";
}
