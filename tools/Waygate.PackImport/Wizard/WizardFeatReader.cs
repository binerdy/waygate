using System.Text.RegularExpressions;
using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Wizard;

internal static partial class WizardFeatReader
{
    public static IReadOnlyList<Feat> Read(MarkdownSection chapter, IReadOnlyList<CompendiumEntry> features)
    {
        var ids = new UniqueIds();
        return
        [
            .. chapter.Require("Innate Feats").Children.Select(s => Feat(s.Title, "Innate: must be taken at level 1", s.FullText, ids)),
            .. chapter.Require("Standard Feats").Children.Select(s => Feat(s.Title, Prerequisite(s.FullText), s.FullText, ids)),
            .. chapter.Require("Additional 5e Feats").Lines.Where(l => l.TrimStart().StartsWith("- ", StringComparison.Ordinal))
                .Select(l => l.Trim(' ', '-', '*'))
                .Select(n => Feat(n, string.Empty, features.FirstOrDefault(f => f.Title.Equals(n, StringComparison.OrdinalIgnoreCase))?.Body ?? string.Empty, ids)),
        ];
    }

    private static Feat Feat(string name, string prerequisite, string text, UniqueIds ids) => new() { Id = ids.For(name), Name = name, Prerequisite = prerequisite, Text = text };

    private static string Prerequisite(string text) => Requirement().Match(text).Groups["text"].Value.Trim(' ', '*', '.');

    [GeneratedRegex(@"prerequisites?:?\**:?\s*(?<text>[^\n]+)", RegexOptions.IgnoreCase)]
    private static partial Regex Requirement();
}
