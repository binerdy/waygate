using System.Text.Json;
using Waygate.ApiTests.Support;
using Waygate.Core;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class TriggerTests
{
    private const string Anna = "hero-anna";
    private const string Ben = "hero-ben";
    private const string Goblin = "goblin";

    private readonly TestTable table = new(Repository.BasePack);

    [Fact]
    public void ASmiteIsOfferedAfterAHitAndSpendsTheChosenSlot()
    {
        var battle = this.Start(c => c with { ClassId = "paladin", Level = 5, Inventory = [Carried("longsword")] }, foeHitPoints: 60);
        this.Strike(battle, 15);
        var asked = this.Asked(battle);
        Assert.Equal((Moment.AttackHits, Anna), (asked.Moment, asked.ReactorId));
        Assert.Equal(60, this.Foe(battle).HitPoints);

        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle, asked.Id, "paladin-divine-smite", 2));

        // 1d8+3 with the sword, 3d8 of light: every die shows half.
        Assert.Equal(60 - 7 - 12, this.Foe(battle).HitPoints);
        Assert.Equal([0, 1], this.table.State.Get<Character>("anna")!.SlotsUsed);
    }

    [Fact]
    public void AMissAsksForNoSmite()
    {
        var battle = this.Start(c => c with { ClassId = "paladin", Level = 5, Inventory = [Carried("longsword")] });
        this.Strike(battle, 2);

        Assert.Empty(this.table.Battle(battle).Pending);
    }

    [Fact]
    public void AShieldInBetweenGivesTheBlowAgainstAFriendDisadvantage()
    {
        var battle = this.Start(c => c with { ChoiceIds = ["style-protection"], Inventory = [Carried("shield")] });
        this.table.Dm(new MoveCombatant(battle, Ben, new Cell(1, 2), true));
        this.FoeStrikes(battle, Ben, 18, 3);
        var asked = this.Asked(battle);
        Assert.Equal((Moment.AllyAttacked, Anna), (asked.Moment, asked.ReactorId));
        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle, asked.Id, "protection"));

        var hero = this.table.Battle(battle).Find(Ben)!;
        Assert.Equal(hero.MaxHitPoints, hero.HitPoints);
        Assert.False(this.Hero(battle).HasReaction);
    }

    [Fact]
    public void WithoutAShieldNobodyIsAskedToProtect()
    {
        var battle = this.Start(c => c with { ChoiceIds = ["style-protection"] });
        this.table.Dm(new MoveCombatant(battle, Ben, new Cell(1, 2), true));
        this.FoeStrikes(battle, Ben, 18, 3);

        Assert.DoesNotContain(this.table.Battle(battle).Pending, p => p.Moment == Moment.AllyAttacked);
    }

    [Fact]
    public void PainIsAnsweredWithABlowOrWithFire()
    {
        var battle = this.Start(c => c with { ClassId = "warlock", Level = 1, SpellIds = ["hellish-rebuke"] }, foeHitPoints: 40);
        this.FoeStrikes(battle, Anna, 18, 1);
        var asked = this.Asked(battle);
        Assert.Equal(Moment.WhenDamaged, asked.Moment);
        this.table.Dice.Then(5, 6, 2);
        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle, asked.Id, "spell-hellish-rebuke"));

        Assert.Equal(40 - 11, this.Foe(battle).HitPoints);
        Assert.Equal([1], this.table.State.Get<Character>("anna")!.SlotsUsed);
    }

    [Fact]
    public void InspirationTurnsAMissIntoAHitAndIsGone()
    {
        var battle = this.Start(c => c with { Inventory = [Carried("longsword")] }, c => c with { ClassId = "bard" }, 40);
        this.table.Dm(new ChangeCombatant(battle, Ben) { TakesTurnNow = true });
        this.table.As(TestTable.BenMember, new UseAction(battle, Ben, "bard-bardic-inspiration", [Anna]));
        this.table.Dm(new ChangeCombatant(battle, Anna) { TakesTurnNow = true });
        this.Strike(battle, 9);
        var asked = this.Asked(battle);
        Assert.Equal(Moment.AttackMisses, asked.Moment);
        this.table.Dice.Then(6);
        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle, asked.Id, "inspiration-attack"));

        Assert.True(this.Foe(battle).HitPoints < 40);
        Assert.Empty(this.Hero(battle).Effects);
    }

    [Fact]
    public void AFailedSaveCanBeRolledAgain()
    {
        var battle = this.Start(c => c with { Level = 9, HitPoints = 60 });
        this.table.Dm(new PutDocument(this.table.Battle(battle).With(this.Foe(battle) with { Actions = [new ActionDefinition { Id = "gaze", Name = "Gaze", Automation = Automation.Full, Save = new SaveRequirement(Ability.Wisdom, 15), Conditions = ["stunned"] }] })));
        this.table.Dm(new ChangeCombatant(battle, Goblin) { TakesTurnNow = true });
        this.table.Dm(new UseAction(battle, Goblin, "gaze", [Anna]));
        this.table.Dice.Then(3);
        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle, this.Asked(battle).Id, null));
        var asked = this.Asked(battle);
        Assert.Equal(Moment.SaveFails, asked.Moment);
        this.table.Dice.Then(19);
        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle, asked.Id, "fighter-indomitable"));

        Assert.False(this.Hero(battle).Has("stunned"));
        Assert.Equal(1, this.table.State.Get<Character>("anna")!.ResourcesUsed["indomitable"]);
    }

    [Fact]
    public void ASpellCanBeCountered()
    {
        var battle = this.Start(c => c with { ClassId = "wizard", Level = 5, SpellIds = ["counterspell"] });
        var cast = new ActionDefinition { Id = "bolt", Name = "Bolt", Automation = Automation.Full, IsSpell = true, SpellLevel = 3, RangeFeet = 60, Damage = [new DamagePart("8d6", "fire")] };
        this.table.Dm(new PutDocument(this.table.Battle(battle).With(this.Foe(battle) with { Actions = [cast] })));
        this.table.Dm(new ChangeCombatant(battle, Goblin) { TakesTurnNow = true });
        var before = this.Hero(battle).HitPoints;
        this.table.Dm(new UseAction(battle, Goblin, "bolt", [Anna]));
        var asked = this.Asked(battle);
        Assert.Equal(Moment.FoeCasts, asked.Moment);
        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle, asked.Id, "spell-counterspell"));

        Assert.Equal(before, this.Hero(battle).HitPoints);
        Assert.Empty(this.table.Battle(battle).Pending);
    }

    [Fact]
    public void ASpellNobodyStopsStillHappens()
    {
        var battle = this.Start(c => c with { ClassId = "wizard", Level = 5, HitPoints = 32, SpellIds = ["counterspell"] });
        var cast = new ActionDefinition { Id = "bolt", Name = "Bolt", Automation = Automation.Full, IsSpell = true, SpellLevel = 3, RangeFeet = 60, Damage = [new DamagePart("2d6", "fire")] };
        this.table.Dm(new PutDocument(this.table.Battle(battle).With(this.Foe(battle) with { Actions = [cast] })));
        this.table.Dm(new ChangeCombatant(battle, Goblin) { TakesTurnNow = true });
        this.table.Dm(new UseAction(battle, Goblin, "bolt", [Anna]));
        this.table.Dm(new EndTurn(battle));

        Assert.Equal(26, this.Hero(battle).HitPoints);
    }

    [Fact]
    public void ItemsAreUsedUp()
    {
        var battle = this.Start(c => c with { Inventory = [Carried("potion-of-healing") with { Quantity = 2 }, Carried("acid-vial")] }, foeHitPoints: 40);
        this.table.Dm(new ChangeCombatant(battle, Anna) { HitPointChange = -10 });
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, "use-potion-of-healing", [Anna]));
        Assert.Equal(8, this.Hero(battle).HitPoints);
        this.table.Dm(new ChangeCombatant(battle, Anna) { RestoresTurn = true });
        this.table.Dice.Then(18, 18);
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, "use-acid-vial", [Goblin]));
        this.table.Dm(new ChangeCombatant(battle, Anna) { RestoresTurn = true });

        Assert.Equal(34, this.Foe(battle).HitPoints);
        Assert.Equal(1, Assert.Single(this.table.State.Get<Character>("anna")!.Inventory).Quantity);
        this.table.Refused(TestTable.AnnaMember, new UseAction(battle, Anna, "use-acid-vial", [Goblin]));
    }

    [Fact]
    public void EverySourceCanCarryTriggers()
    {
        static ActionDefinition Named(string id) => new() { Id = id, Name = id, Trigger = new Trigger(Moment.WhenDamaged) };
        var pack = Repository.BasePack with
        {
            Feats = [new Feat { Id = "feat", Name = "Feat", Triggers = [Named("from-feat")] }],
            Powers = [new RuleText { Id = "power", Name = "Power", Triggers = [Named("from-power")] }],
            Items = [new Item { Id = "ring", Name = "Ring", Triggers = [Named("from-item")] }],
            Backgrounds = [new Background { Id = "background", Name = "Background", Features = [new RuleFeature { Id = "b", Name = "b", Triggers = [Named("from-background")] }] }],
            Species = [new Species { Id = "species", Name = "Species", Features = [new RuleFeature { Id = "s", Name = "s", Triggers = [Named("from-species")] }] }],
            Conditions = [new RuleText { Id = "cursed", Name = "Cursed", Triggers = [Named("from-condition")] }],
        };
        var hero = TestTable.Hero("x", null, "fighter") with
        {
            SpeciesId = "species",
            BackgroundId = "background",
            FeatIds = ["feat"],
            PowerIds = ["power"],
            Conditions = ["cursed"],
            Inventory = [new InventoryItem { ItemId = "ring" }],
            Effects = [new LastingEffect { Id = "blessing", Name = "Blessing", Triggers = [Named("from-effect")] }],
            ExtraActions = [Named("from-dungeon-master")],
        };

        var ids = new CharacterSheet(hero, pack).Triggers.Select(t => t.Id);

        Assert.Equal(["from-background", "from-condition", "from-dungeon-master", "from-effect", "from-feat", "from-item", "from-power", "from-species"], ids.Where(i => i.StartsWith("from-", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ACustomTriggerStopsWhoeverRunsPast()
    {
        var hold = new ActionDefinition { Id = "hold", Name = "Hold the line", Trigger = new Trigger(Moment.AttackHits) { IsAutomatic = true, ActionIds = [BasicActions.Opportunity] }, Change = new RollChange { StopsMovement = true } };
        var battle = this.Start(c => c with { Inventory = [Carried("longsword")], ExtraActions = [hold] }, foeHitPoints: 40);
        this.table.Dm(new ChangeCombatant(battle, Goblin) { TakesTurnNow = true });
        this.table.Dm(new MoveCombatant(battle, Goblin, new Cell(6, 1)));
        this.table.Dice.Then(18);
        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle, this.Asked(battle).Id, "basic-opportunity/weapon-longsword"));

        Assert.Equal(new Cell(2, 1), this.Foe(battle).Cell);
        Assert.Equal(0, this.Foe(battle).Turn.FeetLeft);
    }

    [Fact]
    public void WhoeverComesCloseCanBeMet()
    {
        var brace = new ActionDefinition { Id = "brace", Name = "Brace", Cost = ActionCost.Reaction, Trigger = new Trigger(Moment.EntersReach), Change = new RollChange { Strikes = true } };
        var battle = this.Start(c => c with { Inventory = [Carried("longsword")], ExtraActions = [brace] }, foeHitPoints: 40);
        this.table.Dm(new MoveCombatant(battle, Goblin, new Cell(5, 1), true));
        this.table.Dm(new ChangeCombatant(battle, Goblin) { TakesTurnNow = true });
        this.table.Dm(new MoveCombatant(battle, Goblin, new Cell(1, 3)));
        var asked = this.Asked(battle);
        Assert.Equal(Moment.EntersReach, asked.Moment);
        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle, asked.Id, null));

        Assert.Equal(new Cell(1, 3), this.Foe(battle).Cell);
        Assert.Empty(this.table.Battle(battle).Pending);
    }

    [Fact]
    public void ATriggerIsWrittenAsBrieflyAsPossible()
    {
        var plain = JsonSerializer.Serialize(new Trigger(Moment.WhenHit), WaygateJson.Options);
        var full = JsonSerializer.Serialize(new Trigger(Moment.AttackHits) { IsAutomatic = true, Kinds = [AttackKind.Melee], IsTrained = false }, WaygateJson.Options);

        Assert.Equal("\"WhenHit\"", plain);
        Assert.Equal("""{"when":"AttackHits","isAutomatic":true,"kinds":["Melee"],"isTrained":false}""", full);
        Assert.Equal(Moment.WhenHit, JsonSerializer.Deserialize<Trigger>(plain, WaygateJson.Options)!.When);
        Assert.False(JsonSerializer.Deserialize<Trigger>(full, WaygateJson.Options)!.IsTrained);
        Assert.Null(JsonSerializer.Deserialize<Trigger>("\"None\"", WaygateJson.Options));
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Trigger>("\"Whenever\"", WaygateJson.Options));
    }

    private static InventoryItem Carried(string itemId) => new() { Id = itemId, ItemId = itemId, IsEquipped = true };

    private string Start(Func<Character, Character> anna, Func<Character, Character>? ben = null, int foeHitPoints = 7)
    {
        this.table.Dm(new PutDocument(anna(TestTable.Hero("anna", TestTable.AnnaMember, "fighter"))));
        this.table.Dm(new PutDocument((ben ?? (c => c))(TestTable.Hero("ben", TestTable.BenMember, "wizard") with { HitPoints = 8 })));
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, Goblin) { HitPoints = foeHitPoints, MaxHitPoints = foeHitPoints });
        return battle.Id;
    }

    private void Strike(string battle, int natural)
    {
        this.table.Dice.Then(natural);
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, "weapon-longsword", [Goblin]));
    }

    private void FoeStrikes(string battle, string targetId, params int[] dice)
    {
        this.table.Dm(new MoveCombatant(battle, Goblin, new Cell(2, 1), true));
        this.table.Dm(new ChangeCombatant(battle, Goblin) { TakesTurnNow = true });
        this.table.Dice.Then(dice);
        this.table.Dm(new UseAction(battle, Goblin, "goblin-scimitar", [targetId]));
    }

    private PendingReaction Asked(string battle) => Assert.Single(this.table.Battle(battle).Pending);

    private Combatant Hero(string battle) => this.table.Battle(battle).Find(Anna)!;

    private Combatant Foe(string battle) => this.table.Battle(battle).Find(Goblin)!;
}
