using System.Text.Json;
using Waygate.Core;
using Waygate.Infrastructure.Storage;

namespace Waygate.Infrastructure.Ai;

public sealed class PictureGenerator(HttpClient? httpClient = null)
{
    private const int MaxPromptLength = 4000;
    private const int MaxAnswerBytes = (PictureFormat.MaxBytes / 3 * 4) + (64 * 1024);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromMinutes(5);

    private readonly HttpClient client = httpClient ?? AiHttp.Shared;

    public async Task<byte[]> CreateAsync(string prompt, AiSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(prompt))
        {
            throw new RuleException("Describe the picture first.");
        }

        if (string.IsNullOrWhiteSpace(settings.PictureModel))
        {
            throw new RuleException("Choose a picture model in the settings.");
        }

        using var request = AiEndpoint.Request(HttpMethod.Post, settings, "images/generations");
        request.Content = JsonContent.Create(new PictureRequest(settings.PictureModel.Trim(), prompt.Length <= MaxPromptLength ? prompt : prompt[..MaxPromptLength]), options: WaygateJson.Options);
        var answer = await AiHttp.SendAsync(this.client, request, settings.ApiKey, MaxAnswerBytes, RequestTimeout, cancellationToken);
        var picture = await this.ReadAsync(answer, settings, cancellationToken);
        PictureFormat.Describe(picture, string.Empty);
        return picture;
    }

    private static PictureResult? FirstIn(byte[] answer)
    {
        try
        {
            return JsonSerializer.Deserialize<PictureResponse>(answer, WaygateJson.Options)?.Data is [var first, ..] ? first : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private async Task<byte[]> ReadAsync(byte[] answer, AiSettings settings, CancellationToken cancellationToken)
    {
        var result = FirstIn(answer);
        if (result?.Base64 is { Length: > 0 } text)
        {
            var bytes = new byte[text.Length];
            return Convert.TryFromBase64String(text, bytes, out var length) ? bytes[..length] : throw new RuleException("The AI service sent a damaged picture.");
        }

        if (!Uri.TryCreate(result?.Address, UriKind.Absolute, out var address) || !AiEndpoint.IsWeb(address))
        {
            throw new RuleException("The AI service sent no picture.");
        }

        // The picture may lie on somebody else's server, so this request carries no key.
        using var download = new HttpRequestMessage(HttpMethod.Get, address);
        return await AiHttp.SendAsync(this.client, download, settings.ApiKey, PictureFormat.MaxBytes, RequestTimeout, cancellationToken);
    }
}
