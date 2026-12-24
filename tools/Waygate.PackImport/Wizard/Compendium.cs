using System.Text.Json;

namespace Waygate.PackImport.Wizard;

internal static class Compendium
{
    public static async Task<IReadOnlyList<CompendiumEntry>> ReadAsync(string source, string type)
    {
        var entries = new List<CompendiumEntry>();
        var folder = Path.Combine(source, "Compendium", type);
        foreach (var file in Directory.EnumerateFiles(folder, "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal).Where(f => Path.GetFileName(f) != "index.md"))
        {
            var (meta, body) = FrontMatter.Split(await File.ReadAllTextAsync(file));
            var title = meta["title"].Length > 0 ? meta["title"] : Path.GetFileNameWithoutExtension(file);
            entries.Add(new CompendiumEntry(title, meta, WikiText.Cleaned(body), await DataAsync(Path.ChangeExtension(file, ".foundry.json"))));
        }

        return entries;
    }

    private static async Task<JsonElement> DataAsync(string file)
    {
        if (!File.Exists(file))
        {
            return default;
        }

        using var document = JsonDocument.Parse(await File.ReadAllTextAsync(file));
        return document.RootElement.Clone();
    }
}
