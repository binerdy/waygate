using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core;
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

    // Texts and pictures can come from different services, so one failing must not stop the other.
    public static async Task<string> WishAsync(GameContext game, string plain, Func<CampaignAssistant, Task<string>> describe)
    {
        if (game.Services.Settings.Ai is not { IsChatReady: true, IsPictureReady: true } ai)
        {
            return plain;
        }

        try
        {
            return await describe(new CampaignAssistant(game.Session, ai));
        }
        catch (RuleException)
        {
            return plain;
        }
    }

    // One click chooses; there is nothing left to confirm.
    public static async Task<string?> ChooseAsync(GameContext game)
    {
        if (!game.State.All<Picture>().Any())
        {
            return await UploadAsync(game);
        }

        string? chosen = null;
        var dialog = Ask.Dialog(Tr("Choose a picture"), new Border(), null, Tr("Cancel"));
        var tiles = new ContentControl { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };
        PictureFilter? filter = null;
        filter = new PictureFilter(game, Fill);
        dialog.Content = Ui.Column(12, filter.Bar, Ui.Scroll(tiles).At(height: 440)).At(width: 800);
        Fill();
        await dialog.ShowAsync();
        return chosen;

        void Fill()
        {
            var found = filter!.Found();
            tiles.Content = found.Count == 0 ? Ui.Soft(Tr("Nothing found.")) : Ui.Flow(6, found.Select(Tile));
        }

        Button Tile(Picture picture) => Ui.Ghost(Ui.Column(4, new PictureView(game, picture.Id).At(width: 172, height: 116), Ui.Soft(picture.Name, 12, false).At(maxWidth: 172)), () =>
        {
            chosen = picture.Id;
            dialog.Hide();
        }, picture.Name);
    }
}
