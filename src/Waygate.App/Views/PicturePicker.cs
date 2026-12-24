using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Infrastructure.Ai;

namespace Waygate.App.Views;

public static class PicturePicker
{
    public static async Task<string?> UploadAsync(GameContext game) =>
        await Files.PickPictureAsync() is { } file ? await game.AddPictureAsync(file.Bytes, file.Name) : null;

    public static async Task<string?> PaintAsync(GameContext game, string suggestion)
    {
        if (!game.Services.Settings.Ai.IsPictureReady)
        {
            Toaster.Fail(Tr("Enter an endpoint and a picture model in the settings first."));
            return null;
        }

        if (await Ask.TextAsync(Tr("Paint a picture with AI"), Tr("What should it show?"), suggestion, Tr("Paint"), true) is not { } wish)
        {
            return null;
        }

        Toaster.Say(Tr("Painting… this can take a minute."));
        var bytes = await new PictureGenerator().CreateAsync(wish, game.Services.Settings.Ai);
        return await game.AddPictureAsync(bytes, wish.Length > 40 ? wish[..40] : wish);
    }

    public static async Task<string?> ChooseAsync(GameContext game)
    {
        var pictures = game.State.All<Picture>().OrderBy(p => p.Name, StringComparer.CurrentCulture).ToList();
        if (pictures.Count == 0)
        {
            return await UploadAsync(game);
        }

        string? chosen = null;
        var marks = new List<Border>();
        var tiles = pictures.Select(p =>
        {
            var frame = new Border { Child = new PictureView(game, p.Id).At(width: 150, height: 104), BorderThickness = new Thickness(3), BorderBrush = Ui.Brush("LineBrush"), CornerRadius = new CornerRadius(10) };
            marks.Add(frame);
            return Ui.Ghost(Ui.Column(4, frame, Ui.Soft(p.Name, 12, false).At(maxWidth: 150)), () =>
            {
                chosen = p.Id;
                foreach (var mark in marks)
                {
                    mark.BorderBrush = Ui.Brush(ReferenceEquals(mark, frame) ? "AccentBrush" : "LineBrush");
                }
            }, p.Name);
        }).ToList();
        return await Ask.ShowAsync(Tr("Choose a picture"), Ui.Scroll(Ui.Flow(8, tiles)).At(width: 540, height: 440), Tr("Use it")) ? chosen : null;
    }
}
