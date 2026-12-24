namespace Waygate.App.Controls.Boards;

internal sealed class TokenView(BoardToken token)
{
    public BoardToken Token { get; set; } = token;

    // Upper left corner in cells.
    public double X { get; set; } = token.Cell.X;

    public double Y { get; set; } = token.Cell.Y;

    public double Health { get; set; } = token.HealthShare ?? 1;

    // 0 standing, 1 lying on the ground.
    public double Fall { get; set; } = token.IsDown ? 1 : 0;

    public double Presence { get; set; }

    // After a walk or a drop the token waits here until its data catches up.
    public (double X, double Y, double Until)? Waiting { get; set; }

    public double CenterX => this.X + (this.Token.Size / 2.0);

    public double CenterY => this.Y + (this.Token.Size / 2.0);
}
