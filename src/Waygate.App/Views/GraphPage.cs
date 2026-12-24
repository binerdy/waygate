using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;

namespace Waygate.App.Views;

public sealed partial class GraphPage : UserControl
{
    private const int Everything = 99;

    private readonly GameContext game;
    private readonly Selection selection;
    private readonly GraphCanvas canvas;
    private int depth = Everything;
    private string? kind;

    public GraphPage(GameContext game, Selection selection)
    {
        this.game = game;
        this.selection = selection;
        this.canvas = new GraphCanvas();
        this.canvas.NodeInvoked += (_, e) => this.Select(e.NodeId);
        this.canvas.NodeOpened += (_, e) =>
        {
            this.Select(e.NodeId);
            if (game.IsDungeonMaster)
            {
                this.DispatcherQueue.TryEnqueue(() => this.OpenEditor(e.NodeId));
            }
        };
        var feed = new Live(game, () => LiveKey.Of(this.selection.EntryId, this.depth, this.kind, game.State.All<CatalogEntry>(), game.Heroes.Select(h => (h.Name, h.Backstory, h.PortraitId))), this.Feed);
        var detail = new Live(game, () => LiveKey.Of(this.selection.EntryId), this.Detail);
        this.Content = Ui.Columns("*,340", 0, Ui.Layers(this.canvas, feed, this.Tools()), detail);
        this.Loaded += async (_, _) =>
        {
            await Task.Delay(400);
            this.canvas.FitToView();
        };
    }

    public Action<string>? EditorRequested { get; init; }

    private void Select(string id)
    {
        this.selection.EntryId = id;
        this.game.Refresh();
    }

    private void OpenEditor(string id) => this.EditorRequested?.Invoke(id);

    private Border Tools()
    {
        (string Name, int Depth)[] ranges = [("Everything", Everything), ("One step around the selection", 1), ("Two steps", 2), ("Three steps", 3)];
        var bar = Ui.Card(Ui.Row(10,
            Ui.Choice(ranges, ranges[0], r => r.Name, r =>
            {
                this.depth = r.Depth;
                this.game.Refresh();
            }),
            Ui.Choice<string?>([null, EntryKind.Hero, .. EntryKind.BuiltIn], null, k => k ?? "All kinds", k =>
            {
                this.kind = k;
                this.game.Refresh();
            }),
            Ui.IconButton(Glyph.Fit, "Show all of it", this.canvas.FitToView)), 8);
        return bar.Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(16, 16);
    }

    private Border Feed()
    {
        var start = this.depth == Everything ? null : this.selection.EntryId;
        var graph = CampaignGraph.Build(this.game.State, start, this.depth);
        if (this.kind is not null)
        {
            var nodes = graph.Nodes.Where(n => n.Kind == this.kind || n.Id == this.selection.EntryId).ToList();
            var ids = nodes.Select(n => n.Id).ToHashSet();
            graph = new CampaignGraph(nodes, [.. graph.Edges.Where(e => ids.Contains(e.FromId) && ids.Contains(e.ToId))]);
        }

        this.canvas.Graph = graph;
        this.canvas.SelectedId = this.selection.EntryId;
        return new Border { IsHitTestVisible = false };
    }

    private Border Detail()
    {
        var id = this.selection.EntryId;
        var isKnown = id is not null && (this.game.State.Get<CatalogEntry>(id) is not null || this.game.State.Get<Character>(id) is not null);
        var content = isKnown
            ? this.Reading(id!)
            : Ui.Empty(Glyph.Graph, "How everything connects", "Click a dot to read about it. Drag to move around, scroll to zoom.");
        return new Border { Child = content, Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) };
    }

    private ScrollViewer Reading(string id) => Ui.Scroll(Ui.Column(14, this.game.IsDungeonMaster ? Ui.Button("Open", () => this.OpenEditor(id), Glyph.Edit).Align(HorizontalAlignment.Left) : null, new EntryCard(this.game, id)), 18);
}
