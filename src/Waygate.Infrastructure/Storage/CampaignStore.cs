using System.Globalization;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;
using Waygate.Infrastructure.Storage.Disk;

namespace Waygate.Infrastructure.Storage;

// One campaign folder with one of its playthroughs. Every document is a text file people can read and change.
public sealed class CampaignStore : IDisposable
{
    public const string Extension = ".waygate";
    public const string PlaythroughFolder = "playthroughs";
    public const string FirstPlaythrough = "Playthrough 1";

    private const string InfoFile = "campaign.yaml";
    private const string StartFolder = "start";
    private const string SystemFolder = "system";
    private const string RemovedPictures = "system/removed";
    private const int KeptBackups = 10;

    private readonly Lock gate = new();
    private readonly DiskFolder disk;
    private readonly FileStream guard;
    private readonly DocumentFiles files;
    private readonly History history;
    private readonly DiskWatcher watcher;

    private CampaignStore(string path, string playthrough)
    {
        this.Path = path;
        this.Playthrough = playthrough;
        var home = $"{PlaythroughFolder}/{playthrough}";
        this.disk = new DiskFolder(path);
        if (!Directory.Exists(this.disk.FullPath($"{home}/{SystemFolder}")))
        {
            foreach (var (file, _) in this.disk.Files(StartFolder).ToList())
            {
                this.disk.Copy(file, home + file[StartFolder.Length..]);
            }
        }

        Directory.CreateDirectory(this.disk.FullPath($"{home}/{SystemFolder}"));
        Directory.CreateDirectory(this.disk.FullPath(SystemFolder));
        this.guard = Reserve(this.disk.FullPath($"{SystemFolder}/open.lock"));
        try
        {
            this.history = new History(this.disk, $"{home}/{SystemFolder}");
            this.files = new DocumentFiles(this.disk, home, RemovedPictures);
            this.files.Scan();
            if (this.history.Interrupted() is { } revision)
            {
                this.Write(revision);
            }
        }
        catch
        {
            this.guard.Dispose();
            throw;
        }

        this.watcher = new DiskWatcher(path);
        this.watcher.Touched += (_, _) => this.Touched?.Invoke(this, EventArgs.Empty);
    }

    // Something in the folder changed, maybe by Waygate itself.
    public event EventHandler? Touched;

    public string Path { get; }

    public string Playthrough { get; }

    public IReadOnlyList<DiskIssue> Issues
    {
        get
        {
            lock (this.gate)
            {
                return this.files.Issues;
            }
        }
    }

    public static CampaignStore Open(string path, string? playthrough = null, string firstName = FirstPlaythrough)
    {
        Directory.CreateDirectory(path);
        return new CampaignStore(path, playthrough ?? Playthroughs(path).Select(p => p.Name).FirstOrDefault() ?? firstName);
    }

    // The one played last comes first.
    public static IReadOnlyList<PlaythroughFile> Playthroughs(string path)
    {
        var folder = new DirectoryInfo(System.IO.Path.Combine(path, PlaythroughFolder));
        return !folder.Exists ? [] : [.. folder.EnumerateDirectories().Select(Describe).OrderByDescending(p => p.PlayedAt)];
    }

    public static CampaignInfo ReadInfo(string path)
    {
        var disk = new DiskFolder(path);
        return (CampaignInfo)WaygateYaml.ToDocument(YamlReader.Read(disk.ReadText(InfoFile)), typeof(CampaignInfo), out _);
    }

    public static bool IsCampaign(string path) => File.Exists(System.IO.Path.Combine(path, InfoFile));

    public static string? ReadSetting(string path, string name)
    {
        var folder = new DiskFolder(path);
        return Playthroughs(path).Select(p => SettingFile(p.Name, name)).Where(folder.Exists).Select(folder.ReadText).FirstOrDefault();
    }

    public CampaignState Load()
    {
        lock (this.gate)
        {
            return CampaignState.From(this.files.Documents.Values, this.history.Last);
        }
    }

    public void Append(Revision revision)
    {
        ArgumentNullException.ThrowIfNull(revision);
        lock (this.gate)
        {
            this.history.Announce(revision);
            this.Write(revision);
        }
    }

    // What somebody changed in the files since the last look, as documents.
    public DiskChanges ReadChanges()
    {
        lock (this.gate)
        {
            return this.files.ReadChanges();
        }
    }

    public Revision? LastUndoable()
    {
        lock (this.gate)
        {
            return this.history.LastUndoable();
        }
    }

    // Used by players' copies, where the hub's documents simply replace the cached ones.
    public void Replace(IEnumerable<Document> documents)
    {
        ArgumentNullException.ThrowIfNull(documents);
        lock (this.gate)
        {
            this.files.Replace([.. documents]);
        }
    }

    public void Merge(IEnumerable<Document> changed, IEnumerable<string> removed)
    {
        ArgumentNullException.ThrowIfNull(changed);
        ArgumentNullException.ThrowIfNull(removed);
        lock (this.gate)
        {
            this.files.Write([.. changed.Select(d => KeyValuePair.Create(d.Id, (Document?)d)), .. removed.Select(id => KeyValuePair.Create(id, (Document?)null))]);
        }
    }

    // From now on every new playthrough begins with today's heroes and what they know.
    public void KeepAsStart()
    {
        lock (this.gate)
        {
            foreach (var (file, _) in this.disk.Files(StartFolder).ToList())
            {
                this.disk.Delete(file);
            }

            this.files.CopyBeginning(StartFolder);
        }
    }

    public void PutPicture(string hash, string mediaType, byte[] content)
    {
        lock (this.gate)
        {
            this.files.PutPicture(hash, mediaType, content);
        }
    }

    public PictureContent? GetPicture(string hash)
    {
        lock (this.gate)
        {
            return this.files.GetPicture(hash);
        }
    }

    public string? GetSetting(string name)
    {
        lock (this.gate)
        {
            var file = SettingFile(this.Playthrough, name);
            return this.disk.Exists(file) ? this.disk.ReadText(file) : null;
        }
    }

    public void SetSetting(string name, string value)
    {
        lock (this.gate)
        {
            this.disk.WriteText(SettingFile(this.Playthrough, name), value);
        }
    }

    public string BackUp(string folder, DateTimeOffset now)
    {
        Directory.CreateDirectory(folder);
        var name = System.IO.Path.GetFileName(this.Path);
        var target = System.IO.Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"{name}-{now:yyyyMMdd-HHmmss}{Extension}"));
        this.CopyTo(target);
        foreach (var old in Directory.EnumerateFiles(folder, $"{name}-????????-??????{Extension}").OrderDescending(StringComparer.Ordinal).Skip(KeptBackups))
        {
            File.Delete(old);
        }

        return target;
    }

    public void CopyTo(string path, bool withPlaythroughs = true)
    {
        lock (this.gate)
        {
            CampaignArchive.Pack(this.Path, path, withPlaythroughs);
        }
    }

    public void Dispose()
    {
        this.watcher.Dispose();
        this.guard.Dispose();
    }

    private static string SettingFile(string playthrough, string name) => $"{PlaythroughFolder}/{playthrough}/{SystemFolder}/{name}.txt";

    private static PlaythroughFile Describe(DirectoryInfo folder)
    {
        var characters = new DirectoryInfo(System.IO.Path.Combine(folder.FullName, "characters"));
        var history = new FileInfo(System.IO.Path.Combine(folder.FullName, SystemFolder, History.FileName));
        return new PlaythroughFile(
            folder.Name,
            history.Exists ? history.LastWriteTimeUtc : folder.LastWriteTimeUtc,
            characters.Exists ? [.. characters.EnumerateFiles("*" + DocumentPlace.Extension).Select(f => System.IO.Path.GetFileNameWithoutExtension(f.Name)).Order(StringComparer.CurrentCulture)] : []);
    }

    private static FileStream Reserve(string file)
    {
        try
        {
            return new FileStream(file, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException exception)
        {
            throw new RuleException("This campaign is already open in another window.", exception);
        }
    }

    private void Write(Revision revision)
    {
        try
        {
            this.files.Write([.. revision.Changes.Select(c => KeyValuePair.Create(c.DocumentId, c.After))]);
            this.history.Append(revision);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // All or nothing: what was written so far goes back.
            this.files.Write([.. revision.Changes.Select(c => KeyValuePair.Create(c.DocumentId, c.Before))]);
            this.history.Forget();
            throw;
        }
    }
}
