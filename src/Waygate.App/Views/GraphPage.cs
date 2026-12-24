using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.App.Views;

public sealed partial class GraphPage : UserControl
{
    private const int Everything = 99;

    private readonly GameContext game;
    private readonly Selection selection;
    private readonly GraphCanvas canvas;
    private readonly Action<string> show;
    private int depth = Everything;
    private string? kind;

    public GraphPage(GameContext game, Selection selection, Action<string> show)
    {
        this.game = game;
        this.selection = selection;
        this.show = show;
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
        var feed = new Live(game, () => LiveKey.Of(this.selection.EntryId, this.depth, this.kind, game.State.All<CatalogEntry>(), game.State.All<Battle>().Where(b => b.Status == BattleStatus.Prepared).Select(b => (b.Id, b.Name, b.Notes)), game.Heroes.Select(h => (h.Name, h.Backstory, h.PortraitId))), this.Feed);
        var detail = new Live(game, () => LiveKey.Of(this.selection.EntryId, this.IsKnown(this.selection.EntryId)), this.Detail);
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
        (string Name, int Depth)[] ranges = [(Tr("Everything"), Everything), (Tr("One step around the selection"), 1), (Tr("Two steps"), 2), (Tr("Three steps"), 3)];
        var bar = Ui.Card(Ui.Row(10,
            Ui.Choice(ranges, ranges[0], r => r.Name, r =>
            {
                this.depth = r.Depth;
                this.game.Refresh();
            }),
            Ui.Choice<string?>([null, EntryKind.Hero, .. this.game.IsDungeonMaster ? [EntryKind.Battle] : Array.Empty<string>(), .. EntryKind.BuiltIn], null, k => k is null ? Tr("All kinds") : Tr(k), k =>
            {
                this.kind = k;
                this.game.Refresh();
            }),
            Ui.IconButton(Glyph.Fit, Tr("Show all of it"), this.canvas.FitToView)), 8);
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
        var tools = this.game.IsDungeonMaster && this.IsKnown(id) ? this.PlayTools(id) : null;
        var quick = this.game.IsDungeonMaster ? this.QuickButtons(null) : null;
        var hint = Ui.Empty(Glyph.Graph, Tr("How everything connects"), Tr("Click a dot to read about it. Drag to move around, scroll to zoom."), quick);
        var content = this.IsKnown(id) ? Ui.Scroll(Ui.Column(14, tools, this.Reading(id!)), 16) : hint;
        return new Border { Child = content, Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) };
    }

    private bool IsKnown(string? id) => id is not null && (this.game.State.Get<CatalogEntry>(id) is not null || this.game.State.Get<Character>(id) is not null || this.game.State.Get<Battle>(id) is { Status: BattleStatus.Prepared });

    private UserControl Reading(string id) => this.game.State.Get<Battle>(id) is null ? new EntryCard(this.game, id) : new BattleCard(this.game, id);

    private StackPanel PlayTools(string? id) => Ui.Column(12,
        Ui.Flow(6, Ui.Button(Tr("Open"), () => this.OpenEditor(id!), Glyph.Edit), this.game.State.Get<Battle>(id) is null ? null : Ui.Primary(Tr("Start the battle"), () => this.StartAsync(id!), Glyph.Play)),
        this.QuickButtons(id),
        new HappeningsPanel(this.game, id!, this.Select, this.StartAsync),
        Ui.Line());

    private FlowPanel QuickButtons(string? nearId) => Ui.Flow(6,
        Ui.Button(Tr("Quick event"), async () => this.SelectIfAny(await QuickEntry.CreateAsync(this.game, nearId)), Glyph.Add),
        Ui.Button(Tr("Quick battle"), async () => this.SelectIfAny((await QuickBattle.CreateAsync(this.game, nearId))?.Id), Glyph.Swords));

    private void SelectIfAny(string? id)
    {
        if (id is not null)
        {
            this.Select(id);
        }
    }

    private async Task StartAsync(string battleId)
    {
        if ((await this.game.SendAsync(new StartBattle(battleId))).IsAccepted)
        {
            this.show("table");
        }
    }
}
