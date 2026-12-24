namespace Waygate.App.Toolkit;

// Rule texts come from packs and may contain headings, lists and tables in Markdown.
internal static class Prose
{
    private const int LongText = 420;

    public static StackPanel Of(string text, double size = 15, string brush = "TextBrush")
    {
        var column = Ui.Column(size * 0.6);
        var lines = new List<string>();
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n'))
        {
            if (lines.Count > 0 && (string.IsNullOrWhiteSpace(line) || IsRow(line) != IsRow(lines[^1])))
            {
                Close();
            }

            if (!string.IsNullOrWhiteSpace(line))
            {
                lines.Add(line);
            }
        }

        if (lines.Count > 0)
        {
            Close();
        }

        return column;

        void Close()
        {
            column.Children.Add(IsRow(lines[0]) ? Table(lines, size, brush) : Words(string.Join('\n', lines), size, brush));
            lines.Clear();
        }
    }

    public static FrameworkElement Folded(string text, double size, string brush = "TextSoftBrush")
    {
        if (text.Length <= LongText)
        {
            return Of(text, size, brush);
        }

        var place = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };
        Show(false);
        return place;

        void Show(bool isOpen) => place.Content = Ui.Column(4, Of(isOpen ? text : Beginning(text), size, brush), Ui.Link(isOpen ? Tr("Show less") : Tr("Read more"), () => Show(!isOpen)).Align(HorizontalAlignment.Left));
    }

    private static string Beginning(string text)
    {
        var table = text.IndexOf("\n|", StringComparison.Ordinal);
        var limit = table is > 0 and < LongText ? table : LongText;
        var end = text.AsSpan(0, limit).LastIndexOf(' ');
        return $"{text[..(end > 0 ? end : limit)].TrimEnd()}…";
    }

    private static bool IsRow(string line) => line.TrimStart() is ['|', ..];

    private static bool IsRuler(string line) => line.All(c => c is '|' or '-' or ':' or ' ' or '\t');

    private static TextBlock Words(string text, double size, string brush) => Ui.Rich(Markdown.Tidy(text), _ => { }, size, brush);

    private static Border Table(List<string> lines, double size, string brush)
    {
        var rows = lines.Where(l => !IsRuler(l)).Select(l => l.Trim().Trim('|').Split('|').Select(c => c.Trim()).ToList()).ToList();
        var grid = new Grid();
        var width = rows.Max(r => r.Count);
        for (var c = 0; c < width; c++)
        {
            var longest = rows.Max(r => c < r.Count ? r[c].Length : 0);
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Clamp(longest, 8, 48), GridUnitType.Star) });
        }

        var hasHead = lines.Count > 1 && IsRuler(lines[1]);
        foreach (var (r, row) in rows.Index())
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            for (var c = 0; c < width; c++)
            {
                var isHead = hasHead && r == 0;
                var words = c < row.Count ? row[c] : string.Empty;
                var cell = new Border { Child = Words(isHead && words.Length > 0 ? $"**{words.Trim('*')}**" : words, size, isHead ? "TextBrush" : brush), Padding = new Thickness(8, 4, 8, 4), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(0, r == 0 ? 0 : 1, 0, 0) };
                Grid.SetRow(cell, r);
                Grid.SetColumn(cell, c);
                grid.Children.Add(cell);
            }
        }

        return new Border { Child = grid, BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8) };
    }
}
