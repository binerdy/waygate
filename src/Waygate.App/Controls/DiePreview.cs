using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.App.Theming;
using Waygate.Core.Dice;

namespace Waygate.App.Controls;

public sealed partial class DiePreview : AnimatedCanvas
{
    private bool isTouched;

    public DiePreview()
    {
        this.Pace = Pace.Calm;
        this.PointerEntered += (_, _) => this.Touch(true);
        this.PointerExited += (_, _) => this.Touch(false);
    }

    public int Sides
    {
        get;
        set
        {
            field = value;
            this.Invalidate();
        }
    }
= 20;

    public string SkinId
    {
        get;
        set
        {
            field = value;
            this.Invalidate();
        }
    }
= DiceSkin.DefaultId;

    public bool IsInviting
    {
        get;
        set
        {
            field = value;
            this.Invalidate();
        }
    }

    protected override void Paint(SKCanvas canvas, SKSize size) =>
        PreviewPainter.Draw(canvas, size, this.Sides, this.SkinId, ThemeService.Current, this.Seconds, this.IsInviting, this.isTouched);

    private void Touch(bool isOver)
    {
        this.isTouched = isOver;
        this.Invalidate();
    }
}
