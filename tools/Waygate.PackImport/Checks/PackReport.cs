using System.Globalization;
using Waygate.Core.Rules;

namespace Waygate.PackImport.Checks;

internal static class PackReport
{
    public static int Write(RulePack pack, TextWriter output)
    {
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"{pack.Name} ({pack.Id})"));
        var counts = new (string Name, int Count)[]
        {
            ("skills", pack.Skills.Count), ("species", pack.Species.Count), ("classes", pack.Classes.Count), ("subclasses", pack.Classes.Sum(c => c.Subclasses.Count)), ("backgrounds", pack.Backgrounds.Count), ("feats", pack.Feats.Count),
            ("spells", pack.Spells.Count), ("items", pack.Items.Count), ("weapons", pack.Items.Count(i => i.Weapon is not null)), ("armour", pack.Items.Count(i => i.Armor is not null)), ("creatures", pack.Creatures.Count), ("powers", pack.Powers.Count), ("chapters", pack.Chapters.Count),
        };
        foreach (var (name, count) in counts)
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {name,-12} {count,5}"));
        }

        foreach (var group in pack.Creatures.GroupBy(c => c.Category))
        {
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"    {group.Key}: {group.Count()}"));
        }

        output.WriteLine($"  spells: {Shares([.. pack.Spells.Select(s => s.Action)])}");
        output.WriteLine($"  creature actions: {Shares([.. pack.Creatures.SelectMany(c => c.Actions)])}");
        output.WriteLine($"  feature actions: {Shares([.. pack.Classes.SelectMany(c => c.Features.Concat(c.Subclasses.SelectMany(s => s.Features))).Concat(pack.Species.SelectMany(s => s.Features)).Select(f => f.Action).OfType<ActionDefinition>()])}");
        var problems = PackProblems.In(pack);
        output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  problems: {problems.Count}"));
        foreach (var problem in problems)
        {
            output.WriteLine($"    {problem}");
        }

        return problems.Count;
    }

    private static string Shares(List<ActionDefinition> actions) => string.Join(", ", Enum.GetValues<Automation>().Reverse().Select(a => Share(a, actions.Count(x => x.Automation == a), actions.Count)));

    private static string Share(Automation automation, int count, int total) => string.Create(CultureInfo.InvariantCulture, $"{automation} {count} ({(total == 0 ? 0 : 100.0 * count / total):0}%)");
}
