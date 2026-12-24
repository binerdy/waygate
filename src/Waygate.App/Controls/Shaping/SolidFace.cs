namespace Waygate.App.Controls.Shaping;

internal sealed record SolidFace(IReadOnlyList<int> Corners, Vec Center, Vec Normal, Vec Up, double InnerRadius, int Value)
{
    public Vec Right => this.Up.Cross(this.Normal);
}
