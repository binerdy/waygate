namespace Waygate.Infrastructure.Storage.Disk;

// Virus scanners and cloud folders hold a file for a moment right after it was written.
internal static class Patience
{
    // Together about 1.4 seconds; busy computers need more than a few hundred milliseconds.
    private const int Attempts = 14;

    public static void MoveFolder(string from, string to) => Try(
        () =>
        {
            Directory.Move(from, to);
            return true;
        });

    public static void DeleteFolder(string path) => Try(
        () =>
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }

            return true;
        });

    public static T Try<T>(Func<T> action)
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
