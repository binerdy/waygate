using System.Diagnostics;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

namespace Waygate.App.Views;

public sealed partial class CampaignSettingsPage : UserControl
{
    private readonly GameContext game;

    public CampaignSettingsPage(GameContext game)
    {
        this.game = game;
        var column = Ui.Column(18, Ui.Title(Tr("Settings")), game.IsDungeonMaster ? this.Campaign() : null, this.Files(), SettingsView.Build(game.Services, game), Ui.Section(game.Pack.Name, PackCredits.Build(game.Pack)));
        column.MaxWidth = 760;
        this.Content = Ui.Scroll(column, 24);
    }

    private static void OpenFolder(string path) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

    private Border Campaign()
    {
        var draft = new Draft<Core.Campaigns.CampaignInfo>(this.game, this.game.State.Info, i => new PutDocument(i, "Change the campaign"));
        var info = draft.Value;
        return Ui.Section(Tr("Campaign"), Ui.Column(12,
            Ui.Input(info.Name, t => draft.Edit(i => i with { Name = t }), header: Tr("Name")),
            Ui.Input(info.Summary, t => draft.Edit(i => i with { Summary = t }), Tr("What your players read when they join"), true, Tr("Summary")),
            Ui.Toggle(Tr("Players may enter results of real dice"), info.AllowsPhysicalDice, on => draft.Edit(i => i with { AllowsPhysicalDice = on })),
            Ui.Label(Tr("Look of the campaign")),
            new LookEditor(this.game, draft)));
    }

    private Border? Files()
    {
        if (this.game.Session is not CampaignSession { Store: var store })
        {
            return null;
        }

        return Ui.Section(Tr("Files and playthroughs"), Ui.Column(12,
            Ui.Soft(Tr("The campaign is a folder of text files. You can change them with Notepad while Waygate is open; what you save appears here at once.")),
            Ui.Flow(8,
                Ui.Button(Tr("Open the folder"), () => OpenFolder(store.Path), Glyph.Library),
                Ui.Button(Tr("Save a copy"), () => this.ExportAsync(store), Glyph.Upload)),
            Ui.Soft(Tr($"This playthrough is called {store.Playthrough}. Others with their own heroes are on the start page.")),
            Ui.Button(Tr("Begin new playthroughs like this"), async () =>
            {
                if (await Ask.ConfirmAsync(Tr("Begin new playthroughs like this?"), Tr("Every new playthrough will start with the heroes of this one as they are now, without their players, and with what they know."), Tr("Keep as start")))
                {
                    await Task.Run(store.KeepAsStart);
                    Toaster.Say(Tr("Saved."));
                }
            }, Glyph.Person).Align(HorizontalAlignment.Left)));
    }

    private async Task ExportAsync(CampaignStore store)
    {
        var withPlaythroughs = true;
        var form = Ui.Column(10, Ui.Tick(Tr("With all playthroughs"), withPlaythroughs, on => withPlaythroughs = on), Ui.Soft(Tr("Leave them out to give the campaign to somebody else. Playthroughs contain your players' heroes, notes and the invitation.")));
        if (await Ask.ShowAsync(Tr("Save a copy"), form.At(width: 420), Tr("Save")) && await Services.Files.PickTargetAsync(this.game.State.Info.Name, CampaignStore.Extension) is { } path)
        {
            await Task.Run(() => store.CopyTo(path, withPlaythroughs));
            Toaster.Say(Tr("Saved. The file contains everything, including pictures."));
        }
    }
}
