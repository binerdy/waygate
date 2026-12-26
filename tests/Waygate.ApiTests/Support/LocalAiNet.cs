using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Waygate.ApiTests.Support;

// Plays GitHub, the model host and the running program.
internal sealed class LocalAiNet : HttpMessageHandler
{
    private readonly Dictionary<string, byte[]> files = [];

    public string Version { get; set; } = "b1";

    public bool HasFingerprint { get; set; } = true;

    public int? BreakAfter { get; set; }

    public List<string> Asked { get; } = [];

    public List<AuthenticationHeaderValue?> Keys { get; } = [];

    public void Serve(Uri address, byte[] content) => this.files[address.AbsoluteUri] = content;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var address = request.RequestUri!.AbsoluteUri;
        this.Asked.Add($"{address} {request.Headers.Range}".Trim());
        this.Keys.Add(request.Headers.Authorization);
        if (address.StartsWith("https://api.github.com/", StringComparison.Ordinal))
        {
            var isTexts = address.Contains("llama", StringComparison.Ordinal);
            var isStable = isTexts && address.EndsWith("/latest", StringComparison.Ordinal);
            return Task.FromResult(Text(isStable ? """{"tag_name":"v1.0.0","assets":[{"name":"nightly-tag.txt"}]}""" : this.Release(isTexts)));
        }

        if (address.EndsWith("/v1.0.0/nightly-tag.txt", StringComparison.Ordinal))
        {
            return Task.FromResult(Text(this.Version + "\n"));
        }

        return Task.FromResult(this.files.TryGetValue(address, out var content) ? this.File(content, request.Headers.Range) : Text("""{"data":[{"id":"local"}]}"""));
    }

    private static HttpResponseMessage Text(string text) => new(HttpStatusCode.OK) { Content = new StringContent(text, Encoding.UTF8, "application/json") };

    private static byte[] Zip(string program)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            using var entry = zip.CreateEntry("bin/" + program).Open();
            entry.Write("program"u8);
        }

        return stream.ToArray();
    }

    private static byte[] Tar(string program)
    {
        using var stream = new MemoryStream();
        using (var packed = new GZipStream(stream, CompressionLevel.Fastest, true))
        using (var tar = new TarWriter(packed))
        {
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "bin/" + program) { DataStream = new MemoryStream("program"u8.ToArray()) });
        }

        return stream.ToArray();
    }

    private HttpResponseMessage File(byte[] content, RangeHeaderValue? range)
    {
        var from = (int)(range?.Ranges.Single().From ?? 0);
        var part = content[from..];
        var stream = this.BreakAfter is { } length ? new BreakingStream(part[..length]) : new MemoryStream(part);
        this.BreakAfter = null;
        return new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = new StreamContent(stream) };
    }

    private string Release(bool isTexts)
    {
        var program = (isTexts ? "llama-server" : "sd-server") + (OperatingSystem.IsWindows() ? ".exe" : string.Empty);
        var processor = RuntimeInformation.OSArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        string[] names = isTexts
            ? [$"llama-{this.Version}-bin-win-vulkan-{processor}.zip", $"llama-{this.Version}-bin-macos-arm64.tar.gz", $"llama-{this.Version}-bin-ubuntu-vulkan-{processor}.tar.gz"]
            : [$"sd-{this.Version}-bin-win-vulkan-x64.zip", $"sd-{this.Version}-bin-Darwin-macOS-26.7.3-arm64.zip", $"sd-{this.Version}-bin-Linux-Ubuntu-24.04-x86_64-vulkan.zip"];
        var assets = names.Select(name =>
        {
            var content = name.EndsWith(".zip", StringComparison.Ordinal) ? Zip(program) : Tar(program);
            var address = new Uri($"https://github.com/files/{this.Version}/{name}", UriKind.Absolute);
            this.Serve(address, content);
            var digest = this.HasFingerprint ? $"\"sha256:{Convert.ToHexStringLower(SHA256.HashData(content))}\"" : "null";
            return $$"""{"name":"{{name}}","size":{{content.Length}},"digest":{{digest}},"browser_download_url":"{{address}}"}""";
        });
        return $$"""{"tag_name":"{{this.Version}}","assets":[{{string.Join(',', assets)}}]}""";
    }
}
