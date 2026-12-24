using System.Reflection;

namespace Waygate.Infrastructure.Hosting;

public static class AppVersion
{
    public static string Current { get; } = Clean(typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    // The text comes from other computers, so anything that is not a plain version number becomes empty.
    public static string Clean(string? text) => Version.TryParse(text?.Split('+')[0], out var version) ? version.ToString() : string.Empty;

    // An unknown version is the older one: only releases before this exchange stay silent about theirs.
    public static bool IsOlder(string version, string other) =>
        Version.TryParse(other, out var right) && (!Version.TryParse(version, out var left) || left < right);
}
