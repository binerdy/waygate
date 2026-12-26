using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Infrastructure.Ai;
using Waygate.Infrastructure.LocalAi;

namespace Waygate.ApiTests;

public sealed class LocalAiTests : IDisposable
{
    private static readonly byte[] Content = Encoding.ASCII.GetBytes(new string('m', 400_000));
    private static readonly LocalModel Texts = Model("texts", LocalUse.Texts, "--model");
    private static readonly LocalModel OtherTexts = Model("other-texts", LocalUse.Texts, "--model");
    private static readonly LocalModel Pictures = Model("pictures", LocalUse.Pictures, "--diffusion-model");

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"waygate-local-ai-{Guid.NewGuid():N}");
    private readonly LocalAiNet net = new();
    private readonly FakeLocalRunner runner = new();
    private readonly SettableTime time = new();
    private readonly HttpClient http;
    private readonly HttpClient ai;
    private readonly LocalAiHandler handler;
    private readonly LocalAiService service;

    public LocalAiTests()
    {
        foreach (var file in new[] { Texts, OtherTexts, Pictures }.SelectMany(m => m.Files))
        {
            this.net.Serve(file.Address, Content);
        }

        this.http = new HttpClient(this.net, false);
        this.service = this.Open();
        this.handler = new LocalAiHandler(this.net) { Service = this.service };
        this.ai = new HttpClient(this.handler, false);
    }

    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OneClickInstallsAndTheFirstQuestionStartsTheProgram()
    {
        var steps = new List<(string Name, int Percent)>();

        await this.service.InstallAsync([Texts], (name, percent) => steps.Add((name, percent)), Stop);

        Assert.Equal(Texts, this.service.ModelFor(LocalUse.Texts));
        Assert.Null(this.service.ModelFor(LocalUse.Pictures));
        Assert.Equal(("texts", 100), steps[^1]);
        Assert.Empty(this.runner.Started);

        var settings = new AiSettings { ApiKey = "secret-of-another-service" }.WithLocal(Texts);
        await new ModelCatalog(this.ai).ListAsync(settings, Stop);
        await new ModelCatalog(this.ai).ListAsync(settings, Stop);

        var server = Assert.Single(this.runner.Started);
        Assert.Equal("--model", server.Arguments[0]);
        Assert.True(File.Exists(server.Arguments[1]));
        Assert.Equal("http://127.0.0.1:4711/v1/models", this.net.Asked[^1]);
        Assert.Equal("key-of-Texts", this.net.Keys[^1]!.Parameter);
        Assert.DoesNotContain(this.net.Keys, k => k?.Parameter == settings.ApiKey);
    }

    [Fact]
    public async Task WithoutSetupTheAnswerSaysWhatToDo()
    {
        var problem = await Assert.ThrowsAsync<RuleException>(() => new ModelCatalog(this.ai).ListAsync(new AiSettings().WithLocal(Texts), Stop));

        Assert.Contains("not set up", problem.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ABrokenDownloadGoesOnWhereItStopped()
    {
        await this.service.InstallAsync([Texts], (_, _) => { }, Stop);
        this.net.BreakAfter = 150_000;
        await Assert.ThrowsAsync<RuleException>(() => this.service.InstallAsync([OtherTexts], (_, _) => { }, Stop));
        Assert.Equal(Texts, this.service.ModelFor(LocalUse.Texts));

        await this.service.InstallAsync([OtherTexts], (_, _) => { }, Stop);

        Assert.Equal(OtherTexts, this.service.ModelFor(LocalUse.Texts));
        Assert.EndsWith("bytes=150000-", this.net.Asked[^1], StringComparison.Ordinal);
        Assert.Equal(["other-texts.gguf"], Directory.GetFiles(Path.Combine(this.folder, "models")).Select(Path.GetFileName));
    }

    [Fact]
    public async Task NothingWithoutAFingerprintIsInstalled()
    {
        this.net.HasFingerprint = false;

        await Assert.ThrowsAsync<RuleException>(() => this.service.InstallAsync([Texts], (_, _) => { }, Stop));

        Assert.Null(this.service.VersionOf(LocalUse.Texts));
    }

    [Fact]
    public async Task AModelWithADifferentFingerprintIsThrownAway()
    {
        this.net.Serve(Texts.Files[0].Address, new byte[Content.Length]);

        await Assert.ThrowsAsync<RuleException>(() => this.service.InstallAsync([Texts], (_, _) => { }, Stop));

        Assert.Null(this.service.ModelFor(LocalUse.Texts));
        Assert.Empty(Directory.GetFiles(Path.Combine(this.folder, "models")));
    }

    [Fact]
    public async Task ANewVersionIsUsedFromTheNextStartAndTheOldOneGoes()
    {
        await this.service.InstallAsync([Texts], (_, _) => { }, Stop);
        this.net.Version = "b2";
        await this.service.UpdateAsync(Stop);
        Assert.Equal("b1", this.service.VersionOf(LocalUse.Texts));

        this.time.Pass(TimeSpan.FromDays(8));
        await this.service.UpdateAsync(Stop);
        Assert.Equal(["b1", "b2"], this.Versions());

        using var answer = await this.AskAsync(LocalUse.Texts);
        Assert.Contains("b2", FakeLocalRunner.FoldersOf(this.runner.Started[^1].Program));
        Assert.Equal(["b2"], this.Versions());
    }

    [Fact]
    public async Task AVersionThatDoesNotStartIsTakenBackAndNotTriedAgain()
    {
        await this.service.InstallAsync([Texts], (_, _) => { }, Stop);
        this.net.Version = "b2";
        this.runner.NotStarting = "b2";
        this.time.Pass(TimeSpan.FromDays(8));
        await this.service.UpdateAsync(Stop);

        using var answer = await this.AskAsync(LocalUse.Texts);

        Assert.Contains("b1", FakeLocalRunner.FoldersOf(this.runner.Started[^1].Program));
        this.time.Pass(TimeSpan.FromDays(8));
        await this.service.UpdateAsync(Stop);
        Assert.Equal(["b1"], this.Versions());
    }

    [Fact]
    public async Task AVersionThatDoesNotRunHereIsNeverUsed()
    {
        await this.service.InstallAsync([Texts], (_, _) => { }, Stop);
        this.net.Version = "b2";
        this.runner.Broken = "b2";
        this.time.Pass(TimeSpan.FromDays(8));

        await this.service.UpdateAsync(Stop);

        Assert.Equal("b1", this.service.VersionOf(LocalUse.Texts));
        Assert.Equal(["b1"], this.Versions());
    }

    [Fact]
    public async Task PicturesWaitUntilTheTextIsWrittenAndThenTakeItsPlace()
    {
        await this.service.InstallAsync([Texts, Pictures], (_, _) => { }, Stop);
        var text = await this.AskAsync(LocalUse.Texts);

        var picture = this.AskAsync(LocalUse.Pictures);
        await Task.Delay(300, Stop);
        Assert.False(picture.IsCompleted);
        Assert.True(this.runner.Started[0].IsRunning);

        await text.Content.ReadAsStringAsync(Stop);
        using var answer = await picture;

        Assert.False(this.runner.Started[0].IsRunning);
        Assert.Equal(LocalUse.Pictures, this.runner.Started[^1].Use);
    }

    [Fact]
    public async Task AnIdleProgramGivesItsMemoryBack()
    {
        await this.service.InstallAsync([Texts], (_, _) => { }, Stop);
        var answer = await this.AskAsync(LocalUse.Texts);
        this.time.Pass(TimeSpan.FromMinutes(11));
        this.service.StopWhenIdle();
        Assert.True(this.runner.Started[0].IsRunning);

        answer.Dispose();
        this.time.Pass(TimeSpan.FromMinutes(11));
        this.service.StopWhenIdle();

        Assert.False(this.runner.Started[0].IsRunning);
    }

    [Fact]
    public async Task ItIsStillThereAfterARestartAndCanBeRemoved()
    {
        await this.service.InstallAsync([Texts], (_, _) => { }, Stop);
        using var again = this.Open();
        Assert.Equal(Texts, again.ModelFor(LocalUse.Texts));

        await again.RemoveAsync(Stop);

        Assert.Null(again.ModelFor(LocalUse.Texts));
        Assert.Equal(["state.json"], Directory.GetFileSystemEntries(this.folder).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("programs", true)]
    [InlineData("elsewhere", false)]
    public async Task OnlyOwnProgramsLeftByACrashAreEnded(string home, bool isEnded)
    {
        Assert.SkipWhen(OperatingSystem.IsMacOS(), "macOS does not run copies of its own programs.");
        var original = OperatingSystem.IsWindows() ? Path.Combine(Environment.SystemDirectory, "PING.EXE") : "/bin/sleep";
        var copy = Path.Combine(Directory.CreateDirectory(Path.Combine(this.folder, home)).FullName, Path.GetFileName(original));
        File.Copy(original, copy);
        var run = Directory.CreateDirectory(Path.Combine(this.folder, "run")).FullName;
        using var process = Process.Start(new ProcessStartInfo(copy, OperatingSystem.IsWindows() ? "-n 60 127.0.0.1" : "60") { CreateNoWindow = true, UseShellExecute = false })!;
        try
        {
            await File.WriteAllTextAsync(LeftoverServers.Note(run, process), "0", Stop);
            Assert.True(SpinWait.SpinUntil(() => process.MainModule?.FileName is { Length: > 0 }, TimeSpan.FromSeconds(5)));

            LeftoverServers.Stop(run, Path.Combine(this.folder, "programs"));

            Assert.Equal(isEnded, SpinWait.SpinUntil(() => process.HasExited, isEnded ? 5000 : 200));
            Assert.Empty(Directory.GetFiles(run));
        }
        finally
        {
            LocalServer.Stop(process);
        }
    }

    [Fact]
    public void ChoosingLocalTextsLeavesPicturesWhereTheyWere()
    {
        var before = new AiSettings { Endpoint = "https://ai.test/v1", ApiKey = "abc", ChatModel = "big", PictureModel = "painter" };

        var after = before.WithLocal(Texts);

        Assert.True(LocalAiService.IsLocal(after.Endpoint, LocalUse.Texts));
        Assert.Equal(("https://ai.test/v1", "abc", "painter"), (after.ForPictures.Endpoint, after.ForPictures.ApiKey, after.PictureModel));
        Assert.True(LocalAiService.IsLocal(after.WithLocal(Pictures).ForPictures.Endpoint, LocalUse.Pictures));
        Assert.False(after.WithoutLocal(LocalUse.Texts).IsChatReady);
        Assert.True(after.WithoutLocal(LocalUse.Texts).IsPictureReady);
    }

    public void Dispose()
    {
        this.service.Dispose();
        this.ai.Dispose();
        this.http.Dispose();
        this.handler.Dispose();
        this.net.Dispose();
        if (Directory.Exists(this.folder))
        {
            Directory.Delete(this.folder, true);
        }
    }

    private static LocalModel Model(string id, LocalUse use, string option) =>
        new(id, id, use, [new LocalFile(new Uri($"https://models.test/{id}.gguf", UriKind.Absolute), Convert.ToHexStringLower(SHA256.HashData(Content)), Content.Length, option)]);

    private LocalAiService Open() => new(this.folder, this.http, this.runner, this.time, [Texts, OtherTexts, Pictures]);

    private Task<HttpResponseMessage> AskAsync(LocalUse use) => this.ai.GetAsync(new Uri((use == LocalUse.Texts ? LocalAiService.TextsAddress : LocalAiService.PicturesAddress) + "/models", UriKind.Absolute), HttpCompletionOption.ResponseHeadersRead, Stop);

    private IEnumerable<string?> Versions() => Directory.GetDirectories(Path.Combine(this.folder, "programs", "llama.cpp")).Select(Path.GetFileName).Order(StringComparer.Ordinal);
}
