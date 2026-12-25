using System.Text;

namespace Waygate.Infrastructure.Storage.Disk;

// Paths are relative and use forward slashes. A file is replaced as a whole, so nobody ever reads half of one.
internal sealed class DiskFolder(string root)
{
    private const string Unfinished = ".new~";

    private static readonly UTF8Encoding Utf8 = new(false);

    public string FullPath(string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));

    public bool Exists(string path) => File.Exists(this.FullPath(path));

    public string ReadText(string path) => Patience.Try(() => File.ReadAllText(this.FullPath(path)).ReplaceLineEndings("\n"));

    public byte[] ReadBytes(string path) => Patience.Try(() => File.ReadAllBytes(this.FullPath(path)));

    // Notepad of older systems only knows Windows line endings.
    public FileStamp WriteText(string path, string text) => this.WriteBytes(path, Utf8.GetBytes(OperatingSystem.IsWindows() ? text.ReplaceLineEndings("\r\n") : text));

    public FileStamp WriteBytes(string path, byte[] content)
    {
        var target = this.FullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temporary = target + Unfinished;
        return Patience.Try(() =>
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
            {
                stream.Write(content);
            }

            File.Move(temporary, target, true);
            return this.StampOf(path)!.Value;
        });
    }

    public FileStamp AppendText(string path, string text)
    {
        var target = this.FullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        return Patience.Try(() =>
        {
            File.AppendAllText(target, OperatingSystem.IsWindows() ? text.ReplaceLineEndings("\r\n") : text, Utf8);
            return this.StampOf(path)!.Value;
        });
    }

    public void Copy(string from, string to)
    {
        if (this.Exists(from))
        {
            this.WriteBytes(to, this.ReadBytes(from));
        }
    }

    public void Move(string from, string to)
    {
        if (this.Exists(from))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(this.FullPath(to))!);
            Patience.Try(() =>
            {
                File.Move(this.FullPath(from), this.FullPath(to), true);
                return true;
            });
        }
    }

    public void Delete(string path) => Patience.Try(() =>
    {
        if (this.Exists(path))
        {
            File.Delete(this.FullPath(path));
        }

        return true;
    });

    public FileStamp? StampOf(string path) => new FileInfo(this.FullPath(path)) is { Exists: true } file ? new FileStamp(file.LastWriteTimeUtc, file.Length) : null;

    public IEnumerable<(string Path, FileStamp Stamp)> Files(string folder)
    {
        var start = new DirectoryInfo(this.FullPath(folder));
        return !start.Exists
            ? []
            : start.EnumerateFiles("*", SearchOption.AllDirectories)
                .Where(f => !f.Name.EndsWith(Unfinished, StringComparison.Ordinal))
                .Select(f => (Path.GetRelativePath(root, f.FullName).Replace('\\', '/'), new FileStamp(f.LastWriteTimeUtc, f.Length)))
                .OrderBy(f => f.Item1, StringComparer.Ordinal);
    }
}
