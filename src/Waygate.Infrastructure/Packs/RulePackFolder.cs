using System.Text.Json;
using Waygate.Core;
using Waygate.Core.Rules;

namespace Waygate.Infrastructure.Packs;

public static class RulePackFolder
{
    public const string ManifestName = "pack.json";

    public static async Task<RulePack> LoadAsync(string folder, CancellationToken cancellationToken = default)
    {
        var pack = await ReadAsync<RulePack>(folder, "pack", cancellationToken)
            ?? throw new RuleException($"'{folder}' has no {ManifestName}.");
        return pack with
        {
            Skills = await ReadAsync<List<Skill>>(folder, "skills", cancellationToken) ?? [],
            Species = await ReadAsync<List<Species>>(folder, "species", cancellationToken) ?? [],
            Classes = await ReadAsync<List<ClassDefinition>>(folder, "classes", cancellationToken) ?? [],
            Backgrounds = await ReadAsync<List<Background>>(folder, "backgrounds", cancellationToken) ?? [],
            Feats = await ReadAsync<List<Feat>>(folder, "feats", cancellationToken) ?? [],
            Spells = await ReadAsync<List<Spell>>(folder, "spells", cancellationToken) ?? [],
            Items = await ReadAsync<List<Item>>(folder, "items", cancellationToken) ?? [],
            Creatures = await ReadAsync<List<Creature>>(folder, "creatures", cancellationToken) ?? [],
            Conditions = await ReadAsync<List<RuleText>>(folder, "conditions", cancellationToken) ?? [],
            Powers = await ReadAsync<List<RuleText>>(folder, "powers", cancellationToken) ?? [],
            Chapters = await ReadAsync<List<RuleText>>(folder, "chapters", cancellationToken) ?? [],
        };
    }

    public static async Task SaveAsync(RulePack pack, string folder, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pack);
        Directory.CreateDirectory(folder);
        var manifest = pack with { Skills = [], Species = [], Classes = [], Backgrounds = [], Feats = [], Spells = [], Items = [], Creatures = [], Conditions = [], Powers = [], Chapters = [] };
        await WriteAsync(folder, "pack", manifest, cancellationToken);
        await WriteAsync(folder, "skills", pack.Skills, cancellationToken);
        await WriteAsync(folder, "species", pack.Species, cancellationToken);
        await WriteAsync(folder, "classes", pack.Classes, cancellationToken);
        await WriteAsync(folder, "backgrounds", pack.Backgrounds, cancellationToken);
        await WriteAsync(folder, "feats", pack.Feats, cancellationToken);
        await WriteAsync(folder, "spells", pack.Spells, cancellationToken);
        await WriteAsync(folder, "items", pack.Items, cancellationToken);
        await WriteAsync(folder, "creatures", pack.Creatures, cancellationToken);
        await WriteAsync(folder, "conditions", pack.Conditions, cancellationToken);
        await WriteAsync(folder, "powers", pack.Powers, cancellationToken);
        await WriteAsync(folder, "chapters", pack.Chapters, cancellationToken);
    }

    private static async Task<T?> ReadAsync<T>(string folder, string name, CancellationToken cancellationToken)
        where T : class
    {
        var path = Path.Combine(folder, name + ".json");
        if (!File.Exists(path))
        {
            return null;
        }

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<T>(stream, WaygateJson.Options, cancellationToken);
    }

    private static async Task WriteAsync<T>(string folder, string name, T value, CancellationToken cancellationToken)
    {
        if (value is System.Collections.ICollection { Count: 0 })
        {
            return;
        }

        await using var stream = File.Create(Path.Combine(folder, name + ".json"));
        await JsonSerializer.SerializeAsync(stream, value, WaygateJson.Readable, cancellationToken);
    }
}
