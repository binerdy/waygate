namespace Waygate.Infrastructure.Storage.Disk;

public sealed class UnreadableFileException : Exception
{
    public UnreadableFileException()
    {
    }

    public UnreadableFileException(string message)
        : base(message)
    {
    }

    public UnreadableFileException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public UnreadableFileException(string message, int? line)
        : base(message) => this.Line = line;

    public int? Line { get; }
}
