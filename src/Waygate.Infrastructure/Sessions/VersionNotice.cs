using Waygate.Core.Campaigns;
using Waygate.Infrastructure.Hosting;

namespace Waygate.Infrastructure.Sessions;

public static class VersionNotice
{
    public static string? For(IGameSession session) => session switch
    {
        CampaignSession own => ForDungeonMaster(own),
        RemoteSession { Status: ConnectionStatus.Online or ConnectionStatus.WaitingForApproval, HostVersion: { } host } player when host != player.Version =>
            AppVersion.IsOlder(host, player.Version)
                ? $"Your Dungeon Master has an older Waygate than you{Number(host)}. Some things may not work until they restart it and it updates."
                : $"Your Dungeon Master has a newer Waygate than you{Number(host)}. Some things may not work until you restart yours and it updates.",
        _ => null,
    };

    private static string? ForDungeonMaster(CampaignSession session)
    {
        var others = session.OnlineVersions.Where(v => v.Value != AppVersion.Current)
            .Select(v => (Name: session.State.Get<Member>(v.Key)?.Name ?? "Someone", Version: v.Value))
            .OrderBy(v => v.Name, StringComparer.CurrentCulture)
            .ToList();
        var older = others.Where(o => AppVersion.IsOlder(o.Version, AppVersion.Current)).ToList();
        var newer = others.Except(older).ToList();
        string?[] lines =
        [
            older.Count > 0 ? $"With an older Waygate than yours: {Names(older)}. Some things may not work until they restart it and it updates." : null,
            newer.Count > 0 ? $"With a newer Waygate than yours: {Names(newer)}. Some things may not work until you restart yours and it updates." : null,
        ];
        return others.Count == 0 ? null : string.Join(' ', lines.OfType<string>());
    }

    private static string Names(IEnumerable<(string Name, string Version)> players) => string.Join(", ", players.Select(p => p.Name + Number(p.Version)));

    private static string Number(string version) => version.Length > 0 ? $" ({version})" : string.Empty;
}
