using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;

namespace Waygate.App.Views;

// Who is here: the role or the character on top, the person small below.
public static class SeatRow
{
    public static LiveKey KeyOf(GameContext game) => LiveKey.Of(
        game.State.Info.DungeonMaster,
        game.Session.OnlineMemberIds,
        game.State.All<Member>().Select(m => (m.Id, m.Name, m.IsApproved)),
        game.Heroes.Select(h => (h.Name, h.MemberId)));

    public static StackPanel Build(GameContext game)
    {
        var players = game.State.All<Member>().Where(m => m.IsApproved).OrderBy(m => m.Name, StringComparer.CurrentCulture).Select(m =>
        {
            var heroes = string.Join(", ", game.Heroes.Where(h => h.MemberId == m.Id && h.Name.Length > 0).Select(h => h.Name));
            return heroes.Length > 0 ? Seat(heroes, m.Name, game.Session.OnlineMemberIds.Contains(m.Id)) : Seat(m.Name, Tr("no character yet"), game.Session.OnlineMemberIds.Contains(m.Id));
        });
        return Ui.Row(6, [Seat(Tr("Dungeon Master"), game.State.Info.DungeonMaster, true), .. players]);
    }

    private static Border Seat(string title, string person, bool isOnline)
    {
        var dot = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = Ui.Brush(isOnline ? "SuccessBrush" : "LineBrush"), VerticalAlignment = VerticalAlignment.Center };
        var names = Ui.Column(0,
            Ui.Text(title, 13, isOnline ? "TextBrush" : "TextSoftBrush", true, false),
            person.Length > 0 ? Ui.Soft(person, 11, false) : null).At(maxWidth: 130);
        names.VerticalAlignment = VerticalAlignment.Center;
        return new Border
        {
            Child = Ui.Row(8, dot, names),
            Background = Ui.Brush("PanelRaisedBrush"),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 3, 10, 4),
        }.Tip(isOnline ? Tr($"{title} · {person} · online") : Tr($"{title} · {person} · offline"));
    }
}
