using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Waygate.App.Sounds;

public sealed partial class SoundBoard(string folder)
{
    private const uint Async = 0x1;
    private const uint NoDefault = 0x2;
    private const uint FromFile = 0x20000;

    private readonly ConcurrentDictionary<(SoundKind Kind, string ThemeId), Lazy<string>> written = new();

    public bool IsOn { get; set; } = true;

    public void Play(SoundKind kind, string themeId)
    {
        if (this.IsOn)
        {
            _ = Task.Run(() => this.PlayNow(kind, themeId));
        }
    }

    [LibraryImport("winmm.dll", EntryPoint = "PlaySoundW", StringMarshalling = StringMarshalling.Utf16)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PlaySound(string file, nint module, uint flags);

    private static void Start(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            _ = PlaySound(path, 0, Async | NoDefault | FromFile);
            return;
        }

        using var player = Process.Start(new ProcessStartInfo(OperatingSystem.IsMacOS() ? "/usr/bin/afplay" : "paplay", [path]) { UseShellExecute = false });
    }

    private void PlayNow(SoundKind kind, string themeId)
    {
        try
        {
            Start(this.written.GetOrAdd((kind, themeId), k => new Lazy<string>(() => this.Write(k.Kind, k.ThemeId))).Value);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            // A computer without a player stays silent instead of failing on every throw.
            this.IsOn = false;
        }
    }

    private string Write(SoundKind kind, string themeId)
    {
        var path = Path.Combine(folder, $"{themeId}-{kind}.wav");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(path, SoundSynth.Create(kind, themeId));
        return path;
    }
}
