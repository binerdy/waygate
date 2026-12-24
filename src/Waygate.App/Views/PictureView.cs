using Waygate.App.Services;
using Waygate.App.Toolkit;

namespace Waygate.App.Views;

public sealed partial class PictureView : UserControl
{
    public PictureView(GameContext game, string? pictureId, Stretch stretch = Stretch.UniformToFill)
    {
        this.IsTabStop = false;
        var image = new Image { Stretch = stretch };
        this.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        this.VerticalContentAlignment = VerticalAlignment.Stretch;
        var background = stretch == Stretch.Uniform ? null : Ui.Brush("StageDeepBrush");
        this.Content = new Border { CornerRadius = new CornerRadius(8), Background = background, Child = pictureId is null ? Ui.Icon(Glyph.Person, 30, "LineBrush") : image };
        if (pictureId is not null)
        {
            this.Loaded += async (_, _) => image.Source ??= await game.ImageAsync(pictureId);
        }
    }
}
