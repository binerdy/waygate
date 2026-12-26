using System.Text;
using Waygate.Core;
using Waygate.Infrastructure.LocalAi;

namespace Waygate.Infrastructure.Ai;

internal static class AiHttp
{
    private const int MaxErrorBytes = 64 * 1024;

    public static LocalAiHandler Local { get; } = new(new SocketsHttpHandler());

    // Every request has its own time limit; answers of local models can take minutes.
    public static HttpClient Shared { get; } = new(Local) { Timeout = Timeout.InfiniteTimeSpan };

    public static async Task<byte[]> SendAsync(HttpClient client, HttpRequestMessage request, string apiKey, int maxBytes, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limited = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limited.CancelAfter(timeout);
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, limited.Token);
            if (!response.IsSuccessStatusCode)
            {
                var error = Encoding.UTF8.GetString(await ReadAsync(response.Content, MaxErrorBytes, limited.Token));
                throw new RuleException(AiErrors.Describe(response.StatusCode, error, apiKey));
            }

            var content = await ReadAsync(response.Content, maxBytes + 1, limited.Token);
            return content.Length <= maxBytes ? content : throw new RuleException("The answer of the AI service is too large.");
        }
        catch (Exception exception) when (exception is not RuleException && !cancellationToken.IsCancellationRequested)
        {
            throw new RuleException(AiErrors.Describe(exception, request.RequestUri!, apiKey));
        }
    }

    private static async Task<byte[]> ReadAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        await using var source = await content.ReadAsStreamAsync(cancellationToken);
        using var target = new MemoryStream();
        var buffer = new byte[81920];
        while (target.Length < maxBytes)
        {
            var count = await source.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, maxBytes - target.Length)), cancellationToken);
            if (count == 0)
            {
                break;
            }

            await target.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
        }

        return target.ToArray();
    }
}
