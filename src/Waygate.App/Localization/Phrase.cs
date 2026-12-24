using System.Runtime.CompilerServices;
using System.Text;

namespace Waygate.App.Localization;

// Keeps the wording apart from the values, so the wording can be looked up.
[InterpolatedStringHandler]
public readonly ref struct Phrase(int literalLength, int formattedCount)
{
    private readonly StringBuilder text = new(literalLength + (3 * formattedCount));
    private readonly List<object?> holes = [with(formattedCount)];

    public string Pattern => this.text.ToString();

    public IReadOnlyList<object?> Values => this.holes;

    public void AppendLiteral(string value) => this.text.Append(value);

    public void AppendFormatted<TValue>(TValue value)
    {
        this.text.Append('{').Append(this.holes.Count).Append('}');
        this.holes.Add(value is Enum ? Tr(value.ToString()!) : value);
    }
}
