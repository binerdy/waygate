using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class MapsPage : UserControl
{
    private static readonly string[] Icons = [MapStage.Pin, "🏰", "🏠", "🍺", "⚓", "⛵", "🌲", "⛰", "💀", "💰", "🔥", "❓", "🚪", "⚔"];

    private readonly GameContext game;
    private readonly Selection selection;
    private MapTool tool;

    public MapsPage(GameContext game, Selection selection)
    {
        this.game = game;
        this.selection = selection;
        var list = new Live(game, () => LiveKey.Of(this.Map?.Id, this.Maps().Select(m => (m.Id, m.Name))), this.List);
        var editor = new Live(game, () => LiveKey.Of(this.Map?.Id), this.Editor);
        this.Content = Ui.Columns("230,*", 0, new Border { Child = list, Padding = new Thickness(14), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(0, 0, 1, 0) }, editor);
    }

    private GameMap? Map => this.game.State.Get<GameMap>(this.selection.MapId);

    private static GameMap Paint(GameMap map, IReadOnlyCollection<Cell> cells, MapTool tool) => map with
    {
        Walls = tool == MapTool.Walls ? [.. map.Walls.Union(cells)] : [.. map.Walls.Except(cells)],
        DifficultTerrain = tool == MapTool.DifficultTerrain ? [.. map.DifficultTerrain.Union(cells)] : [.. map.DifficultTerrain.Except(cells)],
    };

    private static Cell Middle(GameMap map) => new(map.Grid.Columns / 2, map.Grid.Rows / 2);

    private List<GameMap> Maps() => [.. this.game.State.All<GameMap>().OrderBy(m => m.Name, StringComparer.CurrentCulture)];

    private void Select(string id)
    {
        this.selection.MapId = id;
        this.game.Refresh();
    }

    private StackPanel List() => Ui.Column(8, [
        Ui.Primary(Tr("Map from a picture"), async () =>
        {
            if (await Files.PickPictureAsync() is { } file)
            {
                var pictureId = await this.game.AddPictureAsync(file.Bytes, file.Name);
                var picture = this.game.Session.State.Get<Picture>(pictureId);
                await this.AddAsync(new GameMap { Name = file.Name, PictureId = pictureId, Grid = picture is null ? new MapGrid() : PicturesPage.GridFor(picture) });
            }
        }, Glyph.Upload),
        Ui.Button(Tr("Empty battleground"), () => this.AddAsync(new GameMap { Name = Tr("Battleground") }), Glyph.Add),
        .. this.Maps().Select(m => Ui.Pick(Ui.Text(m.Name, wraps: false), m.Id == this.Map?.Id, () => this.Select(m.Id), m.Name)),
    ]);

    private async Task AddAsync(GameMap map)
    {
        await this.game.SendAsync(new PutDocument(map, $"Add {map.Name}"));
        this.Select(map.Id);
    }

    private UIElement Editor()
    {
        if (this.Map is not { } first)
        {
            return Ui.Empty(Glyph.Map, Tr("Maps"), Tr("Upload a battleground, a town or a world map and lay a grid over it. Without a picture you get an empty field."));
        }

        var draft = new Draft<GameMap>(this.game, first, m => new PutDocument(m, $"Edit {m.Name}"));
        var board = new BoardCanvas { PictureLoader = this.game.PictureBytesAsync, MayDrag = _ => true, SeesThroughFog = true };
        void Show()
        {
            board.Map = draft.Value;
            board.Tokens = MapStage.TokensOf(this.game, draft.Value);
        }

        void Edit(Func<GameMap, GameMap> edit, bool rebuilds = false)
        {
            draft.Edit(edit, rebuilds);
            Show();
        }

        board.TokenDropped += (_, e) => Edit(m => m with { Markers = [.. m.Markers.Select(o => o.Id == e.TokenId ? o with { Cell = e.Cell } : o)] });
        var fog = new FogTools(this.game, board, () => draft.Value, () => [], change =>
        {
            Edit(change, true);
            return Task.CompletedTask;
        });
        fog.Opened += (_, _) =>
        {
            this.tool = MapTool.Move;
            board.StressesTerrain = false;
        };
        board.CellsPainted += (_, e) =>
        {
            var chosen = this.tool;
            if (chosen != MapTool.Move)
            {
                Edit(m => Paint(m, e.Cells, chosen));
            }
        };
        this.tool = MapTool.Move;
        var side = new Live(this.game, () => LiveKey.Of(draft.Sync()), () =>
        {
            Show();
            return this.Panel(draft, board, fog, Edit);
        });
        this.Loaded += (_, _) => board.FitToView();
        return Ui.Columns("*,320", 0, Ui.Layers(board, fog.Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(10, 10)), new Border { Child = Ui.Scroll(side, 16), Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) });
    }

    private StackPanel Panel(Draft<GameMap> draft, BoardCanvas board, FogTools fog, Action<Func<GameMap, GameMap>, bool> edit)
    {
        var map = draft.Value;
        void Grid(Func<MapGrid, MapGrid> change) => edit(m => m with { Grid = change(m.Grid) }, false);
        var isShown = this.game.State.Scene is { Kind: SceneKind.Map } scene && scene.TargetId == map.Id;
        var tools = Enum.GetValues<MapTool>().Select(t => Ui.Button(t switch
        {
            MapTool.Move => Tr("Move"),
            MapTool.Walls => Tr("Walls"),
            MapTool.DifficultTerrain => Tr("Difficult"),
            _ => Tr("Erase"),
        }, () =>
        {
            fog.Close();
            this.tool = t;
            board.ShowsGridEditing = t != MapTool.Move;
            board.StressesTerrain = t != MapTool.Move;
            edit(m => m, true);
        }, ink: this.tool == t ? "AccentBrush" : "TextBrush"));
        return Ui.Column(16,
            Ui.Input(map.Name, t => edit(m => m with { Name = t }, false), header: Tr("Name")),
            Ui.Flow(6, Ui.Primary(isShown ? Tr("Players see it") : Tr("Show to players"), async () =>
            {
                await draft.FlushAsync();
                await ShowDialog.OpenAsync(this.game, SceneKind.Map, map.Id, map.Name);
            }, Glyph.Eye), Ui.Button(Tr("Battle here"), async () =>
            {
                await draft.FlushAsync();
                var battle = new Battle { Name = Tr($"Battle at {map.Name}"), MapId = map.Id };
                await this.game.SendAsync(new PutDocument(battle, "Prepare a battle"));
                this.game.Open(battle.Id);
            }, Glyph.Swords), Ui.IconButton(Glyph.Fit, Tr("Show all of it"), board.FitToView), Ui.IconButton(Glyph.Delete, Tr("Remove"), async () =>
            {
                if (await Ask.ConfirmAsync(Tr("Remove this map?"), Tr("You can undo this."), Tr("Remove")))
                {
                    await this.game.SendAsync(new RemoveDocument(map.Id));
                }
            })),
            Ui.Label(Tr("Grid")),
            Ui.Flow(8,
                Ui.Number(map.Grid.CellSize, n => Grid(g => g with { CellSize = Math.Clamp(n ?? 64, 8, 1000) }), Tr("Cell size (px)"), 110),
                Ui.Number(map.Grid.FeetPerCell, n => Grid(g => g with { FeetPerCell = Math.Max(1, (int)(n ?? 5)) }), Tr("Feet per cell"), 110),
                Ui.Number(map.Grid.Columns, n => Grid(g => g with { Columns = Math.Clamp((int)(n ?? 24), 1, 200) }), Tr("Columns"), 110),
                Ui.Number(map.Grid.Rows, n => Grid(g => g with { Rows = Math.Clamp((int)(n ?? 16), 1, 200) }), Tr("Rows"), 110),
                Ui.Number(map.Grid.OffsetX, n => Grid(g => g with { OffsetX = Math.Clamp(n ?? 0, -5000, 5000) }), Tr("Shift right"), 110),
                Ui.Number(map.Grid.OffsetY, n => Grid(g => g with { OffsetY = Math.Clamp(n ?? 0, -5000, 5000) }), Tr("Shift down"), 110)),
            Ui.Tick(Tr("Show the grid"), map.Grid.IsVisible, on => Grid(g => g with { IsVisible = on })),
            Ui.Label(Tr("Draw on the map")),
            Ui.Flow(6, tools),
            Ui.Soft(Tr("Nobody walks through walls; difficult ground costs double."), 12),
            Ui.Label(Tr("On the map")),
            Ui.Column(8, map.Markers.Select(k => this.Marker(k, edit))),
            Ui.Button(Tr("Add a marker"), () => edit(m => m with { Markers = [.. m.Markers, new MapMarker { Label = Tr("Here"), Cell = Middle(m) }] }, true), Glyph.Add),
            this.PeoplePicker(edit));
    }

    private ComboBox PeoplePicker(Action<Func<GameMap, GameMap>, bool> edit)
    {
        var people = this.game.Heroes.Select(h => (h.Id, h.Name, "#2F6FB0")).Concat(this.game.State.All<CatalogEntry>().OrderBy(e => e.Name, StringComparer.CurrentCulture).Select(e => (e.Id, e.Name, "#A23B2A"))).ToList();
        return Ui.Choice(people, default, p => p.Name, p => edit(m => m with { Markers = [.. m.Markers, new MapMarker { TargetId = p.Id, Color = p.Item3, Cell = Middle(m) }] }, true), placeholder: Tr("Add a person or place…")).At(width: 270);
    }

    private Border Marker(MapMarker marker, Action<Func<GameMap, GameMap>, bool> edit)
    {
        void Change(Func<MapMarker, MapMarker> change, bool rebuilds = false) => edit(m => m with { Markers = [.. m.Markers.Select(o => o.Id == marker.Id ? change(o) : o)] }, rebuilds);
        return Ui.Card(Ui.Column(6,
            Ui.Columns("*,Auto,Auto", 4,
                marker.TargetId is { } target ? Ui.Link(this.game.NameOf(target), () => this.game.Open(target)) : Ui.Input(marker.Label, t => Change(m => m with { Label = t }), Tr("Label")),
                Ui.IconButton(marker.IsHidden ? Glyph.EyeOff : Glyph.Eye, marker.IsHidden ? Tr("Players do not see it") : Tr("Players see it"), () => Change(m => m with { IsHidden = !m.IsHidden }, true)),
                Ui.IconButton(Glyph.Clear, Tr("Remove"), () => edit(m => m with { Markers = [.. m.Markers.Where(o => o.Id != marker.Id)] }, true))),
            Ui.Choice(Icons, marker.Icon, i => i == MapStage.Pin && marker.TargetId is not null ? Tr("Its own sign") : i, i => Change(m => m with { Icon = i }))), 8, "PanelRaisedBrush");
    }
}
