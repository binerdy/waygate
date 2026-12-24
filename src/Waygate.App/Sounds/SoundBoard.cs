using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Waygate.App.Sounds;

public sealed partial class SoundBoard(string folder)
{
    private const uint Async = 0x1;
    private const uint NoDefault = 0x2;
    private const uint FromFile = 0x20000;

    private readonly HashSet<SoundKind> written = [];

    public bool IsOn { get; set; } = true;

    public void Play(SoundKind kind)
    {
        if (!this.IsOn)
        {
            return;
        }

        try
        {
            Start(this.FileFor(kind));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            // A computer without a player stays silent instead of failing on every throw.
            this.IsOn = false;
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

    private string FileFor(SoundKind kind)
    {
        var path = Path.Combine(folder, $"{kind}.wav");
        if (this.written.Add(kind))
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(path, SoundSynth.Create(kind));
        }

        return path;
    }
}
