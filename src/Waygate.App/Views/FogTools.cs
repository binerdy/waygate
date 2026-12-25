using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class FogTools : UserControl
{
    private readonly GameContext game;
    private readonly BoardCanvas board;
    private readonly Func<GameMap?> map;
    private readonly Func<IReadOnlyList<Cell>> known;
    private readonly Func<Func<GameMap, GameMap>, Task> edit;
    private bool uncovers = true;
    private bool isFreehand;

    public FogTools(GameContext game, BoardCanvas board, Func<GameMap?> map, Func<IReadOnlyList<Cell>> known, Func<Func<GameMap, GameMap>, Task>? edit = null)
    {
        this.game = game;
        this.board = board;
        this.map = map;
        this.known = known;
        this.edit = edit ?? this.SaveAsync;
        board.CellsPainted += async (_, e) => await Ui.RunAsync(null, () => this.PaintAsync(e.Cells));
        this.Content = new Live(game, () => LiveKey.Of(map()?.Id, map()?.HasFog, this.IsOpen, this.uncovers, this.isFreehand), this.Render);
    }

    public event EventHandler? Opened;

    public bool IsOpen { get; private set; }

    public void Close() => this.Open(false);

    private static IReadOnlyList<Cell> All(GameMap map) => [.. Enumerable.Range(0, map.Grid.Columns * map.Grid.Rows).Select(i => new Cell(i % map.Grid.Columns, i / map.Grid.Columns))];

    private static Button Choice(string text, bool isOn, Action action)
    {
        var button = Ui.Button(text, action, ink: isOn ? "AccentBrush" : "TextBrush");
        button.BorderBrush = Ui.Brush(isOn ? "AccentBrush" : "LineBrush");
        button.Padding = new Thickness(10, 5, 10, 6);
        return button;
    }

    private static Button Rare(string text, Action action)
    {
        var button = Ui.Link(text, action);
        button.Padding = new Thickness(4, 6, 4, 6);
        return button;
    }

    private UIElement? Render()
    {
        if (this.map() is not { } shown)
        {
            return null;
        }

        if (!this.IsOpen)
        {
            return Ui.IconButton(Glyph.Cloud, Tr("Fog: decide what your players see of the map"), () => this.Open(true), shown.HasFog ? "AccentBrush" : "TextBrush");
        }

        Panel tools = shown.HasFog
            ? Ui.Flow(6,
                Choice(Tr("Uncover"), this.uncovers, () => this.Set(() => this.uncovers = true)),
                Choice(Tr("Cover"), !this.uncovers, () => this.Set(() => this.uncovers = false)),
                Choice(Tr("Freehand"), this.isFreehand, () => this.Set(() => this.isFreehand = !this.isFreehand)),
                Rare(Tr("Uncover all"), () => _ = this.ChangeAsync(m => m with { Uncovered = All(m) })),
                Rare(Tr("Cover all"), () => _ = this.ChangeAsync(m => m with { Uncovered = [] })),
                Rare(Tr("No more fog"), () => _ = this.LiftAsync()),
                Ui.IconButton(Glyph.Clear, Tr("Done"), this.Close))
            : Ui.Columns("*,Auto,Auto", 10,
                Ui.Soft(Tr("Your players see only darkness, until you uncover a place.")),
                Ui.Primary(Tr("Cover this map"), () => this.ChangeAsync(m => m with { HasFog = true, Uncovered = m.Uncovered.Count > 0 ? m.Uncovered : [.. this.known().Where(c => m.Grid.Contains(c)).Distinct()] }), Glyph.Cloud),
                Ui.IconButton(Glyph.Clear, Tr("Close"), this.Close));
        return Ui.Card(tools, 8, "PanelRaisedBrush").At(maxWidth: 640);
    }

    private void Open(bool isOpen)
    {
        if (this.IsOpen == isOpen)
        {
            return;
        }

        this.IsOpen = isOpen;
        this.Set(() => { });
        if (isOpen)
        {
            this.Opened?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Set(Action change)
    {
        change();
        this.board.ShowsGridEditing = this.IsOpen && this.map() is { HasFog: true };
        this.board.PaintsRectangles = this.IsOpen && !this.isFreehand;
        this.game.Refresh();
    }

    private async Task ChangeAsync(Func<GameMap, GameMap> change)
    {
        await this.edit(change);
        this.Set(() => { });
    }

    private async Task LiftAsync()
    {
        await this.ChangeAsync(m => m with { HasFog = false });
        this.Close();
    }

    private Task PaintAsync(IReadOnlyCollection<Cell> cells) => this.IsOpen
        ? this.ChangeAsync(m => m with { Uncovered = this.uncovers ? [.. m.Uncovered.Union(cells)] : [.. m.Uncovered.Except(cells)] })
        : Task.CompletedTask;

    private async Task SaveAsync(Func<GameMap, GameMap> change)
    {
        if (this.map() is { } shown && this.game.Session.State.Get<GameMap>(shown.Id) is { } latest)
        {
            await this.game.SendAsync(new PutDocument(change(latest), $"Change the fog of {latest.Name}"));
        }
    }
}
