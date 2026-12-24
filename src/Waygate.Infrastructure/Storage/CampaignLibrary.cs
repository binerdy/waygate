using System.Text.Json;
using Microsoft.Data.Sqlite;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Storage;

// Own campaigns are the originals. Joined ones are copies of what the player may see.
public sealed class CampaignLibrary(string dataDirectory)
{
    private const string InvitationSetting = "invitation";

    private readonly string own = Path.Combine(dataDirectory, "campaigns");
    private readonly string joined = Path.Combine(dataDirectory, "joined");

    public string BackupFolder => Path.Combine(dataDirectory, "backups");

    public IReadOnlyList<CampaignFile> List() =>
        [.. Read(this.own, true).Concat(Read(this.joined, false)).OrderByDescending(c => c.ChangedAt)];

    public async Task<CampaignSession> CreateAsync(CampaignInfo info, RulePack pack)
    {
        ArgumentNullException.ThrowIfNull(info);
        Directory.CreateDirectory(this.own);
        var session = new CampaignSession(CampaignStore.Open(Path.Combine(this.own, Ids.New() + CampaignStore.Extension)), pack, TimeProvider.System, backupFolder: this.BackupFolder);
        await session.SendAsync(new PutDocument(info, "Create the campaign"));
        return session;
    }

    public CampaignSession Open(string path, IReadOnlyList<RulePack> packs)
    {
        var store = CampaignStore.Open(path);
        var packId = store.Load().Info.PackId;
        if (packs.FirstOrDefault(p => p.Id == packId) is { } pack)
        {
            return new CampaignSession(store, pack, TimeProvider.System, backupFolder: this.BackupFolder);
        }

        store.Dispose();
        throw new RuleException($"This campaign needs the rule pack \"{packId}\", which is not installed.");
    }

    public RemoteSession Join(string invitationText, PlayerIdentity identity)
    {
        if (!Invitation.TryParse(invitationText, out var invitation))
        {
            throw new RuleException("This is not a valid invitation.");
        }

        Directory.CreateDirectory(this.joined);
        var known = Read(this.joined, false).Select(c => c.Path).FirstOrDefault(p => InvitationOf(p)?.Secret == invitation.Secret);
        var cache = CampaignStore.Open(known ?? Path.Combine(this.joined, Ids.New() + CampaignStore.Extension));
        cache.SetSetting(InvitationSetting, invitation.ToString());
        return new RemoteSession(cache, identity, invitation);
    }

    public RemoteSession Rejoin(string path, PlayerIdentity identity) =>
        this.Join(InvitationOf(path)?.ToString() ?? throw new RuleException("The invitation of this campaign is missing. Ask for a new one."), identity);

    // Kept in the backup folder, so a wrong click never costs a campaign.
    public void Remove(string path)
    {
        Directory.CreateDirectory(this.BackupFolder);
        SqliteConnection.ClearAllPools();
        File.Move(path, Path.Combine(this.BackupFolder, "removed-" + Path.GetFileName(path)), true);
    }

    public string Import(string path)
    {
        Directory.CreateDirectory(this.own);
        var target = Path.Combine(this.own, Ids.New() + CampaignStore.Extension);
        File.Copy(path, target);
        if (!IsCampaign(target))
        {
            SqliteConnection.ClearAllPools();
            File.Delete(target);
            throw new RuleException("This file does not contain a campaign.");
        }

        return target;
    }

    // A document without a type is reported as NotSupportedException.
    private static bool IsDamage(Exception exception) => exception is SqliteException or JsonException or NotSupportedException or IOException or UnauthorizedAccessException;

    private static bool IsCampaign(string path)
    {
        try
        {
            using var store = CampaignStore.Open(path);
            return store.Load().Get<CampaignInfo>(CampaignInfo.FixedId) is not null;
        }
        catch (Exception exception) when (IsDamage(exception))
        {
            return false;
        }
    }

    private static Invitation? InvitationOf(string path)
    {
        using var store = CampaignStore.Open(path);
        return Invitation.TryParse(store.GetSetting(InvitationSetting), out var invitation) ? invitation : null;
    }

    private static IEnumerable<CampaignFile> Read(string folder, bool isOwn)
    {
        if (!Directory.Exists(folder))
        {
            yield break;
        }

        foreach (var path in Directory.EnumerateFiles(folder, "*" + CampaignStore.Extension))
        {
            if (Describe(path, isOwn) is { } file)
            {
                yield return file;
            }
        }
    }

    private static CampaignFile? Describe(string path, bool isOwn)
    {
        try
        {
            using var store = CampaignStore.Open(path);
            var info = store.Load().Info;
            var name = info.Name.Length > 0 || isOwn ? info.Name : InvitationOf(path)?.CampaignName ?? "Campaign";
            return new CampaignFile(path, name, isOwn, info.PackId, info.Theme, File.GetLastWriteTimeUtc(path));
        }
        catch (Exception exception) when (IsDamage(exception))
        {
            return null;
        }
    }
}
