using Waygate.App.Services;
using Waygate.App.Theming;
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
        var column = Ui.Column(18, Ui.Title("Settings"), game.IsDungeonMaster ? this.Campaign() : null, SettingsView.Build(game.Services, game), Ui.Soft(game.Pack.Attribution, 12));
        column.MaxWidth = 760;
        this.Content = Ui.Scroll(column, 24);
    }

    private Border Campaign()
    {
        var draft = new Draft<Core.Campaigns.CampaignInfo>(this.game, this.game.State.Info, i => new PutDocument(i, "Change the campaign"));
        var info = draft.Value;
        return Ui.Section("Campaign", Ui.Column(12,
            Ui.Input(info.Name, t => draft.Edit(i => i with { Name = t }), header: "Name"),
            Ui.Input(info.Summary, t => draft.Edit(i => i with { Summary = t }), "What your players read when they join", true, "Summary"),
            Ui.Choice(ThemePalette.All, ThemePalette.Find(info.Theme), p => p.Name, p => draft.Edit(i => i with { Theme = p.Id }), "Look of the table"),
            Ui.Toggle("Players may enter results of real dice", info.AllowsPhysicalDice, on => draft.Edit(i => i with { AllowsPhysicalDice = on })),
            Ui.Soft($"Rules: {this.game.Pack.Name}"),
            Ui.Button("Save a copy of the campaign", this.ExportAsync, Glyph.Upload).Align(HorizontalAlignment.Left)));
    }

    private async Task ExportAsync()
    {
        if (this.game.Session is CampaignSession own && await Files.PickTargetAsync(this.game.State.Info.Name, CampaignStore.Extension) is { } path)
        {
            own.Store.CopyTo(path);
            Toaster.Say("Saved. The file contains everything, including pictures.");
        }
    }
}
