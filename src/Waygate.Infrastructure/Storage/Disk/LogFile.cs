using System.Text.Json.Nodes;
using Waygate.Core.Campaigns;

namespace Waygate.Infrastructure.Storage.Disk;

// The log only grows most of the time, so new lines go to the end of the file.
internal sealed class LogFile(DiskFolder disk, string path, Func<string, string?> nameOf)
{
    private readonly List<LogEntry> entries = [];
    private readonly List<LogEntry> fresh = [];
    private FileStamp? stamp;
    private bool isRewritten;

    public string Path => path;

    public bool IsTouched => disk.StampOf(path) != this.stamp;

    public void Put(LogEntry entry)
    {
        var known = this.entries.FindIndex(e => e.Id == entry.Id);
        if (known >= 0)
        {
            this.isRewritten |= !ReferenceEquals(this.entries[known], entry);
            this.entries[known] = entry;
            return;
        }

        this.entries.Add(entry);
        this.fresh.Add(entry);
    }

    public void Remove(string id) => this.isRewritten |= this.entries.RemoveAll(e => e.Id == id) > 0;

    public void Flush()
    {
        if (this.isRewritten)
        {
            this.entries.Sort((a, b) => a.At.CompareTo(b.At));
            this.stamp = disk.WriteText(path, string.Concat(this.entries.Select(this.Text)));
        }
        else if (this.fresh.Count > 0)
        {
            this.stamp = disk.AppendText(path, string.Concat(this.fresh.Select(this.Text)));
        }

        this.fresh.Clear();
        this.isRewritten = false;
    }

    // Returns the entries that could be read; the others are reported and stay out.
    public IReadOnlyList<LogEntry> Read(Action<UnreadableFileException> report)
    {
        this.stamp = disk.StampOf(path);
        this.entries.Clear();
        this.entries.AddRange(this.stamp is null ? [] : Parse(disk.ReadText(path), report));
        return [.. this.entries];
    }

    private static List<LogEntry> Parse(string text, Action<UnreadableFileException> report)
    {
        try
        {
            return Items(text);
        }
        catch (UnreadableFileException)
        {
            return OneByOne(text, report);
        }
    }

    private static List<LogEntry> OneByOne(string text, Action<UnreadableFileException> report)
    {
        var lines = text.Split('\n');
        var starts = lines.Index().Where(l => l.Item.StartsWith("- ", StringComparison.Ordinal)).Select(l => l.Index).ToList();
        var found = new List<LogEntry>();
        foreach (var (index, start) in starts.Index())
        {
            var end = index + 1 < starts.Count ? starts[index + 1] : lines.Length;
            try
            {
                found.AddRange(Items(string.Join('\n', lines[start..end])));
            }
            catch (UnreadableFileException exception)
            {
                report(new UnreadableFileException(exception.Message, exception.Line + start));
            }
        }

        return found;
    }

    private static List<LogEntry> Items(string text)
    {
        var parsed = YamlReader.Read(text);
        return parsed.Root is null ? [] : WaygateYaml.To<List<LogEntry>>(parsed.Root, parsed.LineOf);
    }

    private string Text(LogEntry entry) => YamlWriter.Write(new JsonArray(WaygateYaml.ToNode(entry)), nameOf);
}
