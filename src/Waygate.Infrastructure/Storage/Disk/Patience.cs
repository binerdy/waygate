namespace Waygate.Infrastructure.Storage.Disk;

// Virus scanners and cloud folders hold a file for a moment right after it was written.
internal static class Patience
{
    private const int ForFiles = 6;

    // A folder is held as long as any of its files is.
    private const int ForFolders = 14;

    public static T Try<T>(Func<T> action) => Try(action, ForFiles);

    public static void MoveFolder(string from, string to) => Try(
        () =>
        {
            Directory.Move(from, to);
            return true;
        },
        ForFolders);

    public static void DeleteFolder(string path) => Try(
        () =>
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }

            return true;
        },
        ForFolders);

    private static T Try<T>(Func<T> action, int attempts)
    {
        var attempt = 0;
        while (true)
        {
            attempt++;
            try
            {
                return action();
            }
            catch (Exception exception) when (attempt < attempts && exception is IOException or UnauthorizedAccessException && exception is not FileNotFoundException and not DirectoryNotFoundException)
            {
                Thread.Sleep(15 * attempt);
            }
        }
    }
}
