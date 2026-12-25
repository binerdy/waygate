using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;

namespace Waygate.App.Views;

public sealed partial class PartyView : UserControl
{
    private readonly GameContext game;
    private readonly Action<string> show;

    public PartyView(GameContext game, Action<string> show)
    {
        this.game = game;
        this.show = show;
        this.Content = new Live(game, () => LiveKey.Of(game.Heroes, game.State.Info, game.State.All<Member>().Select(m => m.Name), this.LastScene()?.Id), this.Render);
    }

    private LogEntry? LastScene() => this.game.State.All<LogEntry>().Where(l => l is { Kind: LogKind.Story, IsForEveryone: true }).MaxBy(l => l.At);

    private UIElement Render()
    {
        var info = this.game.State.Info;
        if (this.game.Heroes.Count == 0)
        {
            return Ui.Empty(Glyph.People, info.Name, this.game.IsDungeonMaster ? Tr("Create the first characters under Heroes and invite your players under Players.") : Tr("There are no characters yet."));
        }

        var column = Ui.Column(24, this.LastScene() is { } last ? this.Scene(last) : this.Opening(info), Ui.Flow(14, this.game.Heroes.Select(this.Hero)));
        column.MaxWidth = 900;
        column.VerticalAlignment = VerticalAlignment.Center;
        column.Margin = new Thickness(32);
        return Ui.Scroll(column);
    }

    private StackPanel Opening(CampaignInfo info) => Ui.Column(24,
        Ui.Column(4, Ui.Display(info.Name, 34, "AccentBrush"), info.DungeonMaster.Length > 0 ? Ui.Soft(Tr($"Dungeon Master: {info.DungeonMaster}")) : null),
        info.Summary.Length > 0 ? Ui.Rich(info.Summary, this.game.Open, 15, "TextSoftBrush") : null);

    // Once the story runs, the table remembers where it stands instead of how it began.
    private Border Scene(LogEntry last)
    {
        var caption = Chronicle.CaptionOf(last);
        var words = last.PictureId is null ? last.Text : caption;
        var time = last.At.ToLocalTime().ToString("g", Words.Culture);
        return Ui.Card(Ui.Column(14,
            Ui.Columns("*,Auto", 12, Ui.Soft(Tr($"Last scene · {time}"), 12), Ui.Link(Tr("What happened so far"), () => this.show("chronicle"))),
            last.PictureId is null ? null : PictureDialog.Opener(this.game, last.PictureId, caption, 300),
            words.Length > 0 ? Ui.Rich(words, this.game.Open, 18) : null), 22);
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
        var button = Ui.Ghost(card, () => this.game.Open(hero.Id), hero.Name);
        button.Padding = default;
        return button;
    }
}
