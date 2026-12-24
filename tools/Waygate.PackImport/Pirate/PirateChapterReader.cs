using Waygate.Core.Rules;
using Waygate.PackImport.Markup;

namespace Waygate.PackImport.Pirate;

internal static class PirateChapterReader
{
    // Drops what the pack already carries as structured entries; the rest stays readable rule text.
    public static IEnumerable<RuleText> Read(MarkdownSection book, string prefix, Func<MarkdownSection, bool> isElsewhere, UniqueIds ids)
    {
        foreach (var chapter in book.Children.Where(c => c.Level == 1))
        {
            var category = prefix.Length > 0 ? $"{prefix}: {chapter.Title}" : chapter.Title;
            var intro = MarkdownSection.Joined([.. chapter.Lines, .. chapter.Children.Where(c => c.Level > 2 && !isElsewhere(c)).SelectMany(c => Rendered(c, isElsewhere))]);
            if (intro.Length > 0)
            {
                yield return new RuleText { Id = ids.For(chapter.Title), Name = chapter.Title, Category = category, Text = intro };
            }

            foreach (var section in chapter.Children.Where(c => c.Level == 2 && !isElsewhere(c)))
            {
                var text = MarkdownSection.Joined(Rendered(section, isElsewhere).Skip(3));
                if (text.Length > 0)
                {
                    yield return new RuleText { Id = ids.For(section.Title), Name = section.Title, Category = category, Text = text };
                }
            }
        }
    }

    private static IEnumerable<string> Rendered(MarkdownSection section, Func<MarkdownSection, bool> isElsewhere)
    {
        yield return string.Empty;
        yield return $"{new string('#', section.Level)} {section.Title}";
        yield return string.Empty;
        foreach (var line in StatBlocks.Without(section.Lines))
        {
            yield return line;
        }

        foreach (var line in section.Children.Where(c => !isElsewhere(c)).SelectMany(c => Rendered(c, isElsewhere)))
        {
            yield return line;
        }
    }
}
