using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Campaigns;

namespace Waygate.App.Views;

// Who is here: the role or the character on top, the person small below.
public static class SeatRow
{
    private const double FaceSize = 32;

    public static LiveKey KeyOf(GameContext game) => LiveKey.Of(
        game.State.Info.DungeonMaster,
        Avatar.OfDungeonMaster(game),
        game.Session.OnlineMemberIds,
        game.State.All<Member>().Select(m => (m.Id, m.Name, m.IsApproved, Avatar.PictureOf(game, m), m.PictureId)),
        game.Heroes.Select(h => (h.Name, h.MemberId)));

    public static UIElement? OwnSeat(GameContext game) => game.State.Get<Member>(game.Session.MemberId) is { } member
        ? Own(game, Seat(Avatar.Build(game, Avatar.PictureOf(game, member), member.Name, FaceSize), member.Name, string.Empty, false))
        : null;

    public static StackPanel Build(GameContext game)
    {
        var players = game.State.All<Member>().Where(m => m.IsApproved).OrderBy(m => m.Name, StringComparer.CurrentCulture).Select(m =>
        {
            var heroes = string.Join(", ", game.Heroes.Where(h => h.MemberId == m.Id && h.Name.Length > 0).Select(h => h.Name));
            var face = Avatar.Build(game, Avatar.PictureOf(game, m), heroes.Length > 0 ? heroes : m.Name, FaceSize);
            var isOnline = game.Session.OnlineMemberIds.Contains(m.Id);
            var seat = heroes.Length > 0 ? Seat(face, heroes, m.Name, isOnline) : Seat(face, m.Name, Tr("no character yet"), isOnline);
            return m.Id == game.Session.MemberId && !game.IsDungeonMaster ? (UIElement)Own(game, seat) : seat;
        });
        var info = game.State.Info;
        var leader = Seat(Avatar.Build(game, Avatar.OfDungeonMaster(game), info.DungeonMaster.Length > 0 ? info.DungeonMaster : Tr("Dungeon Master"), FaceSize), Tr("Dungeon Master"), info.DungeonMaster, true);
        return Ui.Row(6, [game.IsDungeonMaster ? Own(game, leader) : leader, .. players]);
    }

    private static Button Own(GameContext game, Border seat)
    {
        var button = Ui.Ghost(seat, () => { }, Tr("Choose your picture"));
        button.Padding = default;
        button.CornerRadius = seat.CornerRadius;
        button.Flyout = AvatarMenu.Build(game);
        seat.Tip(Tr("Choose your picture"));
        return button;
    }

    private static Border Seat(Border face, string title, string person, bool isOnline)
    {
        face.Opacity = isOnline ? 1 : 0.55;
        var dot = new Border
        {
            Width = 11,
            Height = 11,
            CornerRadius = new CornerRadius(5.5),
            Background = Ui.Brush(isOnline ? "SuccessBrush" : "LineBrush"),
            BorderBrush = Ui.Brush("PanelRaisedBrush"),
            BorderThickness = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, -2, -1),
        };
        var picture = new Grid { VerticalAlignment = VerticalAlignment.Center };
        picture.Children.Add(face);
        picture.Children.Add(dot);
        var names = Ui.Column(0,
            Ui.Text(title, 13, isOnline ? "TextBrush" : "TextSoftBrush", true, false),
            person.Length > 0 ? Ui.Soft(person, 11, false) : null).At(maxWidth: 130);
        names.VerticalAlignment = VerticalAlignment.Center;
        return new Border
        {
            Child = Ui.Row(8, picture, names),
            Background = Ui.Brush("PanelRaisedBrush"),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(6, 3, 10, 4),
        }.Tip(isOnline ? Tr($"{title} · {person} · online") : Tr($"{title} · {person} · offline"));
    }
}
