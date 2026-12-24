using System.Net;
using System.Security.Cryptography;
using System.Text;
using Waygate.Core;
using Waygate.Infrastructure.Hosting;

namespace Waygate.ApiTests;

public sealed class TunnelProgramTests : IDisposable
{
    private static readonly byte[] Content = Encoding.ASCII.GetBytes(new string('x', 300_000));

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"waygate-tools-{Guid.NewGuid():N}");
    private readonly FileServer server = new();
    private readonly HttpClient http;

    public TunnelProgramTests() => this.http = new HttpClient(this.server);

    [Fact]
    public async Task TheProgramIsKeptOnceItsFingerprintFits()
    {
        var program = this.Program(Convert.ToHexStringLower(SHA256.HashData(Content)));
        var steps = new List<int>();

        await program.DownloadAsync(steps.Add, TestContext.Current.CancellationToken);

        var path = program.Find();
        Assert.StartsWith(this.folder, path, StringComparison.Ordinal);
        Assert.Equal(Content, await File.ReadAllBytesAsync(path!, TestContext.Current.CancellationToken));
        Assert.Equal(100, steps[^1]);
        Assert.Single(Directory.GetFiles(this.folder));
    }

    [Fact]
    public async Task ADifferentFileIsNeverKept()
    {
        var program = this.Program(new string('0', 64));

        var problem = await Assert.ThrowsAsync<RuleException>(() => program.DownloadAsync(_ => { }, TestContext.Current.CancellationToken));

        Assert.Contains("not the expected file", problem.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(this.folder));
    }

    [Fact]
    public async Task AFailedDownloadLeavesNothingBehind()
    {
        this.server.Status = HttpStatusCode.NotFound;
        var program = this.Program(new string('0', 64));

        await Assert.ThrowsAsync<RuleException>(() => program.DownloadAsync(_ => { }, TestContext.Current.CancellationToken));

        Assert.Empty(Directory.GetFiles(this.folder));
    }

    public void Dispose()
    {
        this.http.Dispose();
        this.server.Dispose();
        if (Directory.Exists(this.folder))
        {
            Directory.Delete(this.folder, true);
        }
    }

    private TunnelProgram Program(string sha256) => new(this.folder, new TunnelRelease(new Uri("https://files.test/cloudflared", UriKind.Absolute), sha256, Content.Length), this.http);

    private sealed class FileServer : HttpMessageHandler
    {
        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(this.Status) { Content = new ByteArrayContent(Content) });
    }
}
