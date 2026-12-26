using System.Formats.Tar;
using System.IO.Compression;
using System.Text.Json;
using Waygate.Core;
using Waygate.Infrastructure.Hosting;
using Waygate.Infrastructure.Storage.Disk;

namespace Waygate.Infrastructure.LocalAi;

// Everything the local AI keeps on disk: programs, models and what is installed.
internal sealed class LocalAiFolder
{
    private const long Reserve = 1_000_000_000;

    private readonly string root;
    private readonly HttpClient http;
    private readonly IReadOnlyList<LocalModel> known;

    public LocalAiFolder(string root, HttpClient http, IReadOnlyList<LocalModel> known)
    {
        this.root = root;
        this.http = http;
        this.known = known;
        this.State = this.Load();
    }

    public LocalAiState State { get; private set; }

    public string RunFolder => Path.Combine(this.root, "run");

    public string ProgramsFolder => Path.Combine(this.root, "programs");

    private string StateFile => Path.Combine(this.root, "state.json");

    public string ProgramFolder(LocalUse use, string version) => Path.Combine(this.ProgramsFolder, use == LocalUse.Texts ? "llama.cpp" : "stable-diffusion.cpp", version);

    public string? FindProgram(LocalUse use, string version)
    {
        var folder = this.ProgramFolder(use, version);
        var name = (use == LocalUse.Texts ? "llama-server" : "sd-server") + (OperatingSystem.IsWindows() ? ".exe" : string.Empty);
        return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, name, SearchOption.AllDirectories).FirstOrDefault() : null;
    }

    public string ModelFile(LocalFile file) => Path.Combine(this.root, "models", file.Name);

    public bool Has(LocalFile file) => new FileInfo(this.ModelFile(file)) is { Exists: true } info && info.Length == file.Size;

    public LocalModel? ModelFor(LocalUse use) =>
        this.State.Programs.ContainsKey(use) && this.State.Models.TryGetValue(use, out var id) && this.known.FirstOrDefault(m => m.Id == id && m.Use == use) is { } model && model.Files.All(this.Has) ? model : null;

    public void Save(LocalAiState state)
    {
        Directory.CreateDirectory(this.root);
        var temporary = this.StateFile + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(state, WaygateJson.Options));
        Patience.Try(() =>
        {
            File.Move(temporary, this.StateFile, true);
            return true;
        });
        this.State = state;
    }

    public void CheckSpace(long wanted)
    {
        Directory.CreateDirectory(this.root);
        var free = new DriveInfo(Path.GetFullPath(this.root)).AvailableFreeSpace;
        if (free < wanted + Reserve)
        {
            throw new RuleException($"There is not enough space: {Gigabytes(wanted + Reserve)} GB are needed and {Gigabytes(free)} GB are free.");
        }
    }

    public async Task LoadAsync(ProgramRelease release, LocalUse use, Action<int> progress, CancellationToken cancellationToken)
    {
        var target = this.ProgramFolder(use, release.Version);
        var archive = target + (release.Address.AbsolutePath.EndsWith(".zip", StringComparison.Ordinal) ? ".zip" : ".tar.gz");
        var unpacked = target + ".new";
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        try
        {
            await this.LoadAsync(release.Address, release.Sha256, release.Size, archive, progress, cancellationToken);
            Patience.DeleteFolder(unpacked);
            await UnpackAsync(archive, unpacked, cancellationToken);
            Patience.DeleteFolder(target);
            Patience.MoveFolder(unpacked, target);
            var program = this.FindProgram(use, release.Version) ?? throw new RuleException("The downloaded program is not complete, so it was thrown away.");
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(program, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            }
        }
        catch (InvalidDataException exception)
        {
            throw new RuleException("The downloaded program is not complete, so it was thrown away.", exception);
        }
        finally
        {
            File.Delete(archive);
            Patience.DeleteFolder(unpacked);
        }
    }

    public async Task LoadAsync(LocalFile file, Action<int> progress, CancellationToken cancellationToken)
    {
        var target = this.ModelFile(file);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);

        // An interrupted download of several gigabytes goes on where it stopped.
        var loading = target + ".part";
        await this.LoadAsync(file.Address, file.Sha256, file.Size, loading, progress, cancellationToken);
        File.Move(loading, target, true);
    }

    public void KeepOnly(IReadOnlyCollection<LocalModel> models)
    {
        var wanted = models.SelectMany(m => m.Files).Select(this.ModelFile).ToHashSet(StringComparer.Ordinal);
        foreach (var file in this.known.SelectMany(m => m.Files).Select(this.ModelFile).Where(f => !wanted.Contains(f)))
        {
            File.Delete(file);
            File.Delete(file + ".part");
        }
    }

    public void Clear()
    {
        foreach (var part in new[] { "programs", "models", "run" })
        {
            Patience.DeleteFolder(Path.Combine(this.root, part));
        }

        this.Save(new LocalAiState());
    }

    private static string Gigabytes(long bytes) => (bytes / 1_000_000_000.0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);

    private static async Task UnpackAsync(string archive, string target, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(target);
        await using var file = File.OpenRead(archive);
        if (archive.EndsWith(".zip", StringComparison.Ordinal))
        {
            await ZipFile.ExtractToDirectoryAsync(file, target, cancellationToken);
            return;
        }

        await using var plain = new GZipStream(file, CompressionMode.Decompress);
        await TarFile.ExtractToDirectoryAsync(plain, target, false, cancellationToken);
    }

    private async Task LoadAsync(Uri address, string sha256, long size, string target, Action<int> progress, CancellationToken cancellationToken)
    {
        try
        {
            if (await CheckedDownload.LoadAsync(this.http, address, sha256, size, target, progress, cancellationToken))
            {
                return;
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            throw new RuleException("The download stopped. Check the internet connection and start it again; it goes on where it stopped.", exception);
        }

        File.Delete(target);
        throw new RuleException("The downloaded file is not the expected one, so it was thrown away.");
    }

    private LocalAiState Load()
    {
        try
        {
            return File.Exists(this.StateFile) ? JsonSerializer.Deserialize<LocalAiState>(File.ReadAllText(this.StateFile), WaygateJson.Options) ?? new LocalAiState() : new LocalAiState();
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return new LocalAiState();
        }
    }
}
