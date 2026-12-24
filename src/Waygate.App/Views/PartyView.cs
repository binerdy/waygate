using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;

namespace Waygate.App.Views;

public sealed partial class PartyView : UserControl
{
    private readonly GameContext game;

    public PartyView(GameContext game)
    {
        this.game = game;
        this.Content = new Live(game, () => LiveKey.Of(game.Heroes, game.State.Info, game.State.All<Member>().Select(m => m.Name)), this.Render);
    }

    private UIElement Render()
    {
        var info = this.game.State.Info;
        if (this.game.Heroes.Count == 0)
        {
            return Ui.Empty(Glyph.People, info.Name, this.game.IsDungeonMaster ? Tr("Create the first characters under Heroes and invite your players under Players.") : Tr("There are no characters yet."));
        }

        var column = Ui.Column(24, Ui.Column(4, Ui.Display(info.Name, 34, "AccentBrush"), info.DungeonMaster.Length > 0 ? Ui.Soft(Tr($"Dungeon Master: {info.DungeonMaster}")) : null), info.Summary.Length > 0 ? Ui.Rich(info.Summary, this.game.Open, 15, "TextSoftBrush") : null, Ui.Flow(14, this.game.Heroes.Select(this.Hero)));
        column.MaxWidth = 900;
        column.VerticalAlignment = VerticalAlignment.Center;
        column.Margin = new Thickness(32);
        return Ui.Scroll(column);
    }

    private Button Hero(Character hero)
    {
        var sheet = this.game.SheetOf(hero);
        var knowsNumbers = this.game.IsDungeonMaster || hero.MemberId == this.game.Session.MemberId;
        var what = $"{sheet.Species?.Name} {sheet.Class?.Name}".Trim();
        var colour = hero.HitPoints * 4 <= sheet.MaxHitPoints ? "DangerBrush" : "SuccessBrush";
        var card = Ui.Card(Ui.Column(8,
            new PictureView(this.game, hero.PortraitId).At(width: 164, height: 180),
            Ui.Text(hero.Name, 16, isBold: true, wraps: false).At(maxWidth: 164),
            Ui.Soft(this.game.State.Get<Member>(hero.MemberId)?.Name ?? Tr("No player yet"), 12, false).At(maxWidth: 164),
            Ui.Soft(what.Length > 0 ? what : Tr("Not created yet"), 12, false).At(maxWidth: 164),
            knowsNumbers && hero.Status == CharacterStatus.Approved ? Ui.Meter(hero.HitPoints / (double)Math.Max(1, sheet.MaxHitPoints), colour) : null), 12);
        return Ui.Ghost(card, () => this.game.Open(hero.Id), hero.Name);
    }
}
