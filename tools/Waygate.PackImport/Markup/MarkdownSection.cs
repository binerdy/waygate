namespace Waygate.PackImport.Markup;

internal sealed class MarkdownSection(int level, string title)
{
    public int Level { get; } = level;

    public string Title { get; } = title;

    public List<string> Lines { get; } = [];

    public List<MarkdownSection> Children { get; } = [];

    public string Body => Joined(this.Lines);

    public string FullText => Joined(this.Render());

    public IReadOnlyList<string> AllLines => [.. this.Render()];

    public IEnumerable<MarkdownSection> Descendants => this.Children.SelectMany(c => c.Descendants.Prepend(c));

    public static string Joined(IEnumerable<string> lines)
    {
        var kept = new List<string>();
        foreach (var line in lines.Select(l => l.TrimEnd()))
        {
            if (line.Length > 0 || (kept.Count > 0 && kept[^1].Length > 0))
            {
                kept.Add(line);
            }
        }

        return string.Join('\n', kept).Trim();
    }

    public MarkdownSection? Find(Func<MarkdownSection, bool> matches) => this.Descendants.FirstOrDefault(matches);

    public MarkdownSection? Find(string title) => this.Find(s => s.Title.Equals(title, StringComparison.OrdinalIgnoreCase));

    public MarkdownSection Require(string title) => this.Find(title) ?? throw new InvalidDataException($"The source has no section '{title}'.");

    private IEnumerable<string> Render()
    {
        foreach (var line in this.Lines)
        {
            yield return line;
        }

        foreach (var child in this.Children)
        {
            yield return string.Empty;
            yield return $"{new string('#', child.Level)} {child.Title}";
            yield return string.Empty;
            foreach (var line in child.Render())
            {
                yield return line;
            }
        }
    }
}
