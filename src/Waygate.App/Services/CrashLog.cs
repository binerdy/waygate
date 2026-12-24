namespace Waygate.App.Services;

public static class CrashLog
{
    public static void Write(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        try
        {
            Directory.CreateDirectory(AppServices.DataDirectory);
            File.AppendAllText(Path.Combine(AppServices.DataDirectory, "crash.log"), $"{TimeProvider.System.GetUtcNow():u} {exception}{Environment.NewLine}");
        }
        catch (IOException)
        {
            // Logging must never cause a second failure.
        }
    }
}
