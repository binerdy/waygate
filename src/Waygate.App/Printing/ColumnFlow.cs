namespace Waygate.App.Printing;

// Fills columns from left to right and page after page.
internal sealed class ColumnFlow
{
    private const float Gap = 18;
    private const float BlockSpace = 1.5f;
    private const float LongestWhole = 130;

    private readonly Paper paper;
    private readonly float left;
    private readonly float width;
    private readonly int columns;
    private float top;
    private float y;
    private int column;

    public ColumnFlow(Paper paper, int columns, float left, float top)
    {
        this.paper = paper;
        this.left = left;
        this.columns = columns;
        this.width = (paper.Right - left - (Gap * (columns - 1))) / columns;
        this.top = top;
        this.y = top;
    }

    private float X => this.left + (this.column * (this.width + Gap));

    public void Section(string title)
    {
        // A heading alone at the foot of a column helps nobody.
        this.Need(PrintStyle.Section.LineHeight + 34);
        if (this.y > this.top)
        {
            this.y += 8;
        }

        this.y += PrintStyle.Section.LineHeight;
        PrintText.Draw(this.paper.Canvas, title, this.X, this.y - 4, PrintStyle.Section, PrintText.Accent);
        this.paper.Rule(this.X, this.X + this.width, this.y + 1, color: PrintText.Accent);
        this.y += 6;
    }

    public void Space(float height) => this.y += this.y > this.top ? height : 0;

    public void Entry(string title, string facts, string text)
    {
        var blocks = Blocks(text).ToList();
        var height = blocks.Sum(this.HeightOf) + (PrintStyle.Strong.LineHeight * 2);
        this.Need(height <= LongestWhole ? height : PrintStyle.Strong.LineHeight * 3);
        this.Lines([new PrintPart(title, PrintStyle.Strong)]);
        if (facts.Length > 0)
        {
            this.Lines([new PrintPart(facts, PrintStyle.Small)]);
        }

        this.Write(blocks);
        this.Space(4);
    }

    public void Text(string text) => this.Write(Blocks(text));

    public void Circles(string name, int count, int used, string note)
    {
        const float Step = 11;
        var room = this.width - 150;
        var perRow = Math.Max(1, (int)(room / Step));
        var rows = (count + perRow - 1) / perRow;
        this.Need((rows * Step) + 4);
        PrintText.Draw(this.paper.Canvas, PrintText.Shorten(name, PrintStyle.Strong, 90), this.X, this.y + 9, PrintStyle.Strong);
        for (var i = 0; i < count; i++)
        {
            var (row, place) = Math.DivRem(i, perRow);
            this.paper.Dot(this.X + 100 + (place * Step), this.y + 6 + (row * Step), 3.8f, i < used);
        }

        PrintText.Draw(this.paper.Canvas, note, this.X + this.width - PrintText.Measure(note, PrintStyle.Small), this.y + 8.5f, PrintStyle.Small);
        this.y += rows * Step;
        this.Space(3);
    }

    public void BlankLines()
    {
        for (var next = this.y + 16; next <= this.paper.Bottom; next += 18)
        {
            this.paper.Rule(this.X, this.X + this.width, next);
            this.y = next;
        }
    }

    public void Lines(IEnumerable<PrintPart> parts, float indent = 0)
    {
        foreach (var line in PrintText.Wrap(parts, this.width - indent))
        {
            var height = line.Max(p => p.Style.LineHeight);
            this.Need(height);
            this.y += height;
            var x = this.X + indent;
            foreach (var part in line)
            {
                x = PrintText.Draw(this.paper.Canvas, part.Text, x, this.y - (height * 0.24f), part.Style);
            }
        }
    }

    // Rule texts are Markdown; on paper only bold type, lists and the cells of tables matter.
    private static IEnumerable<PrintBlock> Blocks(string text)
    {
        foreach (var line in text.ReplaceLineEndings("\n").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !IsDivider(l)))
        {
            if (line[0] == '|')
            {
                yield return new PrintBlock(Spans(string.Join("  ·  ", line.Trim('|').Split('|').Select(c => c.Trim()))), 6);
            }
            else if (line[0] == '#')
            {
                yield return new PrintBlock([new PrintPart(line.TrimStart('#').Trim(), PrintStyle.Strong)], 0);
            }
            else if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal))
            {
                yield return new PrintBlock(Spans($"• {line[2..]}"), 6);
            }
            else
            {
                yield return new PrintBlock(Spans(line), 0);
            }
        }
    }

    private static bool IsDivider(string line) => line.All(c => c is '|' or '-' or ':' or ' ' or '*' or '_');

    private static List<PrintPart> Spans(string line) =>
        [.. line.Split("**").Select((part, i) => new PrintPart(part, i % 2 == 1 ? PrintStyle.Strong : PrintStyle.Body)).Where(p => p.Text.Length > 0)];

    private void Write(IEnumerable<PrintBlock> blocks)
    {
        foreach (var block in blocks)
        {
            this.Lines(block.Parts, block.Indent);
            this.Space(BlockSpace);
        }
    }

    private float HeightOf(PrintBlock block) =>
        PrintText.Wrap(block.Parts, this.width - block.Indent).Sum(line => line.Max(p => p.Style.LineHeight)) + BlockSpace;

    private void Need(float height)
    {
        if (this.y + height <= this.paper.Bottom)
        {
            return;
        }

        this.column++;
        if (this.column == this.columns)
        {
            this.column = 0;
            this.paper.NextPage();
            this.top = Paper.Margin;
        }

        this.y = this.top;
    }
}
