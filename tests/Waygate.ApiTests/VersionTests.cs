using Waygate.ApiTests.Support;
using Waygate.Core.Table;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.ApiTests;

public sealed class VersionTests
{
    [Fact]
    public async Task NobodyIsWarnedWhenVersionsMatch()
    {
        await using var table = await HostedTable.StartAsync();
        var anna = await table.JoinAsync("Anna", "anna");

        Assert.NotEmpty(AppVersion.Current);
        Assert.Equal(AppVersion.Current, anna.HostVersion);
        Assert.Null(VersionNotice.For(anna));
        Assert.Null(VersionNotice.For(table.Session));
    }

    [Theory]
    [InlineData("0.0.1", "older", "newer")]
    [InlineData("9999.1.1", "newer", "older")]
    [InlineData("<b>not a version</b>", "older", "newer")]
    public async Task BothSidesLearnWhoseVersionIsOlder(string version, string dungeonMasterReads, string playerReads)
    {
        await using var table = await HostedTable.StartAsync();
        await using var anna = new RemoteSession(CampaignStore.Open(table.PathOf("other.waygate")), HostedTable.Identity("Anna"), table.Invite()) { Version = version };
        Assert.True(await anna.ConnectAsync());
        await table.Session.SendAsync(new ApproveMember(anna.MemberId!, true));
        await HostedTable.WaitAsync(() => anna.Status == ConnectionStatus.Online, "Anna online");

        var warning = VersionNotice.For(table.Session);
        Assert.Contains($"With a{(dungeonMasterReads == "older" ? "n older" : " newer")} Waygate than yours: Anna", warning, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>", warning, StringComparison.Ordinal);
        Assert.Contains($"{playerReads} Waygate than you", VersionNotice.For(anna), StringComparison.Ordinal);

        await table.Hub.DisposeAsync();
        await HostedTable.WaitAsync(() => table.Session.OnlineMemberIds.Count == 0 && anna.Status != ConnectionStatus.Online, "Anna gone");
        Assert.Null(VersionNotice.For(table.Session));
        Assert.Null(VersionNotice.For(anna));
    }

    [Theory]
    [InlineData("2026.1224.1", "2026.1224.2", true)]
    [InlineData("2026.1224.9", "2026.1224.10", true)]
    [InlineData("2027.101.12", "2026.1231.11", false)]
    [InlineData("2026.1224.1", "2026.1224.1", false)]
    [InlineData("", "2026.1224.1", true)]
    public void ReleasesAreOrderedByDateAndBuild(string version, string other, bool isOlder) => Assert.Equal(isOlder, AppVersion.IsOlder(version, other));

    [Fact]
    public void OnlyPlainNumbersCountAsVersion()
    {
        Assert.Equal("2026.1224.1", AppVersion.Clean("2026.1224.1+4f2a"));
        Assert.Empty(AppVersion.Clean("newest"));
        Assert.Empty(AppVersion.Clean(null));
    }
}
