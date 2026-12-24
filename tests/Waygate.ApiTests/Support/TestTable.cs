using System.Text.Json;
using Waygate.Core;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests.Support;

public sealed class TestTable
{
    public const string AnnaMember = "member-anna";
    public const string BenMember = "member-ben";

    public TestTable(RulePack? pack = null)
    {
        this.Dice = new ScriptedDice();
        this.Engine = new CampaignEngine(CampaignState.Empty, pack ?? TestPack.Create(), this.Dice, TimeProvider.System);
        this.Dm(new PutDocument(new CampaignInfo { Name = "Test" }));
        this.Dm(new RegisterMember(AnnaMember, "Anna", "hash", "ember"));
        this.Dm(new RegisterMember(BenMember, "Ben", "hash", "arcane"));
        this.Dm(new PutDocument(Hero("anna", AnnaMember, "fighter") with { Inventory = [new InventoryItem { Id = "s", ItemId = "sword", Name = "Sword", IsEquipped = true }] }));
        this.Dm(new PutDocument(Hero("ben", BenMember, "mage") with { SpellIds = ["burst", "shield"] }));
    }

    public ScriptedDice Dice { get; }

    public CampaignEngine Engine { get; }

    public CampaignState State => this.Engine.State;

    public static Character Hero(string id, string? memberId, string classId) => new()
    {
        Id = id,
        Name = char.ToUpperInvariant(id[0]) + id[1..],
        MemberId = memberId,
        Status = CharacterStatus.Approved,
        SpeciesId = "human",
        ClassId = classId,
        BaseAbilities = new AbilityScores(15, 14, 14, 16, 10, 8),
        HitPoints = 12,
    };

    public CommandOutcome Dm(Command command)
    {
        var outcome = this.Engine.Execute(Actor.DungeonMaster, command);
        Assert.Null(outcome.Error);
        return outcome;
    }

    public CommandOutcome As(string memberId, Command command)
    {
        var outcome = this.Engine.Execute(Actor.Player(memberId), command);
        Assert.Null(outcome.Error);
        return outcome;
    }

    public string Refused(string memberId, Command command)
    {
        var before = this.State;
        var outcome = this.Engine.Execute(Actor.Player(memberId), command);
        Assert.NotNull(outcome.Error);
        Assert.Same(before, this.State);
        return outcome.Error;
    }

    public IReadOnlyDictionary<string, Document> ViewOf(string memberId) => new PlayerView(this.State, memberId).Documents();

    public string SentTo(string memberId) => JsonSerializer.Serialize(this.ViewOf(memberId).Values, WaygateJson.Options);

    public IReadOnlyList<TableSignal> SignalsFor(string memberId, CommandOutcome outcome) => new PlayerView(this.State, memberId).Signals(outcome.Signals);

    // Anna at (1,1), Ben at (8,8), one goblin next to Anna at (2,1); order: Anna, goblin, Ben.
    public Battle StartBattle(params MapMarker[] markers)
    {
        this.Dm(new PutDocument(new GameMap { Id = "map", Grid = new MapGrid { Columns = 12, Rows = 12 }, Markers = markers }));
        this.Dm(new PutDocument(new Battle { Id = "prepared", Name = "Ambush", MapId = "map", Combatants = [CombatantFactory.From(this.Engine.Pack.FindCreature("goblin")!) with { Id = "goblin", Cell = new Cell(2, 1) }] }));
        var id = this.Dm(new StartBattle("prepared")).CreatedId!;
        this.Dm(new MoveCombatant(id, "hero-anna", new Cell(1, 1), true));
        this.Dm(new MoveCombatant(id, "hero-ben", new Cell(8, 8), true));
        this.Dm(new ChangeCombatant(id, "hero-anna") { Initiative = 20 });
        this.Dm(new ChangeCombatant(id, "goblin") { Initiative = 15 });
        this.Dm(new ChangeCombatant(id, "hero-ben") { Initiative = 10 });
        this.Dm(new BeginRounds(id));
        return this.Battle(id);
    }

    public Battle Battle(string id) => this.State.Get<Battle>(id)!;
}
