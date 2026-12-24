using System.Text.Json.Nodes;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;

namespace Waygate.Infrastructure.Storage.Disk;

// Keeps documents and files the same. Not thread-safe: the store holds the lock.
internal sealed class DocumentFiles
{
    private const string InfoFile = "campaign" + DocumentPlace.Extension;

    private static readonly Dictionary<Type, string> FixedIds = new() { [typeof(CampaignInfo)] = CampaignInfo.FixedId, [typeof(Scene)] = Scene.FixedId };

    private readonly DiskFolder disk;
    private readonly string home;
    private readonly PictureFiles pictures;
    private readonly LogFile log;
    private readonly PlaythroughParts parts;
    private readonly Dictionary<string, Document> current = [];
    private readonly Dictionary<string, TrackedFile> files = [];
    private readonly Dictionary<string, (DiskIssue Issue, FileStamp? Stamp)> problems = [with(StringComparer.OrdinalIgnoreCase)];

    public DocumentFiles(DiskFolder disk, string home, string removedPictures)
    {
        this.disk = disk;
        this.home = home;
        this.pictures = new PictureFiles(disk, removedPictures);
        this.log = new LogFile(disk, $"{home}/log{DocumentPlace.Extension}", this.NameOf);
        this.parts = new PlaythroughParts(disk, home, this.NameOf);
    }

    public IReadOnlyDictionary<string, Document> Documents => this.current;

    public IReadOnlyList<DiskIssue> Issues => [.. this.problems.Values.Select(i => i.Issue)];

    public void Scan()
    {
        var found = this.ReadChanges();
        this.Write([.. found.Changed.Select(d => KeyValuePair.Create(d.Id, (Document?)d))]);
    }

    public DiskChanges ReadChanges()
    {
        // Without this file the whole folder was probably moved away, not emptied.
        if (this.current.Count > 0 && !this.disk.Exists(InfoFile) && this.files.ContainsKey(CampaignInfo.FixedId))
        {
            return new DiskChanges([], []);
        }

        var present = this.Present();
        foreach (var path in this.problems.Keys.Where(p => !this.disk.Exists(p)).ToList())
        {
            this.problems.Remove(path);
        }

        var gone = this.files.Where(f => !present.ContainsKey(f.Value.Path)).Select(f => f.Key).ToHashSet();
        var parsed = this.Parse(present);
        this.Identify(parsed, gone);
        var names = new NameIndex();
        foreach (var document in this.current.Values.Where(d => !gone.Contains(d.Id)))
        {
            names.Add(document);
        }

        foreach (var fields in parsed.Select(f => f.Fields))
        {
            names.Add((string)fields["id"]!, (fields["name"] ?? fields["title"])?.ToString());
        }

        this.parts.Read(names, this.Report);
        var changed = parsed.Select(f => this.Take(f, names)).OfType<Document>().ToDictionary(d => d.Id);
        foreach (var picture in this.pictures.Discover(this.files, [.. this.current.Values.OfType<Picture>().Where(p => !gone.Contains(p.Id)).Concat(changed.Values.OfType<Picture>())], this.Report))
        {
            changed[picture.Id] = picture;
        }

        foreach (var document in this.current.Values.Where(d => !gone.Contains(d.Id) && !changed.ContainsKey(d.Id)).ToList())
        {
            var complete = this.parts.Complete(document);
            if (!ReferenceEquals(complete, document))
            {
                changed[document.Id] = complete;
            }
        }

        this.ReadLog(changed, gone);
        foreach (var id in gone)
        {
            this.files.Remove(id);
        }

        return new DiskChanges([.. changed.Values], [.. gone]);
    }

    public void Write(IReadOnlyList<KeyValuePair<string, Document?>> changes)
    {
        var before = changes.Select(c => this.current.GetValueOrDefault(c.Key)).ToList();
        foreach (var (id, document) in changes)
        {
            if (document is null)
            {
                this.current.Remove(id);
            }
            else
            {
                this.current[id] = document;
            }
        }

        foreach (var ((id, document), old) in changes.Zip(before))
        {
            switch (document ?? old)
            {
                case null: break;
                case LogEntry when document is null: this.log.Remove(id); break;
                case LogEntry entry: this.log.Put(entry); break;
                case var _ when document is null: this.Delete(id); break;
                default: this.Save(document); break;
            }
        }

        if (changes.Select(c => c.Value).Concat(before).Any(d => d is CatalogEntry or GameMap or Character))
        {
            this.parts.Write(this.current);
        }

        this.log.Flush();
    }

    public void Replace(IReadOnlyList<Document> all)
    {
        this.problems.Clear();
        foreach (var (id, file) in this.files.Where(f => this.disk.StampOf(f.Value.Path) != f.Value.Stamp).ToList())
        {
            this.files[id] = file with { Json = string.Empty };
        }

        if (this.log.IsTouched)
        {
            this.log.Read(_ => { });
        }

        var ids = all.Select(d => d.Id).ToHashSet();
        this.Write([.. all.Select(d => KeyValuePair.Create(d.Id, (Document?)d)), .. this.current.Keys.Where(id => !ids.Contains(id)).Select(id => KeyValuePair.Create(id, (Document?)null))]);
        var known = this.files.Values.Select(f => f.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var path in this.Present().Keys.Where(p => !known.Contains(p)))
        {
            this.disk.Delete(path);
        }
    }

    public void CopyBeginning(string folder)
    {
        foreach (var hero in this.current.Values.OfType<Character>().Where(c => c.IsActive && this.files.ContainsKey(c.Id)))
        {
            this.disk.WriteText($"{folder}{this.files[hero.Id].Path[this.home.Length..]}", YamlWriter.Write(WaygateYaml.ToNode(hero with { MemberId = null }), this.NameOf));
        }

        this.parts.CopyTo(folder);
    }

    public void PutPicture(string hash, string mediaType, byte[] content) => this.pictures.Put(hash, mediaType, content, this.files.GetValueOrDefault(hash)?.Path);

    public PictureContent? GetPicture(string hash) => this.pictures.Get(hash, (this.current.GetValueOrDefault(hash) as Picture)?.MediaType);

    private static int CountIds(JsonNode? node) => node switch
    {
        JsonObject map => map.Sum(p => (p.Key == "id" ? 1 : 0) + CountIds(p.Value)),
        JsonArray list => list.Sum(CountIds),
        _ => 0,
    };

    private string? NameOf(string id) => DocumentPlace.NameOf(this.current.GetValueOrDefault(id));

    private void Report(string path, UnreadableFileException exception) => this.problems[path] = (new DiskIssue(path, exception.Line, exception.Message), this.disk.StampOf(path));

    private Dictionary<string, (FileStamp Stamp, Type Type)> Present()
    {
        var found = new Dictionary<string, (FileStamp Stamp, Type Type)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (file, type) in DocumentPlace.SingleFiles(this.home))
        {
            if (this.disk.StampOf(file) is { } stamp)
            {
                found[file] = (stamp, type);
            }
        }

        foreach (var (folder, type) in DocumentPlace.Folders(this.home))
        {
            foreach (var (path, stamp) in this.disk.Files(folder).Where(f => f.Path.EndsWith(DocumentPlace.Extension, StringComparison.OrdinalIgnoreCase)))
            {
                found[path] = (stamp, type);
            }
        }

        return found;
    }

    private List<ParsedFile> Parse(Dictionary<string, (FileStamp Stamp, Type Type)> present)
    {
        var known = this.files.Values.ToDictionary(f => f.Path, f => f.Stamp, StringComparer.OrdinalIgnoreCase);
        var parsed = new List<ParsedFile>();
        foreach (var (path, (stamp, type)) in present)
        {
            if ((known.TryGetValue(path, out var seen) && seen == stamp) || (this.problems.TryGetValue(path, out var issue) && issue.Stamp == stamp))
            {
                continue;
            }

            this.problems.Remove(path);
            try
            {
                var text = YamlReader.Read(this.disk.ReadText(path));
                parsed.Add(text.Root is JsonObject ? new ParsedFile(path, stamp, type, text) : throw new UnreadableFileException("The file is empty or does not contain fields like \"name: …\".", 1));
            }
            catch (UnreadableFileException exception)
            {
                this.Report(path, exception);
            }
        }

        return parsed;
    }

    private void Identify(List<ParsedFile> parsed, HashSet<string> gone)
    {
        var owners = this.files.Where(f => !gone.Contains(f.Key)).ToDictionary(f => f.Key, f => f.Value.Path);

        // The file with the shorter name is the original, the other one a copy that becomes something of its own.
        foreach (var file in parsed.OrderBy(f => f.Path.Length).ThenBy(f => f.Path, StringComparer.Ordinal))
        {
            var id = FixedIds.GetValueOrDefault(file.Type) ?? file.Fields["id"]?.ToString();
            if (string.IsNullOrWhiteSpace(id) || (owners.TryGetValue(id, out var owner) && !string.Equals(owner, file.Path, StringComparison.OrdinalIgnoreCase)))
            {
                id = Ids.New();
                file.IsCompleted = true;
            }

            file.Fields["id"] = id;
            owners[id] = file.Path;
            gone.Remove(id);
        }
    }

    private Document? Take(ParsedFile file, NameIndex names)
    {
        try
        {
            file.IsCompleted |= names.Resolve(file.Fields);
            if (file.Type == typeof(CatalogEntry) && file.Fields["kind"] is null && file.Path.Split('/') is [_, var kind, _, ..])
            {
                file.Fields["kind"] = kind;
            }

            var document = WaygateYaml.ToDocument(file.Text, file.Type, out var unknown);
            if (unknown is not null)
            {
                this.Report(file.Path, new UnreadableFileException($"The field \"{unknown[(unknown.LastIndexOf('.', StringComparison.Ordinal) + 1)..]}\" is unknown and is ignored.", file.Text.LineOf(unknown)));
            }

            var node = WaygateYaml.ToNode(PlaythroughParts.WithoutParts(document, this.current));
            var json = node.ToJsonString();
            this.files[document.Id] = new TrackedFile(file.Path, file.IsCompleted || CountIds(node) != CountIds(file.Fields) ? string.Empty : json, file.Stamp);
            var known = this.current.GetValueOrDefault(document.Id);
            var isSame = known is not null && WaygateYaml.ToNode(PlaythroughParts.WithoutParts(known, this.current)).ToJsonString() == json;
            return isSame ? null : this.parts.Complete(document);
        }
        catch (UnreadableFileException exception)
        {
            this.Report(file.Path, exception);
            return null;
        }
    }

    private void ReadLog(Dictionary<string, Document> changed, HashSet<string> gone)
    {
        if (!this.log.IsTouched)
        {
            return;
        }

        this.problems.Remove(this.log.Path);
        var before = this.current.Values.OfType<LogEntry>().ToDictionary(e => e.Id);
        foreach (var entry in this.log.Read(e => this.Report(this.log.Path, e)))
        {
            if (!before.Remove(entry.Id, out var known) || WaygateYaml.ToNode(known).ToJsonString() != WaygateYaml.ToNode(entry).ToJsonString())
            {
                changed[entry.Id] = entry;
            }
        }

        gone.UnionWith(before.Keys);
    }

    private void Save(Document document)
    {
        var node = WaygateYaml.ToNode(PlaythroughParts.WithoutParts(document, this.current));
        var json = node.ToJsonString();
        var known = this.files.GetValueOrDefault(document.Id);
        if (known is not null && known.Json == json)
        {
            return;
        }

        var path = this.PathFor(document, known?.Path);
        if (this.problems.Remove(path, out var issue) && issue.Stamp == this.disk.StampOf(path) && known?.Stamp != issue.Stamp)
        {
            this.disk.Move(path, path + ".broken");
        }

        var stamp = this.disk.WriteText(path, YamlWriter.Write(node, this.NameOf));
        this.files[document.Id] = new TrackedFile(path, json, stamp);
        if (known is not null && known.Path != path)
        {
            // On systems that ignore case, a name that only changed its case is still the same file.
            if (!string.Equals(known.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                this.disk.Delete(known.Path);
            }

            this.problems.Remove(known.Path);
        }

        if (document is Picture picture)
        {
            this.pictures.Follow(picture, path);
        }
    }

    private void Delete(string id)
    {
        if (this.files.Remove(id, out var file))
        {
            this.disk.Delete(file.Path);
            this.problems.Remove(file.Path);
        }

        this.pictures.SetAside(id);
    }

    private string PathFor(Document document, string? current)
    {
        var place = DocumentPlace.Of(document, this.home);
        var folder = place.Folder.Length > 0 ? place.Folder + "/" : string.Empty;
        if (current is not null && Path.GetDirectoryName(current)!.Replace('\\', '/') == place.Folder && FileNames.IsNumbered(Path.GetFileNameWithoutExtension(current), place.Name))
        {
            return current;
        }

        var taken = this.files.Where(f => f.Key != document.Id).Select(f => f.Value.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var number = 1;
        while (true)
        {
            var path = number == 1 ? $"{folder}{place.Name}{DocumentPlace.Extension}" : $"{folder}{place.Name} ({number}){DocumentPlace.Extension}";
            var isOwn = string.Equals(path, current, StringComparison.OrdinalIgnoreCase);
            if (!taken.Contains(path) && (isOwn || !this.disk.Exists(path) || place.Folder.Length == 0))
            {
                return path;
            }

            number++;
        }
    }
}
