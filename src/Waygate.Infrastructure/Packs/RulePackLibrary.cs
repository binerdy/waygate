using System.Text.Json;
using Waygate.Core.Rules;

namespace Waygate.Infrastructure.Packs;

public sealed class RulePackLibrary(IEnumerable<string> roots)
{
    private readonly List<string> roots = [.. roots];

    public static IReadOnlyList<string> DefaultRoots(string dataDirectory)
    {
        var found = new List<string> { Path.Combine(AppContext.BaseDirectory, "packs"), Path.Combine(dataDirectory, "packs") };
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Waygate.slnx")))
            {
                found.Add(Path.Combine(folder.FullName, "packs"));
                found.Add(Path.Combine(folder.FullName, "packs", "private"));
                break;
            }
        }

        return found;
    }

    public async Task<IReadOnlyList<RulePack>> LoadAllAsync(CancellationToken cancellationToken = default)
    {
        var packs = new Dictionary<string, RulePack>();
        foreach (var folder in this.roots.Where(Directory.Exists).SelectMany(Directory.EnumerateDirectories).Where(f => File.Exists(Path.Combine(f, RulePackFolder.ManifestName))))
        {
            try
            {
                var pack = await RulePackFolder.LoadAsync(folder, cancellationToken);
                packs.TryAdd(pack.Id, pack);
            }
            catch (JsonException)
            {
                // One damaged pack must not hide the others.
            }
        }

        return [.. packs.Values.Select(p => p.Extends is not null && packs.TryGetValue(p.Extends, out var parent) ? p.Over(parent) : p).OrderBy(p => p.Name, StringComparer.CurrentCulture)];
    }
}
