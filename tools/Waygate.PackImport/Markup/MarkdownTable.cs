namespace Waygate.PackImport.Markup;

internal sealed record MarkdownTable(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows)
{
    public static string Cell(IReadOnlyList<string> row, int column) => column >= 0 && column < row.Count ? row[column] : string.Empty;

    public int Column(Func<string, bool> matches)
    {
        for (var i = 0; i < this.Headers.Count; i++)
        {
            if (matches(this.Headers[i]))
            {
                return i;
            }
        }

        return -1;
    }

    public int Column(string name) => this.Column(h => h.Equals(name, StringComparison.OrdinalIgnoreCase));
}
