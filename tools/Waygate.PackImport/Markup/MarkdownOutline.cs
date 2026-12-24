using System.Text.RegularExpressions;

namespace Waygate.PackImport.Markup;

internal static partial class MarkdownOutline
{
    public static MarkdownSection Parse(string text)
    {
        var root = new MarkdownSection(0, string.Empty);
        var open = new Stack<MarkdownSection>([root]);
        foreach (var line in text.Split('\n'))
        {
            var heading = Heading().Match(line);
            if (!heading.Success)
            {
                open.Peek().Lines.Add(line);
                continue;
            }

            var section = new MarkdownSection(heading.Groups["marks"].Length, heading.Groups["title"].Value.Replace("*", string.Empty, StringComparison.Ordinal).Replace("  ", " ", StringComparison.Ordinal).Trim());
            while (open.Peek().Level >= section.Level)
            {
                open.Pop();
            }

            open.Peek().Children.Add(section);
            open.Push(section);
        }

        return root;
    }

    [GeneratedRegex(@"^(?<marks>#{1,6})\s*(?<title>[^#\s].*?)\s*:?\s*$")]
    private static partial Regex Heading();
}
