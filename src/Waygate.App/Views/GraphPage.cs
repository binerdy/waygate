using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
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
    private readonly ContentControl hits = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, IsTabStop = false };
    private readonly ContentControl ranges = new() { IsTabStop = false };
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
        var feed = new Live(game, () => LiveKey.Of(this.ChosenId, this.depth, this.kind, game.State.All<CatalogEntry>(), this.Notes(), game.State.All<CatalogEntry>().Select(e => game.Marks?.IsNew(e.Id)), game.State.All<Battle>().Where(b => b.Status == BattleStatus.Prepared).Select(b => (b.Id, b.Name, b.Notes)), game.Heroes.Select(h => (h.Name, h.Backstory, h.PortraitId))), this.Feed);
        var detail = new Live(game, () => LiveKey.Of(this.ChosenId), this.Detail);
        this.Content = Ui.Columns("*,340", 0, Ui.Layers(this.canvas, feed, this.Tools()), detail);
        this.Loaded += async (_, _) =>
        {
            await Task.Delay(400);
            this.canvas.FitToView();
            if (this.ChosenId is { } chosen)
            {
                this.canvas.Focus(chosen);
            }
        };
    }

    public Action<string>? EditorRequested { get; init; }

    // A battle that was started is no longer a node, but the place it was started from still is.
    private string? ChosenId => new[] { this.selection.EntryId, this.selection.PlaceId }.FirstOrDefault(this.IsKnown);

    private static string LabelOf(string label) => label switch
    {
        CampaignGraph.ContainsLabel => Tr("contains"),
        CampaignGraph.FightsLabel => Tr("fights"),
        CampaignGraph.NotesLabel => Tr("from the notes"),
        CampaignGraph.WroteLabel => Tr("wrote"),
        _ => label,
    };

    private IEnumerable<Note> Notes() => this.game.State.All<Note>().Where(n => !this.game.IsDungeonMaster || n.CharacterId is not null);

    private void Select(string id)
    {
        this.selection.EntryId = id;
        this.selection.PlaceId = this.game.State.Get<Battle>(id) is null ? id : this.selection.PlaceId;
        this.game.Refresh();
    }

    private void OpenEditor(string id) => this.EditorRequested?.Invoke(id);

    private StackPanel Tools()
    {
        this.ShowRanges();
        var find = Ui.Input(string.Empty, this.ShowHits, Tr("Find…")).At(width: 170);
        find.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter && this.HitsFor(find.Text) is [var first, ..])
            {
                e.Handled = true;
                this.Jump(first.Id);
                find.Text = string.Empty;
            }
        };
        var bar = Ui.Card(Ui.Row(10, find, this.ranges, Ui.IconButton(Glyph.Fit, Tr("Show all of it"), this.canvas.FitToView)), 8);
        return Ui.Column(6, bar.Align(HorizontalAlignment.Left, VerticalAlignment.Top), this.hits).Align(HorizontalAlignment.Left, VerticalAlignment.Top).Margin(16, 16);
    }

    private void ShowRanges()
    {
        (string Name, int Depth)[] depths = [(Tr("Everything"), Everything), (Tr("One step around the selection"), 1), (Tr("Two steps"), 2), (Tr("Three steps"), 3)];
        this.ranges.Content = Ui.Row(10,
            Ui.Choice(depths, depths[0], r => r.Name, r =>
            {
                this.depth = r.Depth;
                this.game.Refresh();
            }),
            Ui.Choice<string?>([null, EntryKind.Hero, this.game.IsDungeonMaster ? EntryKind.Battle : EntryKind.Note, .. EntryKind.BuiltIn], null, k => k is null ? Tr("All kinds") : Tr(k), k =>
            {
                this.kind = k;
                this.game.Refresh();
            }));
    }

    private IReadOnlyList<GraphNode> HitsFor(string text)
    {
        const int Few = 8;
        var search = new StorySearch(text);
        return search.IsEmpty
            ? []
            : [.. this.Whole().Nodes.Where(n => search.Matches(n.Name, this.game.State.Get<CatalogEntry>(n.Id)?.Alias)).OrderBy(n => !n.Name.StartsWith(text.Trim(), StringComparison.CurrentCultureIgnoreCase)).ThenBy(n => n.Name, Words.Order).Take(Few)];
    }

    private void ShowHits(string text)
    {
        var found = this.HitsFor(text);
        var lines = found.Select(n => Ui.Ghost(Ui.Columns("18,*,Auto", 8, Ui.Icon(StoryPage.GlyphFor(n.Kind), 13, "TextSoftBrush"), Ui.Text(Words.Known(n.Name), wraps: false), Ui.Soft(Tr(n.Kind), 11)), () => this.Jump(n.Id), n.Name));
        UIElement list = found.Count == 0 ? Ui.Soft(Tr("Nothing found.")) : Ui.Column(0, lines);
        this.hits.Content = string.IsNullOrWhiteSpace(text) ? null : Ui.Card(list, 6, "PanelRaisedBrush").At(width: 320).Align(HorizontalAlignment.Left);
    }

    private void Jump(string id)
    {
        if (this.canvas.Graph.Nodes.All(n => n.Id != id))
        {
            this.depth = Everything;
            this.kind = null;
            this.ShowRanges();
        }

        this.hits.Content = null;
        this.Select(id);
        this.canvas.Focus(id);
    }

    private CampaignGraph Whole() => CampaignGraph.Build(this.game.State, withNotes: !this.game.IsDungeonMaster);

    private Border Feed()
    {
        var start = this.depth == Everything ? null : this.ChosenId;
        var graph = CampaignGraph.Build(this.game.State, start, this.depth, !this.game.IsDungeonMaster);
        graph = graph with { Nodes = [.. graph.Nodes.Select(n => n with { Name = n.Name.Length > 0 ? Words.Known(n.Name) : Tr("Untitled") })], Edges = [.. graph.Edges.Select(e => e with { Label = LabelOf(e.Label) })] };
        if (this.kind is not null)
        {
            var nodes = graph.Nodes.Where(n => n.Kind == this.kind || n.Id == this.ChosenId).ToList();
            var ids = nodes.Select(n => n.Id).ToHashSet();
            graph = new CampaignGraph(nodes, [.. graph.Edges.Where(e => ids.Contains(e.FromId) && ids.Contains(e.ToId))]);
        }

        this.canvas.Graph = graph;
        this.canvas.SelectedId = this.ChosenId;
        this.canvas.Fresh = graph.Nodes.Where(n => this.game.Marks?.IsNew(n.Id) == true).Select(n => n.Id).ToHashSet();
        return new Border { IsHitTestVisible = false };
    }

    private Border Detail()
    {
        var id = this.ChosenId;
        var tools = this.game.IsDungeonMaster && this.IsKnown(id) ? this.PlayTools(id) : null;
        var quick = this.game.IsDungeonMaster ? this.QuickButtons(null) : null;
        var hint = Ui.Empty(Glyph.Graph, Tr("How everything connects"), Tr("Click a dot to read about it. Drag to move around, scroll to zoom."), quick);
        var content = this.IsKnown(id) ? Ui.Scroll(Ui.Column(14, tools, this.Reading(id!)), 16) : hint;
        return new Border { Child = content, Background = Ui.Brush("PanelBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(1, 0, 0, 0) };
    }

    private bool IsKnown(string? id) => id is not null && (this.game.State.Get<CatalogEntry>(id) is not null || this.game.State.Get<Character>(id) is not null || (!this.game.IsDungeonMaster && this.game.State.Get<Note>(id) is not null) || this.game.State.Get<Battle>(id) is { Status: BattleStatus.Prepared });

    private UserControl Reading(string id) => this.game.State.Documents.GetValueOrDefault(id) switch
    {
        Battle => new BattleCard(this.game, id),
        Note => new NoteCard(this.game, id),
        _ => new EntryCard(this.game, id),
    };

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
