using Waygate.Infrastructure.Packs;
using Waygate.PackImport.Checks;
using Waygate.PackImport.Pirate;
using Waygate.PackImport.Wizard;

if (args is not [var kind, var source, var target] || kind is not ("wizard" or "pirate"))
{
    await Console.Error.WriteLineAsync("Usage: waygate-pack-import <wizard|pirate> <source folder> <pack folder>");
    return 2;
}

if (!Directory.Exists(source))
{
    await Console.Error.WriteLineAsync($"'{source}' does not exist.");
    return 2;
}

var pack = kind == "wizard" ? await WizardPackBuilder.BuildAsync(source) : await PiratePackBuilder.BuildAsync(source);
if (File.Exists(Path.Combine(target, RulePackFolder.ManifestName)))
{
    // SaveAsync skips empty lists, so files of an earlier run would survive.
    foreach (var stale in Directory.EnumerateFiles(target, "*.json"))
    {
        File.Delete(stale);
    }
}

await RulePackFolder.SaveAsync(pack, target);
var saved = await RulePackFolder.LoadAsync(target);
return PackReport.Write(saved, Console.Out) == 0 ? 0 : 1;
