using System.Text.RegularExpressions;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Pirate;

internal sealed partial record StatBlock(string Name, string Kind, IReadOnlyDictionary<string, string> Facts, IReadOnlyList<int> Scores, IReadOnlyList<MarkdownSection> Parts)
{
    public static StatBlock Parse(IReadOnlyList<string> lines)
    {
        var inner = lines.Select(l => l.Trim()).Select(l => l.StartsWith('>', StringComparison.Ordinal) ? l[1..].Trim() : l).Where(l => !l.StartsWith("```", StringComparison.Ordinal) && !Rule().IsMatch(l)).ToList();
        var block = MarkdownOutline.Parse(string.Join('\n', inner)).Children[0];
        var facts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var rest = new MarkdownSection(0, string.Empty);
        var kind = string.Empty;
        var scores = new List<int>();
        foreach (var line in block.Lines)
        {
            var fact = Fact().Match(line);
            if (fact.Success)
            {
                facts[fact.Groups["name"].Value.Trim(' ', '.', ':')] = fact.Groups["value"].Value.Trim();
            }
            else if (line.StartsWith('|', StringComparison.Ordinal))
            {
                scores = scores.Count == 0 ? [.. MarkdownTables.Cells(line).Select(c => Leading().Match(c)).Where(m => m.Success).Select(m => Names.Number(m.Value) ?? 10)] : scores;
            }
            else if (kind.Length == 0 && line.Length > 0)
            {
                kind = line.Trim('*', '_');
            }
            else
            {
                rest.Lines.Add(line);
            }
        }

        return new StatBlock(block.Title, kind, facts, scores, [rest, .. block.Descendants]);
    }

    public string Fact(string name) => this.Facts.TryGetValue(name, out var value) ? value : string.Empty;

    [GeneratedRegex("^(_{3,}|-{3,})$")]
    private static partial Regex Rule();

    [GeneratedRegex(@"^-\s*\*\*(?<name>[^*]+)\*\*:?\s*(?<value>.*)$")]
    private static partial Regex Fact();

    [GeneratedRegex(@"^\d+")]
    private static partial Regex Leading();
}
