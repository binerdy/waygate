using Waygate.App.Controls.Shaping;

namespace Waygate.App.Controls.Painting;

internal sealed record DieLook(Solid Solid, DieMaterial Material, IReadOnlyList<string> Labels, string Font, int Result)
{
    public static IReadOnlyList<string> Numbers(int sides) => [.. Enumerable.Range(0, sides + 1).Select(n => n.ToString(System.Globalization.CultureInfo.InvariantCulture))];
}
