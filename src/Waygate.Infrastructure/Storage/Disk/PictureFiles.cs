using Waygate.Core;
using Waygate.Core.Catalog;

namespace Waygate.Infrastructure.Storage.Disk;

// Pictures are normal files next to a small text file with the same name.
internal sealed class PictureFiles(DiskFolder disk, string removed)
{
    private static readonly Dictionary<string, string> Extensions = new() { ["image/png"] = ".png", ["image/jpeg"] = ".jpg", ["image/gif"] = ".gif", ["image/webp"] = ".webp" };

    private readonly Dictionary<string, string> paths = [];
    private readonly Dictionary<string, FileStamp> seen = [with(StringComparer.OrdinalIgnoreCase)];

    public void Put(string hash, string mediaType, byte[] content, string? documentPath)
    {
        if (this.paths.TryGetValue(hash, out var known) && disk.Exists(known))
        {
            return;
        }

        var path = (documentPath is null ? $"{DocumentPlace.Pictures}/{hash}" : WithoutExtension(documentPath)) + Extensions.GetValueOrDefault(mediaType, ".png");
        this.seen[path] = disk.WriteBytes(path, content);
        this.paths[hash] = path;
    }

    public PictureContent? Get(string hash, string? mediaType) => this.paths.TryGetValue(hash, out var path) && disk.Exists(path)
        ? new PictureContent(mediaType ?? Extensions.FirstOrDefault(e => path.EndsWith(e.Value, StringComparison.OrdinalIgnoreCase)).Key ?? "image/png", disk.ReadBytes(path))
        : null;

    // Undo brings a removed picture back, so its file is only put aside.
    public void SetAside(string hash)
    {
        if (this.paths.Remove(hash, out var path))
        {
            disk.Move(path, $"{removed}/{hash}{Path.GetExtension(path)}");
        }
    }

    public void Follow(Picture picture, string documentPath)
    {
        var aside = $"{removed}/{picture.Id}{Extensions.GetValueOrDefault(picture.MediaType, ".png")}";
        var from = this.paths.GetValueOrDefault(picture.Id) ?? (disk.Exists(aside) ? aside : null);
        if (from is null)
        {
            return;
        }

        var to = WithoutExtension(documentPath) + Path.GetExtension(from);
        if (from != to)
        {
            disk.Move(from, to);
        }

        this.paths[picture.Id] = to;
        if (disk.StampOf(to) is { } stamp)
        {
            this.seen[to] = stamp;
        }
    }

    // Finds the file of every picture. One that nobody knows yet was put there by hand and becomes a picture of the campaign.
    public List<Picture> Discover(Dictionary<string, TrackedFile> files, IReadOnlyList<Picture> known, Action<string, UnreadableFileException> report)
    {
        var owners = known.Where(p => files.ContainsKey(p.Id)).ToDictionary(p => WithoutExtension(files[p.Id].Path), p => p.Id, StringComparer.OrdinalIgnoreCase);
        var ids = known.Select(p => p.Id).ToHashSet();
        var found = new List<Picture>();
        foreach (var (path, stamp) in disk.Files(DocumentPlace.Pictures).Where(f => Extensions.ContainsValue(Usual(f.Path))))
        {
            var name = WithoutExtension(path);
            var isHash = Path.GetFileName(name) is { Length: 64 } hash && hash.All(char.IsAsciiHexDigitLower);
            if ((owners.GetValueOrDefault(name) ?? (isHash ? Path.GetFileName(name) : null)) is { } id)
            {
                this.paths[id] = path;
                continue;
            }

            if (this.seen.TryGetValue(path, out var last) && last == stamp)
            {
                continue;
            }

            this.seen[path] = stamp;
            try
            {
                var picture = PictureFormat.Describe(disk.ReadBytes(path), Path.GetFileName(name));
                this.paths.TryAdd(picture.Id, path);
                if (ids.Add(picture.Id))
                {
                    found.Add(picture);
                }
            }
            catch (RuleException exception)
            {
                report(path, new UnreadableFileException(exception.Message, exception));
            }
        }

        return found;
    }

    private static string Usual(string path) => Path.GetExtension(path).ToUpperInvariant() switch { ".JPEG" or ".JPG" => ".jpg", ".PNG" => ".png", ".GIF" => ".gif", ".WEBP" => ".webp", _ => string.Empty };

    private static string WithoutExtension(string path) => path[..^Path.GetExtension(path).Length];
}
