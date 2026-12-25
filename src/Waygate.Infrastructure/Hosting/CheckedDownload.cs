using System.Security.Cryptography;

namespace Waygate.Infrastructure.Hosting;

internal static class CheckedDownload
{
    // False when the file is not the one that was announced.
    public static async Task<bool> LoadAsync(HttpClient http, Uri address, string sha256, long size, string target, Action<int> progress, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using var file = File.Create(target);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[128 * 1024];
        var loaded = 0L;
        var shown = -1;
        while (await source.ReadAsync(buffer, cancellationToken) is > 0 and var count)
        {
            loaded += count;
            hash.AppendData(buffer, 0, count);
            await file.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            var percent = (int)(loaded * 100 / size);
            if (percent > 100)
            {
                break;
            }

            if (percent != shown)
            {
                shown = percent;
                progress(percent);
            }
        }

        return Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(sha256, StringComparison.Ordinal);
    }
}
