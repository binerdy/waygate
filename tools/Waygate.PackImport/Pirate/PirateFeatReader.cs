using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Pirate;

internal static partial class PirateFeatReader
{
    public static IReadOnlyList<Feat> Read(MarkdownSection feats, MarkdownSection powers)
    {
        var ids = new UniqueIds();
        return
        [
            .. feats.Children.Select(s => Create(s, string.Empty, ids)),
            .. Advancements(powers).Select(a => Create(a.Section, a.Group, ids)),
        ];
    }

    public static bool IsAdvancement(MarkdownSection section) => Kind().IsMatch(section.Body);

    private static IEnumerable<(MarkdownSection Section, string Group)> Advancements(MarkdownSection powers) => powers.Children
        .SelectMany(g => g.Descendants.Where(IsAdvancement).Select(s => (s, g.Title.Replace(" Advancement", string.Empty, StringComparison.Ordinal).Replace(" and Awakening", string.Empty, StringComparison.Ordinal))));

    private static Feat Create(MarkdownSection section, string group, UniqueIds ids)
    {
        var text = section.FullText;
        var kind = Kind().Match(text);
        var requirement = Requirement().Match(text);
        var rest = requirement.Success ? text.Remove(requirement.Index, requirement.Length) : text;
        rest = kind.Success ? Kind().Replace(rest, string.Empty) : rest;
        var parts = new[] { group.Length > 0 ? $"{group}, {kind.Groups["rarity"].Value.Trim()}" : string.Empty, requirement.Groups["text"].Value.Trim(' ', '*', '.', '_') };
        return new Feat { Id = ids.For(section.Title), Name = section.Title, Prerequisite = string.Join("; ", parts.Where(p => p.Length > 0)), Text = MarkdownSection.Joined(rest.Split('\n')) };
    }

    [GeneratedRegex(@"^\*+[\w' ]*Advancement,\s*(?<rarity>[^*]+)\*+\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex Kind();

    [GeneratedRegex(@"^[*_]*Prerequisites?:?[*_]*:?\s*(?<text>.+)$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex Requirement();
}
