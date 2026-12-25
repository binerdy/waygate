using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;

namespace Waygate.App.Views;

public static class Avatar
{
    public static string? PictureOf(GameContext game, Member member) =>
        Existing(game, member.PictureId) ?? game.Heroes.Where(h => h.MemberId == member.Id).Select(h => Existing(game, h.PortraitId)).FirstOrDefault(p => p is not null);

    public static string? OfDungeonMaster(GameContext game) => Existing(game, game.State.Info.DungeonMasterPictureId);

    public static Border Build(GameContext game, string? pictureId, string name, double size)
    {
        var circle = new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            Background = Ui.Brush("StageDeepBrush"),
            BorderBrush = Ui.Brush("LineBrush"),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = Ui.Text(Initials(name), size * 0.38, "AccentBrush", true, false).Align(HorizontalAlignment.Center),
        };
        if (pictureId is not null)
        {
            _ = PaintAsync(game, circle, pictureId);
        }

        return circle;
    }

    public static string Initials(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var first = words.Length > 0 ? char.ToUpper(words[0][0], Words.Culture).ToString() : "?";
        if (words is not [_, .., var last])
        {
            return first;
        }

        return first + (last.All(char.IsDigit) ? last : char.ToUpper(last[0], Words.Culture));
    }

    public static async Task PaintAsync(GameContext game, Border circle, string pictureId)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(circle);
        if (await game.FaceAsync(pictureId) is { } image)
        {
            circle.Background = new ImageBrush { ImageSource = image, Stretch = Stretch.UniformToFill };
            circle.Child = null;
        }
    }

    private static string? Existing(GameContext game, string? pictureId) => game.State.Get<Picture>(pictureId)?.Id;
}
