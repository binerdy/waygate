using System.Text;

namespace Waygate.Infrastructure.Storage.Disk;

// Paths are relative and use forward slashes. A file is replaced as a whole, so nobody ever reads half of one.
internal sealed class DiskFolder(string root)
{
    private const int Attempts = 6;
    private const string Unfinished = ".new~";

    private static readonly UTF8Encoding Utf8 = new(false);

    public string FullPath(string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));

    public bool Exists(string path) => File.Exists(this.FullPath(path));

    public string ReadText(string path) => Patiently(() => File.ReadAllText(this.FullPath(path)).ReplaceLineEndings("\n"));

    public byte[] ReadBytes(string path) => Patiently(() => File.ReadAllBytes(this.FullPath(path)));

    // Notepad of older systems only knows Windows line endings.
    public FileStamp WriteText(string path, string text) => this.WriteBytes(path, Utf8.GetBytes(OperatingSystem.IsWindows() ? text.ReplaceLineEndings("\r\n") : text));

    public FileStamp WriteBytes(string path, byte[] content)
    {
        var target = this.FullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var temporary = target + Unfinished;
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            stream.Write(content);
        }

        return Patiently(() =>
        {
            File.Move(temporary, target, true);
            return this.StampOf(path)!.Value;
        });
    }

    public FileStamp AppendText(string path, string text)
    {
        var target = this.FullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        return Patiently(() =>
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
            Patiently(() =>
            {
                File.Move(this.FullPath(from), this.FullPath(to), true);
                return true;
            });
        }
    }

    public void Delete(string path) => Patiently(() =>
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

    // Virus scanners and cloud folders hold a file for a moment right after it was written.
    private static T Patiently<T>(Func<T> action)
    {
        var attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                return action();
            }
            catch (Exception exception) when (attempt < Attempts && exception is IOException or UnauthorizedAccessException && exception is not FileNotFoundException and not DirectoryNotFoundException)
            {
                Thread.Sleep(15 * attempt);
            }
        }
    }
}
