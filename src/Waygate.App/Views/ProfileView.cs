using Waygate.App.Services;
using Waygate.App.Toolkit;

namespace Waygate.App.Views;

public static class ProfileView
{
    private const int LongestName = 60;

    // Without a name the dialog stays open: everyone in a campaign is shown by it.
    public static async Task ShowAsync(AppServices services)
    {
        var isNew = services.Settings.Name.Length == 0;
        var name = services.Settings.Name;
        var dialog = Ask.Dialog(isNew ? Tr("Welcome! Who are you?") : Tr("Your profile"), new Border(), Tr("Save"), isNew ? string.Empty : Tr("Cancel"));
        var box = Ui.Input(name, t =>
        {
            name = t.Trim();
            dialog.IsPrimaryButtonEnabled = name.Length > 0;
        }, Tr("For example Robin"), header: Tr("Your name"));
        box.MaxLength = LongestName;
        dialog.IsPrimaryButtonEnabled = name.Length > 0;
        dialog.Content = Ui.Column(14, box, Ui.Soft(Tr("The others see this name in small letters: below \"Dungeon Master\" in the campaigns you lead, and below your character's name in the campaigns you play in."))).At(width: 420);
        dialog.Closing += (_, e) => e.Cancel = services.Settings.Name.Length == 0 && name.Length == 0;
        if (await dialog.ShowAsync() == ContentDialogResult.Primary || isNew)
        {
            await services.ChangeAsync(s => s with { Name = name });
        }
    }
}
