using System.Text.RegularExpressions;

namespace Waygate.PackImport.Markup;

internal static partial class NamedParagraphs
{
    // Paragraphs without a bold lead-in continue the entry above them.
    public static IReadOnlyList<(string Name, string Text)> Read(IEnumerable<string> lines, out string intro)
    {
        var entries = new List<(string Name, List<string> Lines)>();
        var before = new List<string>();
        foreach (var line in lines)
        {
            var lead = Lead().Match(line);
            if (lead.Success)
            {
                entries.Add((lead.Groups["name"].Value.Trim(' ', '.', ':'), [lead.Groups["text"].Value]));
            }
            else
            {
                (entries.Count > 0 ? entries[^1].Lines : before).Add(line);
            }
        }

        intro = MarkdownSection.Joined(before);
        return [.. entries.Select(e => (e.Name, MarkdownSection.Joined(e.Lines)))];
    }

    [GeneratedRegex(@"^\s*\*{2,3}(?<name>[^*]+)\*{2,3}[.:]?\s*(?<text>.*)$")]
    private static partial Regex Lead();
}
