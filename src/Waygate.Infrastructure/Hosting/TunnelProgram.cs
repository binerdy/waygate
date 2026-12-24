using System.Formats.Tar;
using System.IO.Compression;
using System.Security.Cryptography;
using Waygate.Core;

namespace Waygate.Infrastructure.Hosting;

// Finds cloudflared or fetches it once the Dungeon Master agreed.
public sealed class TunnelProgram(string folder, TunnelRelease? release, HttpClient http)
{
    private const string Name = "cloudflared";

    private readonly string own = Path.Combine(folder, $"{Name}-{release?.Sha256[..12]}{(OperatingSystem.IsWindows() ? ".exe" : string.Empty)}");

    public bool CanDownload => release is not null;

    public int Megabytes => (int)Math.Round((release?.Size ?? 0) / 1_000_000.0);

    public string? Find()
    {
        if (File.Exists(this.own))
        {
            return this.own;
        }

        var name = OperatingSystem.IsWindows() ? Name + ".exe" : Name;
        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(f => Path.Combine(f, name))
            .FirstOrDefault(File.Exists);
    }

    public async Task DownloadAsync(Action<int> progress, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(progress);
        if (release is null)
        {
            throw new RuleException("There is no ready-made cloudflared for this computer. Install it yourself or enter your own address.");
        }

        var loading = this.own + ".part";
        var unpacked = this.own + ".new";
        try
        {
            Directory.CreateDirectory(folder);
            await this.LoadAsync(release, loading, progress, cancellationToken);
            if (release.Address.AbsolutePath.EndsWith(".tgz", StringComparison.Ordinal))
            {
                await UnpackAsync(loading, unpacked, cancellationToken);
            }
            else
            {
                File.Move(loading, unpacked, true);
            }

            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(unpacked, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }

            File.Move(unpacked, this.own, true);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new RuleException("cloudflared could not be downloaded. Check the internet connection and try again.", exception);
        }
        finally
        {
            File.Delete(loading);
            File.Delete(unpacked);
        }
    }

    private static async Task UnpackAsync(string archive, string target, CancellationToken cancellationToken)
    {
        await using var file = File.OpenRead(archive);
        await using var plain = new GZipStream(file, CompressionMode.Decompress);
        await using var reader = new TarReader(plain);
        while (await reader.GetNextEntryAsync(cancellationToken: cancellationToken) is { } entry)
        {
            if (entry.EntryType is TarEntryType.RegularFile or TarEntryType.V7RegularFile && Path.GetFileName(entry.Name) == Name)
            {
                await entry.ExtractToFileAsync(target, true, cancellationToken);
                return;
            }
        }

        throw new InvalidDataException("The archive does not contain cloudflared.");
    }

    private async Task LoadAsync(TunnelRelease wanted, string target, Action<int> progress, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(wanted.Address, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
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
            var percent = (int)(loaded * 100 / wanted.Size);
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

        if (!Convert.ToHexStringLower(hash.GetHashAndReset()).Equals(wanted.Sha256, StringComparison.Ordinal))
        {
            throw new RuleException("The downloaded cloudflared is not the expected file, so it was thrown away.");
        }
    }
}
