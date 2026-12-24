using System.Security.Cryptography;
using System.Text.Json;
using Waygate.Core;

namespace Waygate.Infrastructure.Storage;

// Windows encrypts for the current user. Elsewhere the file is readable by its owner only.
public sealed class ProtectedSettings<T>(string path)
    where T : class, new()
{
    public async Task<T> LoadAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(path))
        {
            return new T();
        }

        try
        {
            var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
            return JsonSerializer.Deserialize<T>(OperatingSystem.IsWindows() ? ProtectedData.Unprotect(bytes, null, DataProtectionScope.CurrentUser) : bytes, WaygateJson.Options) ?? new T();
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            // Settings copied from another account cannot be decrypted; keep them aside instead of overwriting them.
            File.Move(path, path + ".unreadable", true);
            return new T();
        }
    }

    public async Task SaveAsync(T settings, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var json = JsonSerializer.SerializeToUtf8Bytes(settings, WaygateJson.Options);
        var temporary = path + ".new";
        if (OperatingSystem.IsWindows())
        {
            await File.WriteAllBytesAsync(temporary, ProtectedData.Protect(json, null, DataProtectionScope.CurrentUser), cancellationToken);
        }
        else
        {
            await using var stream = new FileStream(temporary, new FileStreamOptions { Mode = FileMode.Create, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite });
            await stream.WriteAsync(json, cancellationToken);
        }

        File.Move(temporary, path, true);
    }
}
