using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// A map outside of battles, for example a town with everyone's position.
public sealed partial class MapStage : UserControl
{
    public const string Pin = "📍";

    private readonly GameContext game;
    private readonly string mapId;
    private readonly BoardCanvas board;

    public MapStage(GameContext game, string mapId)
    {
        this.game = game;
        this.mapId = mapId;
        this.board = new BoardCanvas { PictureLoader = game.PictureBytesAsync, MayDrag = _ => game.IsDungeonMaster, SeesThroughFog = game.IsDungeonMaster };
        this.board.TokenDropped += async (_, e) => await this.MoveAsync(e.TokenId, e.Cell);
        this.board.TokenTapped += (_, e) =>
        {
            if (this.Map?.Markers.FirstOrDefault(m => m.Id == e.TokenId)?.TargetId is { } target)
            {
                game.Open(target);
            }
        };
        var fog = game.IsDungeonMaster ? new FogTools(game, this.board, () => this.Map, this.AroundHeroes) : null;
        this.Content = Ui.Layers(this.board, new Live(game, () => LiveKey.Of(this.Map), this.Update), fog?.Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(10, 10));
    }

    private GameMap? Map => this.game.State.Get<GameMap>(this.mapId);

    public static IReadOnlyList<BoardToken> TokensOf(GameContext game, GameMap map)
    {
        ArgumentNullException.ThrowIfNull(map);
        var fog = new Fog(map);
        return [.. map.Markers.Select(m => TokenFor(game, m) with { IsHidden = m.IsHidden || fog.Hides(m) })];
    }

    private static BoardToken TokenFor(GameContext game, MapMarker marker) => new()
    {
        Id = marker.Id,
        IsMarker = true,
        Label = marker.Label.Length > 0 ? marker.Label : game.NameOf(marker.TargetId),
        Icon = marker.TargetId is null || marker.Icon != Pin ? marker.Icon : string.Empty,
        Kind = game.State.Get<CatalogEntry>(marker.TargetId)?.Kind.ToString() ?? nameof(EntryKind.Hero),
        Color = marker.Color,
        Cell = marker.Cell,
        Size = marker.Size,
        IsHidden = marker.IsHidden,
        PictureId = game.State.Get<Core.Characters.Character>(marker.TargetId)?.PortraitId ?? (game.State.Get<CatalogEntry>(marker.TargetId)?.PictureIds is [var picture, ..] ? picture : null),
    };

    private IReadOnlyList<Cell> AroundHeroes() => [.. (this.Map?.Markers ?? []).Where(m => this.game.State.Get<Core.Characters.Character>(m.TargetId) is not null).SelectMany(m => Enumerable.Range(0, 49).Select(i => new Cell(m.Cell.X - 3 + (i % 7), m.Cell.Y - 3 + (i / 7))))];

    private Border Update()
    {
        this.board.Map = this.Map;
        this.board.Tokens = TokensOf(this.game, this.Map ?? new GameMap());
        return new Border();
    }

    private async Task MoveAsync(string markerId, Cell cell)
    {
        if (this.Map is { } map)
        {
            await this.game.SendAsync(new PutDocument(map with { Markers = [.. map.Markers.Select(m => m.Id == markerId ? m with { Cell = cell } : m)] }, "Move a marker"));
        }
    }
}
