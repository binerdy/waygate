using System.Text.Json;
using Microsoft.Data.Sqlite;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Rules;
using Waygate.Core.Table;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage.Disk;

namespace Waygate.Infrastructure.Storage;

// Own campaigns are the originals. Joined ones are copies of what the player may see.
public sealed class CampaignLibrary(string dataDirectory)
{
    private const string InvitationSetting = "invitation";

    private readonly string own = Path.Combine(dataDirectory, "campaigns");
    private readonly string joined = Path.Combine(dataDirectory, "joined");

    public Func<string> NameFirstPlaythrough { get; init; } = () => CampaignStore.FirstPlaythrough;

    public string BackupFolder => Path.Combine(dataDirectory, "backups");

    public static string NewPlaythrough(string path, string name)
    {
        var target = Free(Path.Combine(path, CampaignStore.PlaythroughFolder, FileNames.From(name, "Playthrough")), string.Empty);
        Directory.CreateDirectory(target);
        return Path.GetFileName(target);
    }

    public static void RenamePlaythrough(string path, string playthrough, string name)
    {
        var folder = Path.Combine(path, CampaignStore.PlaythroughFolder);
        var wanted = FileNames.From(name, "Playthrough");
        if (wanted != playthrough)
        {
            Patience.MoveFolder(Path.Combine(folder, playthrough), Free(Path.Combine(folder, wanted), string.Empty));
        }
    }

    public IReadOnlyList<CampaignFile> List()
    {
        this.ConvertOldFiles(this.own);
        this.ConvertOldFiles(this.joined);
        return [.. Read(this.own, true).Concat(Read(this.joined, false)).OrderByDescending(c => c.ChangedAt)];
    }

    public async Task<CampaignSession> CreateAsync(CampaignInfo info, RulePack pack)
    {
        ArgumentNullException.ThrowIfNull(info);
        var session = new CampaignSession(CampaignStore.Open(FreeFolder(this.own, info.Name), firstName: this.NameFirstPlaythrough()), pack, TimeProvider.System, backupFolder: this.BackupFolder);
        await session.SendAsync(new PutDocument(info, "Create the campaign"));
        CampaignGuide.PutInto(session.Store.Path);
        return session;
    }

    public CampaignSession Open(string path, IReadOnlyList<RulePack> packs, string? playthrough = null)
    {
        string packId;
        try
        {
            packId = CampaignStore.ReadInfo(path).PackId;
        }
        catch (Exception exception) when (IsDamage(exception))
        {
            throw new RuleException(Explain(exception), exception);
        }

        var pack = packs.FirstOrDefault(p => p.Id == packId) ?? throw new RuleException($"This campaign needs the rule pack \"{packId}\", which is not installed.");
        CampaignGuide.PutInto(path);
        return new CampaignSession(CampaignStore.Open(path, playthrough, this.NameFirstPlaythrough()), pack, TimeProvider.System, backupFolder: this.BackupFolder);
    }

    public RemoteSession Join(string invitationText, PlayerIdentity identity)
    {
        if (!Invitation.TryParse(invitationText, out var invitation))
        {
            throw new RuleException("This is not a valid invitation.");
        }

        var known = Folders(this.joined).FirstOrDefault(p => InvitationOf(p)?.Secret == invitation.Secret);
        var cache = CampaignStore.Open(known ?? FreeFolder(this.joined, invitation.CampaignName));
        cache.SetSetting(InvitationSetting, invitation.ToString());
        return new RemoteSession(cache, identity, invitation);
    }

    public RemoteSession Rejoin(string path, PlayerIdentity identity) =>
        this.Join(InvitationOf(path)?.ToString() ?? throw new RuleException("The invitation of this campaign is missing. Ask for a new one."), identity);

    // Kept in the backup folder, so a wrong click never costs a campaign.
    public void Remove(string path)
    {
        Directory.CreateDirectory(this.BackupFolder);
        CampaignArchive.Pack(path, Free(Path.Combine(this.BackupFolder, "removed-" + Path.GetFileName(path)), CampaignStore.Extension), true);
        Patience.DeleteFolder(path);
    }

    public string Import(string path)
    {
        var target = FreeFolder(this.own, Path.GetFileNameWithoutExtension(path));
        return Unpack(path, target) ? Named(target, CampaignStore.ReadInfo(target).Name) : throw new RuleException("This file does not contain a campaign.");
    }

    public void RemovePlaythrough(string path, string playthrough)
    {
        Directory.CreateDirectory(this.BackupFolder);
        CampaignArchive.Pack(path, Free(Path.Combine(this.BackupFolder, $"removed-{Path.GetFileName(path)}-{playthrough}"), CampaignStore.Extension), true);
        Patience.DeleteFolder(Path.Combine(path, CampaignStore.PlaythroughFolder, playthrough));
    }

    internal static bool Unpack(string path, string target)
    {
        try
        {
            if (LegacyCampaign.IsLegacy(path))
            {
                LegacyCampaign.Convert(path, target);
            }
            else if (CampaignArchive.IsArchive(path))
            {
                CampaignArchive.Unpack(path, target);
            }

            if (CampaignStore.IsCampaign(target) && CampaignStore.ReadInfo(target) is not null)
            {
                return true;
            }
        }
        catch (Exception exception) when (IsDamage(exception))
        {
            // Nothing of it may stay behind.
        }

        Patience.DeleteFolder(target);
        return false;
    }

    private static bool IsDamage(Exception exception) =>
        exception is SqliteException or JsonException or NotSupportedException or IOException or InvalidDataException or UnauthorizedAccessException or UnreadableFileException;

    private static string Explain(Exception exception) => exception is UnreadableFileException { Line: { } line } ? $"campaign.yaml, line {line}: {exception.Message}" : $"campaign.yaml: {exception.Message}";

    private static Invitation? InvitationOf(string path) => Invitation.TryParse(CampaignStore.ReadSetting(path, InvitationSetting), out var invitation) ? invitation : null;

    private static IEnumerable<string> Folders(string parent) => Directory.Exists(parent) ? Directory.EnumerateDirectories(parent) : [];

    private static string FreeFolder(string parent, string name)
    {
        Directory.CreateDirectory(parent);
        return Free(Path.Combine(parent, FileNames.From(name, "Campaign")), string.Empty);
    }

    private static string Free(string path, string extension)
    {
        var free = path + extension;
        var number = 1;
        while (Path.Exists(free))
        {
            number++;
            free = $"{path} ({number}){extension}";
        }

        return free;
    }

    private static string Named(string folder, string name)
    {
        var wanted = FileNames.From(name, "Campaign");
        if (FileNames.IsNumbered(Path.GetFileName(folder), wanted))
        {
            return folder;
        }

        var target = FreeFolder(Path.GetDirectoryName(folder)!, wanted);
        try
        {
            Patience.MoveFolder(folder, target);
            return target;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Somebody still holds one of the files. The campaign works under its first folder name as well.
            return folder;
        }
    }

    private static IEnumerable<CampaignFile> Read(string parent, bool isOwn) => Folders(parent).Select(f => Describe(f, isOwn)).OfType<CampaignFile>();

    private static CampaignFile? Describe(string path, bool isOwn)
    {
        var playthroughs = CampaignStore.Playthroughs(path);
        var changedAt = playthroughs.Select(p => p.PlayedAt).DefaultIfEmpty(Directory.GetLastWriteTimeUtc(path)).First();
        if (!CampaignStore.IsCampaign(path))
        {
            // A player who was never let in has the invitation only.
            return !isOwn && InvitationOf(path) is { } invitation ? new CampaignFile(path, invitation.CampaignName, false, "base", "tavern", changedAt, []) : null;
        }

        try
        {
            var info = CampaignStore.ReadInfo(path);
            return new CampaignFile(path, info.Name.Length > 0 ? info.Name : Path.GetFileName(path), isOwn, info.PackId, info.Theme, changedAt, playthroughs);
        }
        catch (Exception exception) when (IsDamage(exception))
        {
            return new CampaignFile(path, Path.GetFileName(path), isOwn, string.Empty, "tavern", changedAt, playthroughs, Explain(exception));
        }
    }

    private void ConvertOldFiles(string parent)
    {
        foreach (var file in Directory.Exists(parent) ? Directory.GetFiles(parent, "*" + CampaignStore.Extension) : [])
        {
            var target = FreeFolder(parent, Path.GetFileNameWithoutExtension(file));
            try
            {
                if (!LegacyCampaign.IsLegacy(file))
                {
                    continue;
                }

                LegacyCampaign.Convert(file, target);
                if (CampaignStore.IsCampaign(target))
                {
                    Named(target, CampaignStore.ReadInfo(target).Name);
                }

                Directory.CreateDirectory(this.BackupFolder);
                File.Move(file, Free(Path.Combine(this.BackupFolder, "old-" + Path.GetFileNameWithoutExtension(file)), CampaignStore.Extension));
            }
            catch (Exception exception) when (IsDamage(exception))
            {
                // The old file stays where it is, and nothing half converted appears in the list.
                Patience.DeleteFolder(target);
            }
        }
    }
}
