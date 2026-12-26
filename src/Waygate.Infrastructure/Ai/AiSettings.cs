using System.Text.Json.Serialization;
using Waygate.Infrastructure.LocalAi;

namespace Waygate.Infrastructure.Ai;

public sealed record AiSettings
{
    public string Endpoint { get; init; } = string.Empty;

    public string ApiKey { get; init; } = string.Empty;

    public string ChatModel { get; init; } = string.Empty;

    public string PictureModel { get; init; } = string.Empty;

    public string PictureEndpoint { get; init; } = string.Empty;

    public string PictureApiKey { get; init; } = string.Empty;

    [JsonIgnore]
    public AiSettings ForPictures => this with
    {
        Endpoint = this.HasOwnPictureService ? this.PictureEndpoint : this.Endpoint,

        // The key for texts must never reach another provider.
        ApiKey = this.HasOwnPictureService || !string.IsNullOrWhiteSpace(this.PictureApiKey) ? this.PictureApiKey : this.ApiKey,
        PictureEndpoint = string.Empty,
        PictureApiKey = string.Empty,
    };

    [JsonIgnore]
    public bool IsChatReady => AiEndpoint.TryParse(this.Endpoint, out _) && !string.IsNullOrWhiteSpace(this.ChatModel);

    [JsonIgnore]
    public bool IsPictureReady => AiEndpoint.TryParse(this.ForPictures.Endpoint, out _) && !string.IsNullOrWhiteSpace(this.PictureModel);

    private bool HasOwnPictureService => !string.IsNullOrWhiteSpace(this.PictureEndpoint) && !AiEndpoint.IsSame(this.PictureEndpoint, this.Endpoint);

    public AiSettings WithLocal(LocalModel model)
    {
        ArgumentNullException.ThrowIfNull(model);
        if (model.Use == LocalUse.Pictures)
        {
            return this with { PictureEndpoint = LocalAiService.PicturesAddress, PictureModel = model.Id };
        }

        // Pictures that came from the same service as the texts stay there.
        var kept = string.IsNullOrWhiteSpace(this.PictureModel) ? this : this with { PictureEndpoint = this.ForPictures.Endpoint, PictureApiKey = this.ForPictures.ApiKey };
        return kept with { Endpoint = LocalAiService.TextsAddress, ChatModel = model.Id };
    }

    public AiSettings WithoutLocal(LocalUse use)
    {
        if (!this.IsLocal(use))
        {
            return this;
        }

        return use == LocalUse.Texts ? this with { Endpoint = string.Empty, ChatModel = string.Empty } : this with { PictureEndpoint = string.Empty, PictureModel = string.Empty };
    }

    public bool IsLocal(LocalUse use) => LocalAiService.IsLocal(use == LocalUse.Texts ? this.Endpoint : this.ForPictures.Endpoint, use);

    // The generated version would print the API key into any log or crash report.
    public override string ToString() => $"{nameof(AiSettings)} {{ {nameof(this.ChatModel)} = {this.ChatModel}, {nameof(this.PictureModel)} = {this.PictureModel} }}";
}
