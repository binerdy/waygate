using Waygate.App.Controls;
using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;
using Waygate.Infrastructure.Storage;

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
    private bool hasArrived;

    public CampaignView(GameContext game, DiceStage stage, MomentStage moments, string? pageId, Func<Task> leave)
    {
        this.game = game;
        this.leave = leave;
        this.signals = new SignalPlayer(game, stage, moments);
        this.pages = game.IsDungeonMaster ? this.DungeonMasterPages() : this.PlayerPages();
        this.PageId = this.pages.Exists(p => p.Id == pageId) ? pageId! : this.pages[0].Id;
        game.Opened += this.OnOpened;
        game.Changed += this.OnChanged;
        this.Content = new Live(game, () => LiveKey.Of(this.HasSeat, this.IsWaiting), () => this.HasSeat ? this.Layout() : new LobbyView(game, this.LeaveAsync));
        this.hasArrived = game.IsDungeonMaster || (pageId is not null && game.Hero is not null);
        this.Show(this.PageId);
        this.Arrive();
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

    private static Border Badge(int count) => new()
    {
        Background = Ui.Brush("AccentBrush"),
        CornerRadius = new CornerRadius(9),
        Height = 18,
        MinWidth = 18,
        Padding = new Thickness(5, 0, 5, 0),
        Margin = new Thickness(2, -2, -2, -2),
        Child = Ui.Text($"{count}", 11, "OnAccentBrush", isBold: true).Align(HorizontalAlignment.Center),
    };

    private List<PageDefinition> DungeonMasterPages() =>
    [
        new("table", Tr("Table"), Glyph.Table, () => new TablePage(this.game, this.signals, this.Show)),
        new("story", Tr("Story"), Glyph.Library, () => new StoryPage(this.game, this.selection)),
        new("notes", Tr("Notes"), Glyph.Notes, () => new NotesView(this.game, this.selection).Margin(24, 24, 24, 24)),
        new("chronicle", Tr("Chronicle"), Glyph.History, () => new ChroniclePage(this.game)),
        new("graph", Tr("Graph"), Glyph.Graph, () => new GraphPage(this.game, this.selection, this.Show) { EditorRequested = this.OpenEditor }),
        new("heroes", Tr("Heroes"), Glyph.Person, () => new HeroesPage(this.game, this.selection)),
        new("maps", Tr("Maps"), Glyph.Map, () => new MapsPage(this.game, this.selection)),
        new("battles", Tr("Battles"), Glyph.Swords, () => new BattlesPage(this.game, this.selection, this.Show)),
        new("pictures", Tr("Pictures"), Glyph.Picture, () => new PicturesPage(this.game)),
        new("bundles", Tr("Bundles"), Glyph.Package, () => new BundlesPage(this.game)),
        new("assistant", Tr("Assistant"), Glyph.Bot, () => new AssistantPage(this.game)),
        new("rules", Tr("Rules"), Glyph.Rules, () => new RulesPage(this.game)),
        new("players", Tr("Players"), Glyph.People, () => new PlayersPage(this.game)),
        new("settings", Tr("Settings"), Glyph.Settings, () => new CampaignSettingsPage(this.game)),
    ];

    private List<PageDefinition> PlayerPages() =>
    [
        new("table", Tr("Table"), Glyph.Table, () => new TablePage(this.game, this.signals, this.Show)),
        new("hero", Tr("Character"), Glyph.Person, () => new HeroPage(this.game)),
        new("journal", Tr("Journal"), Glyph.Notes, () => new JournalPage(this.game, this.selection)),
        new("graph", Tr("Connections"), Glyph.Graph, () => new GraphPage(this.game, this.selection, this.Show)),
        new("rules", Tr("Rules"), Glyph.Rules, () => new RulesPage(this.game)),
        new("assistant", Tr("Assistant"), Glyph.Bot, () => new AssistantPage(this.game)),
        new("settings", Tr("Settings"), Glyph.Settings, () => new CampaignSettingsPage(this.game)),
    ];

    private Grid Layout()
    {
        var rail = new Live(this.game, () => LiveKey.Of(this.PageId, this.isNarrow, this.game.State.All<Member>().Count(m => !m.IsApproved), this.Waiting(), this.OpenProposals(), this.game.Assistant.IsRunning, this.game.Assistant.HasNews, this.BadgeFor("hero"), this.BadgeFor("journal"), this.BadgeFor("graph")), this.Rail);
        var activity = new Live(this.game, () => LiveKey.Of(this.ShowsActivity), () => this.ShowsActivity ? new ActivityPanel(this.game).At(width: 320) : new Border());
        var body = Ui.Columns("Auto,*,Auto", 0, rail, Ui.Layers(this.shade, this.page, this.game.IsDungeonMaster ? null : new NewsLayer(this.game, () => this.PageId == "table", () => this.Show("table"))), activity);
        return Ui.Layers(Ui.Rows("Auto,Auto,*", 0, this.Header(), new InitiativeBar(this.game, () => this.PageId, this.Show), body), new PromptLayer(this.game));
    }

    private int OpenProposals() => this.game.State.All<Proposal>().Count() + this.game.State.All<BattleProposal>().Count() + (this.game.Suggestions?.Open.Count ?? 0);

    private int Waiting() => this.game.State.All<Character>().Count(c => c.IsActive && (c.Status == CharacterStatus.Submitted || this.game.State.Get<HeroChange>(HeroChange.IdOf(c.Id)) is { IsWaiting: true }));

    private Border Header()
    {
        var name = new Live(this.game, () => LiveKey.Of(this.game.State.Info.Name), this.Title);
        var status = new Live(this.game, () => LiveKey.Of(this.game.IsAlone, this.IsWaiting, SeatRow.KeyOf(this.game)), this.Status);
        var heroes = new Live(this.game, () => LiveKey.Of(this.game.OwnHeroes.Select(h => h.Name), this.game.Hero?.Id), this.HeroSwitch);
        var bar = Ui.Columns("Auto,*,Auto,Auto,Auto,Auto", 12,
            Ui.IconButton(Glyph.Home, Tr("Back to the start page"), this.LeaveAsync),
            name,
            heroes,
            status,
            this.game.IsDungeonMaster ? this.UndoButton() : null,
            Ui.IconButton(Glyph.Notes, Tr("Show or hide the log"), () =>
            {
                this.wantsActivity = !this.ShowsActivity;
                this.game.Refresh();
            }));
        return new Border { Child = bar, Padding = new Thickness(14, 8, 14, 8), Background = Ui.Brush("StageDeepBrush"), BorderBrush = Ui.Brush("LineBrush"), BorderThickness = new Thickness(0, 0, 0, 1) };
    }

    private StackPanel Title()
    {
        var hasMany = this.game.Session is CampaignSession own && CampaignStore.Playthroughs(own.Store.Path).Count > 1;
        return Ui.Row(10, Ui.Display(this.game.State.Info.Name, 18), hasMany ? Ui.Chip(((CampaignSession)this.game.Session).Store.Playthrough) : null);
    }

    private Button UndoButton() => Ui.IconButton(Glyph.Undo, Tr("Undo the last change"), async () =>
    {
        if ((await this.game.SendAsync(new UndoLast())).IsAccepted)
        {
            Toaster.Say(Tr("Undone."));
        }
    });

    private UIElement HeroSwitch()
    {
        var own = this.game.OwnHeroes;
        return own.Count < 2 ? new Border() : Ui.Choice(own, this.game.Hero, h => h.Name, h => this.game.ChooseHero(h.Id));
    }

    private StackPanel Status() => this.game.Session.Status switch
    {
        _ when this.game.IsDungeonMaster => SeatRow.Build(this.game),
        ConnectionStatus.Online => SeatRow.Build(this.game),
        ConnectionStatus.WaitingForApproval => Ui.Row(6, Ui.Chip(Tr("Waiting for the Dungeon Master"))),
        _ => Ui.Row(6, Ui.Chip(Tr("Offline – trying to reconnect"), "DangerBrush", "OnAccentBrush"), SeatRow.OwnSeat(this.game)),
    };

    private Border Rail() => new()
    {
        Child = Ui.Column(3, this.pages.Select(this.RailButton)),
        Width = this.isNarrow ? 62 : 190,
        Padding = new Thickness(10),
        Background = Ui.Brush("StageDeepBrush"),
        BorderBrush = Ui.Brush("LineBrush"),
        BorderThickness = new Thickness(0, 0, 1, 0),
    };

    private Button RailButton(PageDefinition definition)
    {
        var isOpen = definition.Id == this.PageId;
        var icon = Ui.Icon(definition.Glyph, 17, isOpen ? "AccentBrush" : "TextSoftBrush");
        var label = Ui.Text(definition.Title, 14, isOpen ? "TextBrush" : "TextSoftBrush", isOpen, false);
        var count = this.BadgeFor(definition.Id);
        FrameworkElement? badge = count > 0 ? Badge(count) : null;
        if (definition.Id == "assistant" && this.game.Assistant.IsRunning)
        {
            badge = new ProgressRing { Width = 16, Height = 16, IsActive = true };
        }

        Panel content = this.isNarrow
            ? Ui.Column(2, icon, badge?.Margin(0))
            : Ui.Columns("22,*,Auto", 0, icon, label.Margin(10), badge);
        var button = Ui.Pick(content, isOpen, () => this.Show(definition.Id), definition.Title);
        button.Padding = new Thickness(12, 9, 10, 9);
        return this.isNarrow ? button.Tip(definition.Title) : button;
    }

    private int BadgeFor(string id) => id switch
    {
        "players" => this.game.State.All<Member>().Count(m => !m.IsApproved),
        "heroes" => this.Waiting(),
        "hero" when this.game.Hero is { } hero && this.game.State.Get<HeroChange>(HeroChange.IdOf(hero.Id)) is { Status: CharacterStatus.ChangesRequested } => 1,
        "assistant" => this.OpenProposals() + (this.game.Assistant.HasNews ? 1 : 0),
        "journal" or "graph" when this.game.Marks is { } marks && this.PageId != id => marks.CountEntries(id) + (id == "journal" ? marks.CountNotes(id) : 0),
        _ => 0,
    };

    private void Show(string id)
    {
        if (id == "chronicle" && !this.game.IsDungeonMaster)
        {
            this.selection.Tab = JournalTab.Chronicle;
            id = "journal";
        }

        this.game.Marks?.OpenPage(this.PageId);
        this.PageId = id;
        this.game.Marks?.OpenPage(id);
        this.shade.Opacity = id is "table" or "graph" or "maps" or "battles" ? 0 : 0.5;
        this.page.Content = this.pages.First(p => p.Id == id).Build();
        this.game.Refresh();
    }

    // What arrives while a page is open does not count as news for it.
    // A player may still be choosing a seat when the campaign opens.
    private void Arrive()
    {
        if (this.hasArrived || this.game.Hero is not { } hero)
        {
            return;
        }

        this.hasArrived = true;
        if (hero.Status != CharacterStatus.Approved)
        {
            this.Show("hero");
        }
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        this.Arrive();
        this.game.Marks?.OpenPage(this.PageId);
    }

    private void OnOpened(object? sender, OpenedEventArgs e) => this.Open(e.Id);

    private void Open(string id)
    {
        var state = this.game.State;
        if (this.pages.Exists(p => p.Id == id))
        {
            this.Show(id);
        }
        else if (state.Get<CatalogEntry>(id) is not null)
        {
            this.selection.EntryId = id;
            this.selection.Tab = JournalTab.Known;
            if (this.PageId != "graph")
            {
                this.Show(this.game.IsDungeonMaster ? "story" : "journal");
            }
        }
        else if (state.Get<Note>(id) is not null)
        {
            this.selection.NoteId = id;
            this.selection.Tab = JournalTab.Notes;
            this.Show(this.game.IsDungeonMaster ? "notes" : "journal");
        }
        else if (state.Get<Character>(id) is { } hero)
        {
            this.OpenHero(hero);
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

    private void OpenHero(Character hero)
    {
        if (this.game.IsDungeonMaster)
        {
            this.selection.HeroId = hero.Id;
            this.Show("heroes");
        }
        else if (this.PageId == "graph")
        {
            this.selection.EntryId = hero.Id;
        }
        else if (this.PageId == "table" && this.game.OwnHeroes.Any(h => h.Id == hero.Id))
        {
            this.game.ChooseHero(hero.Id);
            this.Show("hero");
        }
        else
        {
            _ = HeroDialog.OpenAsync(this.game, hero);
        }
    }

    private void OpenEditor(string id)
    {
        this.PageId = string.Empty;
        this.Open(id);
    }

    private Task LeaveAsync() => this.leave();
}
