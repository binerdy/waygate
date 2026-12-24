using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Views;

// What a player sees before having a character.
public sealed partial class LobbyView : UserControl
{
    private readonly GameContext game;
    private readonly Func<Task> leave;

    public LobbyView(GameContext game, Func<Task> leave)
    {
        this.game = game;
        this.leave = leave;
        this.Content = new Live(game, () => LiveKey.Of(game.Session.Status, game.State.Info, game.Heroes, this.Error), this.Render);
    }

    private string? Error => (this.game.Session as RemoteSession)?.LastError;

    private UIElement Render()
    {
        var back = Ui.Button("Back", this.leave, Glyph.Back);
        var name = (this.game.Session as RemoteSession)?.CampaignName ?? this.game.State.Info.Name;
        if (this.game.Session.Status == ConnectionStatus.WaitingForApproval)
        {
            return Ui.Empty(Glyph.People, name, "You knocked. Your Dungeon Master has to let you in once, then you are part of the table.", back);
        }

        if (this.game.Session.Status != ConnectionStatus.Online && this.game.Heroes.Count == 0)
        {
            return Ui.Empty(Glyph.Refresh, name, this.Error ?? "Looking for the table. Is your Dungeon Master online?", back);
        }

        var free = this.game.Heroes.Where(c => c.MemberId is null).ToList();
        if (free.Count == 0)
        {
            return Ui.Empty(Glyph.Person, name, "There is no free character yet. Ask your Dungeon Master to add one; it appears here by itself.", back);
        }

        var seats = Ui.Flow(14, free.Select(this.Seat));
        var column = Ui.Column(20, Ui.Title(name), this.game.State.Info.Summary.Length > 0 ? Ui.Soft(this.game.State.Info.Summary, 15) : null, Ui.Heading("Who will you be?"), seats, back.Align(HorizontalAlignment.Left));
        column.MaxWidth = 900;
        column.Margin = new Thickness(32, 60, 32, 32);
        return Ui.Scroll(column);
    }

    private Border Seat(Character character)
    {
        var state = character.Status == CharacterStatus.Approved ? "Ready to play" : "Waiting for a story";
        return Ui.Card(Ui.Column(12, Ui.Icon(Glyph.Person, 30, "AccentBrush").Align(HorizontalAlignment.Left), Ui.Heading(character.Name.Length > 0 ? character.Name : "Unnamed"), Ui.Soft(state), Ui.Primary("Choose", () => this.game.SendAsync(new ClaimCharacter(character.Id)))), 22).At(width: 220);
    }
}
