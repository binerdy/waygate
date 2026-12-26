using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Waygate.Core;

namespace Waygate.Infrastructure.LocalAi;

// Asks GitHub for the newest llama.cpp and stable-diffusion.cpp that run on this computer.
internal static partial class ReleaseFeed
{
    private const string Checksum = "sha256:";
    private const string BuildNote = "nightly-tag.txt";

    public static bool Has(LocalUse use) => PatternFor(use) is not null;

    public static async Task<ProgramRelease> NewestAsync(HttpClient http, LocalUse use, CancellationToken cancellationToken)
    {
        var pattern = PatternFor(use) ?? throw new RuleException("There is no local AI for this kind of computer yet.");
        var repository = use == LocalUse.Texts ? "ggml-org/llama.cpp" : "leejet/stable-diffusion.cpp";
        using var latest = JsonDocument.Parse(await LoadAsync(http, $"https://api.github.com/repos/{repository}/releases/latest", cancellationToken));
        if (Find(latest, pattern) is { } found)
        {
            return found;
        }

        // A stable llama.cpp has no programs of its own; it names the build it was made from.
        if (Assets(latest).Any(a => a.GetProperty("name").GetString() == BuildNote))
        {
            var stable = latest.RootElement.GetProperty("tag_name").GetString();
            var build = Encoding.ASCII.GetString(await LoadAsync(http, $"https://github.com/{repository}/releases/download/{stable}/{BuildNote}", cancellationToken)).Trim();
            if (SafeName().IsMatch(build))
            {
                using var named = JsonDocument.Parse(await LoadAsync(http, $"https://api.github.com/repos/{repository}/releases/tags/{build}", cancellationToken));
                if (Find(named, pattern) is { } program)
                {
                    return program;
                }
            }
        }

        throw new RuleException("The newest version of the local AI does not fit this computer. Try again in a few days.");
    }

    private static async Task<byte[]> LoadAsync(HttpClient http, string address, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address, UriKind.Absolute));
        request.Headers.UserAgent.ParseAdd("Waygate");
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    private static JsonElement.ArrayEnumerator Assets(JsonDocument release) => release.RootElement.GetProperty("assets").EnumerateArray();

    private static ProgramRelease? Find(JsonDocument release, string pattern)
    {
        var version = release.RootElement.GetProperty("tag_name").GetString() ?? string.Empty;
        foreach (var asset in Assets(release))
        {
            var isWanted = Regex.IsMatch(asset.GetProperty("name").GetString() ?? string.Empty, pattern, RegexOptions.None, TimeSpan.FromSeconds(1));
            var digest = isWanted && asset.TryGetProperty("digest", out var found) ? found.GetString() : null;

            // The version becomes the name of a folder, and nothing without a fingerprint is ever started.
            if (digest?.StartsWith(Checksum, StringComparison.Ordinal) == true && SafeName().IsMatch(version)
                && Uri.TryCreate(asset.GetProperty("browser_download_url").GetString(), UriKind.Absolute, out var address)
                && address.Scheme == Uri.UriSchemeHttps && address.Host == "github.com")
            {
                return new ProgramRelease(version, address, digest[Checksum.Length..], asset.GetProperty("size").GetInt64());
            }
        }

        return null;
    }

    private static string? PatternFor(LocalUse use)
    {
        var isArm = RuntimeInformation.OSArchitecture == Architecture.Arm64;
        var isTexts = use == LocalUse.Texts;
        var processor = isArm ? "arm64" : "x64";
        if (OperatingSystem.IsWindows())
        {
            return isTexts ? $@"-bin-win-vulkan-{processor}\.zip$" : @"-bin-win-vulkan-x64\.zip$";
        }

        if (OperatingSystem.IsMacOS())
        {
            return isArm ? MacPattern(isTexts) : null;
        }

        if (!OperatingSystem.IsLinux())
        {
            return null;
        }

        return isTexts ? $@"-bin-ubuntu-vulkan-{processor}\.tar\.gz$" : LinuxPictures(isArm);
    }

    private static string MacPattern(bool isTexts) => isTexts ? @"-bin-macos-arm64\.tar\.gz$" : @"-bin-Darwin-macOS-[\d.]+-arm64\.zip$";

    private static string? LinuxPictures(bool isArm) => isArm ? null : @"-bin-Linux-Ubuntu-[\d.]+-x86_64-vulkan\.zip$";

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9.\-]{0,80}$")]
    private static partial Regex SafeName();
}
