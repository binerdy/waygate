using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// A map outside of battles, for example a town with everyone's position.
public sealed partial class MapStage : UserControl
{
    private readonly GameContext game;
    private readonly string mapId;
    private readonly BoardCanvas board;

    public MapStage(GameContext game, string mapId)
    {
        this.game = game;
        this.mapId = mapId;
        this.board = new BoardCanvas { PictureLoader = game.PictureBytesAsync, CanDragTokens = game.IsDungeonMaster };
        this.board.TokenDropped += async (_, e) => await this.MoveAsync(e.TokenId, e.Cell);
        this.board.TokenTapped += (_, e) =>
        {
            if (this.Map?.Markers.FirstOrDefault(m => m.Id == e.TokenId)?.TargetId is { } target)
            {
                game.Open(target);
            }
        };
        this.Content = Ui.Layers(this.board, new Live(game, () => LiveKey.Of(this.Map), this.Update));
    }

    private GameMap? Map => this.game.State.Get<GameMap>(this.mapId);

    public static BoardToken TokenFor(GameContext game, MapMarker marker) => new()
    {
        Id = marker.Id,
        Label = marker.Label.Length > 0 ? marker.Label : game.NameOf(marker.TargetId),
        Icon = marker.TargetId is null ? marker.Icon : string.Empty,
        Color = marker.Color,
        Cell = marker.Cell,
        Size = marker.Size,
        IsHidden = marker.IsHidden,
        PictureId = game.State.Get<Core.Characters.Character>(marker.TargetId)?.PortraitId ?? (game.State.Get<CatalogEntry>(marker.TargetId)?.PictureIds is [var picture, ..] ? picture : null),
    };

    private Border Update()
    {
        this.board.Map = this.Map;
        this.board.Tokens = [.. (this.Map?.Markers ?? []).Select(m => TokenFor(this.game, m))];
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
