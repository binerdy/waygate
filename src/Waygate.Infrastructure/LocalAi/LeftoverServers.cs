using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace Waygate.Infrastructure.LocalAi;

// After a crash of Waygate its programs would keep gigabytes of memory, so each leaves a note about who started it.
internal static class LeftoverServers
{
    private const string Ending = ".started";

    public static string Note(string runFolder, Process server)
    {
        var path = Path.Combine(runFolder, server.Id.ToString(CultureInfo.InvariantCulture) + Ending);
        File.WriteAllText(path, Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        return path;
    }

    public static void Stop(string runFolder, string programs)
    {
        if (!Directory.Exists(runFolder))
        {
            return;
        }

        var self = Path.GetFileName(Environment.ProcessPath);
        foreach (var note in Directory.GetFiles(runFolder, "*" + Ending))
        {
            var owner = int.TryParse(File.ReadAllText(note), CultureInfo.InvariantCulture, out var id) ? Find(id) : null;
            using (owner)
            {
                // Only the name counts: an AppImage runs from a new folder at every start.
                if (owner is not null && PathOf(owner) is { } running && Path.GetFileName(running) == self)
                {
                    continue;
                }
            }

            // Numbers of processes are reused, so only a program from our own folder is ended.
            using var server = int.TryParse(Path.GetFileNameWithoutExtension(note), CultureInfo.InvariantCulture, out var number) ? Find(number) : null;
            if (server is not null && PathOf(server)?.StartsWith(Path.GetFullPath(programs) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) == true)
            {
                server.Kill(true);
            }

            File.Delete(note);
        }
    }

    private static Process? Find(int id)
    {
        try
        {
            return Process.GetProcessById(id);
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static string? PathOf(Process process)
    {
        try
        {
            if (OperatingSystem.IsLinux())
            {
                // The main module is only the first file in memory there, which need not be the program.
                return File.ResolveLinkTarget(string.Create(CultureInfo.InvariantCulture, $"/proc/{process.Id}/exe"), false)?.FullName;
            }

            // Windows may answer with a short name such as PROGRA~1, which the full path resolves.
            return process.MainModule?.FileName is { } path ? Path.GetFullPath(path) : null;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
