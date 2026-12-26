namespace Waygate.Infrastructure.LocalAi;

// Keeps what a program said since its last start, up to a size that never matters.
internal sealed class LocalLog
{
    private const int MaxLength = 200_000;

    private readonly Lock gate = new();
    private int written;

    public LocalLog(string path)
    {
        this.Path = path;
        File.WriteAllText(path, string.Empty);
    }

    public string Path { get; }

    public void Write(string? line)
    {
        lock (this.gate)
        {
            if (line is null || this.written > MaxLength)
            {
                return;
            }

            this.written += line.Length;
            try
            {
                File.AppendAllText(this.Path, line + Environment.NewLine);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // A missing line is no reason to stop the program.
            }
        }
    }
}
