namespace Waygate.App.Printing;

internal sealed record PrintStyle(float Size, bool IsBold = false, bool IsSoft = false)
{
    public static readonly PrintStyle Body = new(8.5f);

    public static readonly PrintStyle Strong = new(8.5f, true);

    public static readonly PrintStyle Small = new(7f, IsSoft: true);

    public static readonly PrintStyle Label = new(6.5f, true, true);

    public static readonly PrintStyle Section = new(11f, true);

    public float LineHeight => this.Size * 1.38f;
}
