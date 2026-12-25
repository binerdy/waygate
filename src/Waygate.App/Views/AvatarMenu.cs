using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public static class AvatarMenu
{
    public static MenuFlyout Build(GameContext game)
    {
        var menu = new MenuFlyout();
        void Add(string text, string glyph, Func<Task> action)
        {
            var item = new MenuFlyoutItem { Text = text, Icon = new FontIcon { Glyph = glyph } };
            item.Click += async (_, _) => await Ui.RunAsync(null, action);
            menu.Items.Add(item);
        }

        async Task Use(Func<Task<string?>> pick)
        {
            if (await pick() is { } id)
            {
                await game.SendAsync(new ChooseAvatar(id));
            }
        }

        Add(Tr("Upload a picture of you"), Glyph.Upload, () => Use(() => PicturePicker.UploadAsync(game)));
        Add(Tr("Choose from the pictures"), Glyph.Picture, () => Use(() => PicturePicker.ChooseAsync(game)));
        Add(Tr("Paint with AI"), Glyph.Bot, () => Use(() => PicturePicker.PaintAsync(game, string.Empty)));
        if (ChosenBy(game) is not null)
        {
            Add(game.IsDungeonMaster ? Tr("Without a picture") : Tr("Show my character instead"), Glyph.Clear, () => game.SendAsync(new ChooseAvatar(null)));
        }

        return menu;
    }

    private static string? ChosenBy(GameContext game) => game.IsDungeonMaster ? game.State.Info.DungeonMasterPictureId : game.State.Get<Member>(game.Session.MemberId)?.PictureId;
}
