using System.Text.Json;
using Waygate.Core;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Storage.Disk;

// What undo needs. A change is announced before the files are touched and finished if Waygate was stopped in between.
internal sealed class History
{
    public const string FileName = "history.jsonl";

    private const int Kept = 200;

    private readonly DiskFolder disk;
    private readonly string file;
    private readonly string announced;
    private readonly List<Revision> revisions = [];

    public History(DiskFolder disk, string folder)
    {
        this.disk = disk;
        this.file = $"{folder}/{FileName}";
        this.announced = $"{folder}/unfinished.json";
        if (!disk.Exists(this.file))
        {
            return;
        }

        var lines = disk.ReadText(this.file).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        this.revisions.AddRange(lines.TakeLast(Kept).Select(Parse).OfType<Revision>());
        if (lines.Length > 2 * Kept)
        {
            disk.WriteText(this.file, string.Concat(this.revisions.Select(r => Line(r) + "\n")));
        }
    }

    public long Last => this.revisions is [.., var last] ? last.Number : 0;

    public Revision? Interrupted()
    {
        if (!this.disk.Exists(this.announced))
        {
            return null;
        }

        var revision = Parse(this.disk.ReadText(this.announced));
        if (revision is null || revision.Number <= this.Last)
        {
            this.Forget();
            return null;
        }

        return revision;
    }

    public Revision? LastUndoable()
    {
        var undone = this.revisions.Select(r => r.Undoes).OfType<long>().ToHashSet();
        return this.revisions.FindLast(r => r is { IsUndoable: true, Undoes: null } && !undone.Contains(r.Number));
    }

    public void Announce(Revision revision) => this.disk.WriteText(this.announced, Line(revision));

    public void Append(Revision revision)
    {
        this.disk.AppendText(this.file, Line(revision) + "\n");
        this.revisions.Add(revision);
        this.Forget();
    }

    public void Forget() => this.disk.Delete(this.announced);

    private static string Line(Revision revision) => JsonSerializer.Serialize(revision, WaygateJson.Options);

    // The last line can be cut off after a power failure; undo then starts with the one before.
    private static Revision? Parse(string line)
    {
        try
        {
            return JsonSerializer.Deserialize<Revision>(line, WaygateJson.Options);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            return null;
        }
    }
}
