using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace Waygate.Infrastructure.Hosting;

internal static class CheckedDownload
{
    // False when the file is not the one that was announced. A target that is already there is continued.
    public static async Task<bool> LoadAsync(HttpClient http, Uri address, string sha256, long size, string target, Action<int> progress, CancellationToken cancellationToken)
    {
        await using var file = new FileStream(target, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 128 * 1024, true);
        var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        try
        {
            var buffer = new byte[128 * 1024];
            var loaded = 0L;
            while (await file.ReadAsync(buffer, cancellationToken) is > 0 and var known)
            {
                loaded += known;
                hash.AppendData(buffer, 0, known);
            }

            if (loaded < size)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, address);
                request.Headers.Range = loaded > 0 ? new RangeHeaderValue(loaded, null) : null;
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                response.EnsureSuccessStatusCode();
                if (response.StatusCode != HttpStatusCode.PartialContent)
                {
                    file.SetLength(0);
                    loaded = 0;
                    hash.Dispose();
                    hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                }

                await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
                var shown = -1;
                while (loaded <= size && await source.ReadAsync(buffer, cancellationToken) is > 0 and var count)
                {
                    loaded += count;
                    hash.AppendData(buffer, 0, count);
                    await file.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                    var percent = (int)Math.Min(100, loaded * 100 / size);
                    if (percent != shown)
                    {
                        shown = percent;
                        progress(percent);
                    }
                }
            }

            return Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(sha256, StringComparison.Ordinal);
        }
        finally
        {
            hash.Dispose();
        }
    }
}
