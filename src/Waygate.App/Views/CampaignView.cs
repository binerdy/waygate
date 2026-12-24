using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Views;

public sealed partial class CampaignView : UserControl
{
    private const double Narrow = 1280;

    private readonly GameContext game;
    private readonly SignalPlayer signals;
    private readonly Func<Task> leave;
    private readonly List<PageDefinition> pages;
    private readonly ContentControl page = new() { HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, IsTabStop = false };
    private readonly Border shade = new() { Background = Ui.Brush("StageBrush") };
    private readonly Selection selection = new();
    private bool? wantsActivity;
    private bool isNarrow;
    private LiveKey scene;

    public CampaignView(GameContext game, DiceStage stage, string? pageId, Func<Task> leave)
    {
        this.game = game;
        this.leave = leave;
        this.signals = new SignalPlayer(game, stage);
        this.pages = game.IsDungeonMaster ? this.DungeonMasterPages() : this.PlayerPages();
        this.PageId = this.pages.Exists(p => p.Id == pageId) ? pageId! : this.pages[0].Id;
        game.Opened += this.OnOpened;
        this.scene = SceneOf(game);
        if (!game.IsDungeonMaster)
        {
            game.Changed += this.OnChanged;
        }

        this.Content = new Live(game, () => LiveKey.Of(this.HasSeat, this.IsWaiting), () => this.HasSeat ? this.Layout() : new LobbyView(game, this.LeaveAsync));
        this.Show(this.PageId);
        this.SizeChanged += (_, e) =>
        {
            if (this.isNarrow != (e.NewSize.Width < Narrow))
            {
                this.isNarrow = !this.isNarrow;
                game.Refresh();
            }
        };
    }

    public string PageId { get; private set; }

    private bool HasSeat => this.game.IsDungeonMaster || this.game.Hero is not null;

    // The Dungeon Master has a second column of tools, so the log is the first thing to go.
    private bool ShowsActivity => this.wantsActivity ?? !(this.isNarrow && this.game.IsDungeonMaster);

    private bool IsWaiting => this.game.Session.Status == ConnectionStatus.WaitingForApproval;

    public void Stop()
    {
        this.game.Opened -= this.OnOpened;
        this.game.Changed -= this.OnChanged;
        this.signals.Stop();
    }

    private static LiveKey SceneOf(GameContext game) => LiveKey.Of(game.State.Scene.Kind, game.State.Scene.TargetId);

    private List<PageDefinition> DungeonMasterPages() =>
    [
        new("table", "Table", Glyph.Table, () => new TablePage(this.game, this.signals, this.Show)),
        new("story", "Story", Glyph.Library, () => new StoryPage(this.game, this.selection)),
        new("notes", "Notes", Glyph.Notes, () => new NotesView(this.game).Margin(24, 24, 24, 24)),
        new("graph", "Graph", Glyph.Graph, () => new GraphPage(this.game, this.selection) { EditorRequested = this.OpenEditor }),
        new("heroes", "Heroes", Glyph.Person, () => new HeroesPage(this.game, this.selection)),
        new("maps", "Maps", Glyph.Map, () => new MapsPage(this.game, this.selection)),
        new("battles", "Battles", Glyph.Swords, () => new BattlesPage(this.game, this.selection, this.Show)),
        new("pictures", "Pictures", Glyph.Picture, () => new PicturesPage(this.game)),
        new("assistant", "Assistant", Glyph.Bot, () => new AssistantPage(this.game)),
        new("rules", "Rules", Glyph.Rules, () => new RulesPage(this.game)),
        new("players", "Players", Glyph.People, () => new PlayersPage(this.game)),
        new("settings", "Settings", Glyph.Settings, () => new CampaignSettingsPage(this.game)),
    ];

    private List<PageDefinition> PlayerPages() =>
    [
        new("table", "Table", Glyph.Table, () => new TablePage(this.game, this.signals, this.Show)),
        new("hero", "Character", Glyph.Person, () => new HeroPage(this.game)),
        new("journal", "Journal", Glyph.Notes, () => new JournalPage(this.game, this.selection)),
        new("graph", "Known", Glyph.Graph, () => new GraphPage(this.game, this.selection)),
        new("rules", "Rules", Glyph.Rules, () => new RulesPage(this.game)),
        new("settings", "Settings", Glyph.Settings, () => new CampaignSettingsPage(this.game)),
    ];

    private Grid Layout()
    {
        var rail = new Live(this.game, () => LiveKey.Of(this.PageId, this.isNarrow, this.game.State.All<Member>().Count(m => !m.IsApproved), this.Waiting(), this.OpenProposals()), this.Rail);
        var activity = new Live(this.game, () => LiveKey.Of(this.ShowsActivity), () => this.ShowsActivity ? new ActivityPanel(this.game).At(width: 320) : new Border());
        var body = Ui.Columns("Auto,*,Auto", 0, rail, Ui.Layers(this.shade, this.page), activity);
        return Ui.Layers(Ui.Rows("Auto,Auto,*", 0, this.Header(), new InitiativeBar(this.game), body), new PromptLayer(this.game));
    }

    private int OpenProposals() => this.game.State.All<Proposal>().Count() + this.game.State.All<BattleProposal>().Count();

    private int Waiting() => this.game.State.All<Character>().Count(c => c.IsActive && c.Status == CharacterStatus.Submitted);

    private Border Header()
    {
        var name = new Live(this.game, () => LiveKey.Of(this.game.State.Info.Name), () => Ui.Display(this.game.State.Info.Name, 18));
        var status = new Live(this.game, () => LiveKey.Of(this.game.Session.Status, this.game.Session.OnlineMemberIds, this.game.State.All<Member>().Select(m => m.Name), this.game.Hosting?.Host), this.Status);
        var heroes = new Live(this.game, () => LiveKey.Of(this.game.OwnHeroes.Select(h => h.Name), this.game.Hero?.Id), this.HeroSwitch);
        var bar = Ui.Columns("Auto,*,Auto,Auto,Auto,Auto", 12,
            Ui.IconButton(Glyph.Home, "Back to the start page", this.LeaveAsync),
            name,
            heroes,
            status,
            this.game.IsDungeonMaster ? this.UndoButton() : null,
            Ui.IconButton(Glyph.Notes, "Show or hide the log", () =>
            {
                this.wantsActivity = !this.ShowsActivity;
                this.game.Refresh();
            }));
        return new Border { Child = bar, Padding = new Thickness(14, 8, 14, 8), Background = Ui.Brush("StageDeepBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    private Button UndoButton() => Ui.IconButton(Glyph.Undo, "Undo the last change", async () =>
    {
        if ((await this.game.SendAsync(new UndoLast())).IsAccepted)
        {
            Toaster.Say("Undone.");
        }
    });

    private UIElement HeroSwitch()
    {
        var own = this.game.OwnHeroes;
        return own.Count < 2 ? new Border() : Ui.Choice(own, this.game.Hero, h => h.Name, h => this.game.ChooseHero(h.Id));
    }

    private StackPanel Status()
    {
        if (this.game.IsDungeonMaster)
        {
            var players = this.game.State.All<Member>().Where(m => m.IsApproved).OrderBy(m => m.Name, StringComparer.CurrentCulture)
                .Select(m => Ui.Chip(m.Name, this.game.Session.OnlineMemberIds.Contains(m.Id) ? "SuccessBrush" : "PanelRaisedBrush", this.game.Session.OnlineMemberIds.Contains(m.Id) ? "OnAccentBrush" : "TextSoftBrush"));
            return Ui.Row(6, players);
        }

        return this.game.Session.Status switch
        {
            ConnectionStatus.Online => Ui.Row(6, Ui.Chip("Connected", "SuccessBrush", "OnAccentBrush")),
            ConnectionStatus.WaitingForApproval => Ui.Row(6, Ui.Chip("Waiting for the Dungeon Master")),
            _ => Ui.Row(6, Ui.Chip("Offline – trying to reconnect", "DangerBrush", "OnAccentBrush")),
        };
    }

    private Border Rail() => new()
    {
        Child = Ui.Column(3, this.pages.Select(this.RailButton)),
        Width = this.isNarrow ? 62 : 176,
        Padding = new Thickness(10),
        Background = Ui.Brush("StageDeepBrush"),
        BorderBrush = Ui.Brush("LineBrush"),
        BorderThickness = new Thickness(0, 0, 1, 0),
    };

    private Button RailButton(PageDefinition definition)
    {
        var isOpen = definition.Id == this.PageId;
        var icon = Ui.Icon(definition.Glyph, 17, isOpen ? "AccentBrush" : "TextSoftBrush");
        var label = Ui.Text(definition.Title, 14, isOpen ? "TextBrush" : "TextSoftBrush", isOpen);
        var count = this.BadgeFor(definition.Id);
        var badge = count > 0 ? Ui.Chip($"{count}", "AccentBrush", "OnAccentBrush") : null;
        Panel content = this.isNarrow
            ? Ui.Column(2, icon, badge)
            : Ui.Columns("22,*,Auto", 10, icon, label, badge);
        var button = Ui.Pick(content, isOpen, () => this.Show(definition.Id), definition.Title);
        button.Padding = new Thickness(12, 9, 10, 9);
        return this.isNarrow ? button.Tip(definition.Title) : button;
    }

    private int BadgeFor(string id) => id switch
    {
        "players" => this.game.State.All<Member>().Count(m => !m.IsApproved),
        "heroes" => this.Waiting(),
        "assistant" => this.OpenProposals(),
        _ => 0,
    };

    private void Show(string id)
    {
        this.PageId = id;
        this.shade.Opacity = id is "table" or "graph" or "maps" or "battles" ? 0 : 0.5;
        this.page.Content = this.pages.First(p => p.Id == id).Build();
        this.game.Refresh();
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        var current = SceneOf(this.game);
        if (current.Equals(this.scene))
        {
            return;
        }

        this.scene = current;
        if (this.game.State.Scene.Kind != SceneKind.Nothing && this.PageId != "table")
        {
            this.Show("table");
        }
    }

    private void OnOpened(object? sender, OpenedEventArgs e) => this.Open(e.Id);

    private void Open(string id)
    {
        var state = this.game.State;
        if (state.Get<CatalogEntry>(id) is not null)
        {
            this.selection.EntryId = id;
            if (this.PageId != "graph")
            {
                this.Show(this.game.IsDungeonMaster ? "story" : "journal");
            }
        }
        else if (state.Get<Character>(id) is not null && this.game.IsDungeonMaster)
        {
            this.selection.HeroId = id;
            this.Show("heroes");
        }
        else if (state.Get<GameMap>(id) is not null && this.game.IsDungeonMaster)
        {
            this.selection.MapId = id;
            this.Show("maps");
        }
        else if (state.Get<Battle>(id) is not null && this.game.IsDungeonMaster)
        {
            this.selection.BattleId = id;
            this.Show("battles");
        }
    }

    private void OpenEditor(string id)
    {
        this.PageId = string.Empty;
        this.Open(id);
    }

    private Task LeaveAsync() => this.leave();
}
