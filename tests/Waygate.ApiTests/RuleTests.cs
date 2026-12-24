using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class RuleTests
{
    private const string Anna = "hero-anna";
    private const string Ben = "hero-ben";
    private const string Goblin = "goblin";

    private readonly TestTable table = new(Repository.BasePack);

    [Fact]
    public void SneakAttackCountsOncePerTurnAndNeedsAnOpening()
    {
        var battle = this.Start(c => c with { ClassId = "rogue", Level = 3, Inventory = [Carried("rapier")] }, foeHitPoints: 60);
        this.Attack(battle, "weapon-rapier");
        Assert.DoesNotContain(this.Lines(), l => l.Contains("Sneak Attack", StringComparison.Ordinal));
        var alone = this.Foe(battle).HitPoints;

        this.table.Dm(new MoveCombatant(battle, Ben, new Cell(3, 1), true));
        this.table.Dm(new ChangeCombatant(battle, Anna) { RestoresTurn = true });
        this.Attack(battle, "weapon-rapier");
        var withFriend = this.Foe(battle).HitPoints;
        this.table.Dm(new ChangeCombatant(battle, Anna) { RestoresTurn = true });
        this.Attack(battle, "weapon-rapier");

        Assert.Equal(60 - alone + 6, alone - withFriend);
        Assert.Equal(60 - alone, withFriend - this.Foe(battle).HitPoints);
    }

    [Fact]
    public void ActionSurgeGivesAnotherActionAfterTheFirst()
    {
        var battle = this.Start(c => c with { Level = 2 });
        this.table.Refused(TestTable.AnnaMember, new UseAction(battle, Anna, "fighter-action-surge", []));
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, BasicActions.Dodge, []));
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, "fighter-action-surge", []));
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, BasicActions.Dash, []));
        this.table.Refused(TestTable.AnnaMember, new UseAction(battle, Anna, "fighter-action-surge", []));

        Assert.Equal(60, this.Hero(battle).Turn.FeetLeft);
    }

    [Fact]
    public void RelentlessEnduranceKeepsAHalfOrcUpOnce()
    {
        var battle = this.Start(c => c with { SpeciesId = "half-orc" });
        this.table.Dm(new ChangeCombatant(battle, Anna) { HitPointChange = -13 });
        Assert.Equal(1, this.Hero(battle).HitPoints);
        this.table.Dm(new ChangeCombatant(battle, Anna) { HitPointChange = -1 });

        Assert.True(this.Hero(battle).IsDown);
        Assert.True(this.Hero(battle).Has("prone"));
    }

    [Fact]
    public void RageHalvesBlowsAndEndsWithTheBattle()
    {
        var battle = this.Start(c => c with { ClassId = "barbarian", HitPoints = 14 });
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, "barbarian-rage", []));
        this.table.Dm(new ChangeCombatant(battle, Goblin) { TakesTurnNow = true });
        this.table.Dice.Then(15, 6);
        this.table.Dm(new UseAction(battle, Goblin, "goblin-scimitar", [Anna]));

        Assert.Equal(10, this.Hero(battle).HitPoints);
        this.table.Dm(new EndBattle(battle));
        Assert.Empty(this.table.State.Get<Character>("anna")!.Effects);
    }

    [Fact]
    public void SleepTakesTheWeakestFirstAndPainWakesThem()
    {
        var battle = this.Start(c => c, foeHitPoints: 12);
        this.table.Dm(new MoveCombatant(battle, Anna, new Cell(11, 11), true));
        this.table.Dm(new ChangeCombatant(battle, Ben) { TakesTurnNow = true });
        this.table.As(TestTable.BenMember, new UseAction(battle, Ben, "spell-sleep", []) { AreaCell = new Cell(1, 1) });
        Assert.True(this.Foe(battle).Has("unconscious"));

        this.table.As(TestTable.BenMember, new EndTurn(battle));
        Assert.Equal(Anna, this.table.Battle(battle).CurrentId);
        this.table.Dm(new ChangeCombatant(battle, Goblin) { HitPointChange = -1 });

        Assert.False(this.Foe(battle).Has("unconscious"));
    }

    [Fact]
    public void AGrabbedFoeStaysUntilItBreaksFreeOrTheGripEnds()
    {
        var battle = this.Start(c => c);
        this.table.Dice.Then(20, 1);
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, BasicActions.Grapple, [Goblin]));
        Assert.True(this.Foe(battle).Has("grappled"));

        this.table.Dm(new ChangeCombatant(battle, Goblin) { TakesTurnNow = true });
        this.table.Dice.Then(2);
        this.table.Dm(new UseAction(battle, Goblin, BasicActions.BreakFree, []));
        Assert.True(this.Foe(battle).Has("grappled"));
        this.table.Dm(new ChangeCombatant(battle, Anna) { HitPointChange = -40 });

        Assert.False(this.Foe(battle).Has("grappled"));
    }

    [Fact]
    public void KnockingDownAndPushingAreDecidedByAContest()
    {
        var battle = this.Start(c => c with { Level = 5 });
        this.table.Dice.Then(20, 1, 20, 1);
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, BasicActions.Trip, [Goblin]));
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, BasicActions.Push, [Goblin]));

        Assert.True(this.Foe(battle).Has("prone"));
        Assert.Equal(new Cell(3, 1), this.Foe(battle).Cell);
        this.table.Refused(TestTable.AnnaMember, new UseAction(battle, Anna, BasicActions.Trip, [Goblin]));
    }

    [Fact]
    public void HelpAndHidingGiveAdvantageForOneAttack()
    {
        var battle = this.Start(c => c with { Inventory = [Carried("longsword")] }, foeHitPoints: 60);
        this.table.Dm(new MoveCombatant(battle, Ben, new Cell(1, 2), true));
        this.table.Dm(new ChangeCombatant(battle, Ben) { TakesTurnNow = true });
        this.table.As(TestTable.BenMember, new UseAction(battle, Ben, BasicActions.Help, [Anna]));
        this.table.Dm(new ChangeCombatant(battle, Anna) { TakesTurnNow = true });
        Assert.Equal(Waygate.Core.Dice.RollMode.Advantage, this.Attack(battle, "weapon-longsword"));

        this.table.Dm(new ChangeCombatant(battle, Anna) { RestoresTurn = true });
        this.table.Dice.Then(20);
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, BasicActions.Hide, []));
        Assert.True(this.Hero(battle).Has(BasicActions.Hidden));
        this.table.Dm(new ChangeCombatant(battle, Anna) { RestoresTurn = true });
        Assert.Equal(Waygate.Core.Dice.RollMode.Advantage, this.Attack(battle, "weapon-longsword"));

        Assert.False(this.Hero(battle).Has(BasicActions.Hidden));
    }

    [Fact]
    public void ABlessingHelpsUntilTheFocusIsLost()
    {
        var battle = this.Start(c => c, second: c => c with { ClassId = "cleric", SpellIds = ["bless"] });
        this.table.Dm(new MoveCombatant(battle, Ben, new Cell(1, 3), true));
        this.table.Dm(new ChangeCombatant(battle, Ben) { TakesTurnNow = true });
        this.table.As(TestTable.BenMember, new UseAction(battle, Ben, "spell-bless", [Anna, Ben]));
        Assert.Equal("Bless", Assert.Single(this.Hero(battle).Effects).Name);

        this.table.Dice.Then(1, 1);
        this.table.Dm(new ChangeCombatant(battle, Ben) { HitPointChange = -2 });

        Assert.Empty(this.Hero(battle).Effects);
    }

    [Fact]
    public void MageArmorIsCastOutsideABattleAndLastsUntilTheLongRest()
    {
        this.Prepare(c => c, c => c with { ClassId = "wizard", SpellIds = ["mage-armor"] });
        var before = this.Sheet("ben").ArmorClass;
        this.table.As(TestTable.BenMember, new UseAbility("ben", "spell-mage-armor", []));
        Assert.Equal((before + 3, 1), (this.Sheet("ben").ArmorClass, this.table.State.Get<Character>("ben")!.SlotsUsed[0]));

        this.table.Dm(new TakeRest(RestKind.ShortRest, ["ben"]));
        Assert.Equal(0, this.table.State.Get<Character>("ben")!.SlotsUsed[0]);
        this.table.Dm(new TakeRest(RestKind.LongRest, ["ben"]));

        Assert.Equal(before, this.Sheet("ben").ArmorClass);
    }

    [Fact]
    public void NothingIsSpentForNothing()
    {
        this.Prepare(c => c with { HitPoints = 12 }, c => c);
        this.table.Refused(TestTable.AnnaMember, new UseAbility("anna", "fighter-second-wind", []));
        this.table.Refused(TestTable.BenMember, new UseAbility("anna", "fighter-second-wind", []));
        this.table.Refused(TestTable.AnnaMember, new UseAbility("anna", "fighter-action-surge", []));
        this.table.Dm(new TrackCharacter("anna") { HitPoints = 3 });
        this.table.Dice.Then(4);
        this.table.As(TestTable.AnnaMember, new UseAbility("anna", "fighter-second-wind", []));

        Assert.Equal(8, this.table.State.Get<Character>("anna")!.HitPoints);
        this.table.Refused(TestTable.AnnaMember, new UseAbility("anna", "fighter-second-wind", []));
    }

    [Fact]
    public void ThingsChangeHands()
    {
        this.Prepare(c => c with { Inventory = [new InventoryItem { Id = "rope", Name = "Rope", Quantity = 3, IsEquipped = true }] }, c => c with { Inventory = [new InventoryItem { Id = "own", Name = "Rope" }] });
        this.table.As(TestTable.AnnaMember, new HandOver("ben", new InventoryItem { Id = "rope", Name = "Crown", Quantity = 2 }, "anna"));
        this.table.Refused(TestTable.AnnaMember, new HandOver("anna", new InventoryItem { Id = "own" }, "ben"));
        this.table.Refused(TestTable.AnnaMember, new HandOver("anna", new InventoryItem { Name = "Crown" }));
        this.table.Dm(new HandOver("ben", new InventoryItem { Name = "Crown" }));

        Assert.Equal(1, Assert.Single(this.table.State.Get<Character>("anna")!.Inventory).Quantity);
        Assert.Equal([("Rope", 3), ("Crown", 1)], this.table.State.Get<Character>("ben")!.Inventory.Select(i => (i.Name, i.Quantity)));
    }

    [Fact]
    public void ANewLevelKeepsWhoTheHeroIsAndCountsAtOnce()
    {
        this.Prepare(c => c, c => c);
        this.table.Dm(new GrantLevel(["anna"]));
        var risen = this.table.State.Get<Character>("anna")!;
        Assert.Equal(20, risen.HitPoints);

        this.table.As(TestTable.AnnaMember, new SaveCharacter(risen with { SpeciesId = "human", ClassId = "wizard", BaseAbilities = new AbilityScores(20, 20, 20, 20, 20, 20), ChoiceIds = ["style-defense"] }));
        this.table.Dice.Then(10);
        this.table.As(TestTable.AnnaMember, new RollHitPoints("anna"));
        var saved = this.table.State.Get<Character>("anna")!;

        Assert.Equal(("human", "fighter", 15, 24), (saved.SpeciesId, saved.ClassId, saved.BaseAbilities.Strength, saved.HitPoints));
        Assert.Equal(["style-defense"], saved.ChoiceIds);
    }

    [Fact]
    public void ADraftCanBeLeftForSomebodyElse()
    {
        this.table.Dm(new PutDocument(new Character { Id = "seat", Name = "Seat" }));
        this.table.As(TestTable.AnnaMember, new ClaimCharacter("seat"));
        this.table.Refused(TestTable.BenMember, new LeaveCharacter("seat"));
        this.table.As(TestTable.AnnaMember, new LeaveCharacter("seat"));
        this.table.As(TestTable.BenMember, new ClaimCharacter("seat"));

        this.table.Refused(TestTable.AnnaMember, new LeaveCharacter("anna"));
    }

    [Fact]
    public void ChoicesOfFeaturesWork()
    {
        var archer = TestTable.Hero("x", null, "fighter") with { ChoiceIds = ["style-archery"], Inventory = [Carried("longbow")] };
        var plain = new CharacterSheet(archer with { ChoiceIds = [] }, Repository.BasePack);
        var sheet = new CharacterSheet(archer, Repository.BasePack);
        var dragon = new CharacterSheet(archer with { SpeciesId = "dragonborn", ChoiceIds = ["dragonborn-green"], Level = 6 }, Repository.BasePack);
        var breath = dragon.Actions.Single(a => a.Id == "dragonborn-breath-green");

        Assert.Equal(plain.Actions[0].AttackBonus + 2, sheet.Actions[0].AttackBonus);
        Assert.Contains("Fighting Style: 0 of 1 chosen.", CharacterAudit.Review(plain));
        Assert.Equal(("3d6", 13), (breath.Damage[0].Dice, breath.Save!.Dc));
        Assert.Contains("poison", dragon.Resistances);
    }

    [Fact]
    public void BeamsAreSharedAndPactSlotsComeBackAfterAShortRest()
    {
        var battle = this.Start(c => c with { ClassId = "warlock", Level = 5, ChoiceIds = ["invocation-agonizing-blast"], SpellIds = ["eldritch-blast", "charm-person"], BaseAbilities = new AbilityScores(8, 14, 14, 10, 10, 16) }, foeHitPoints: 60);
        this.table.Dice.Then(15, 15, 5, 15, 15, 5);
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, "spell-eldritch-blast", [Goblin]));
        Assert.Equal(60 - (2 * 8), this.Foe(battle).HitPoints);

        this.table.Dm(new ChangeCombatant(battle, Anna) { RestoresTurn = true });
        this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, "spell-charm-person", [Goblin]));
        Assert.Equal([0, 0, 1], this.table.State.Get<Character>("anna")!.SlotsUsed);
        this.table.Dm(new EndBattle(battle));
        this.table.Dm(new TakeRest(RestKind.ShortRest, ["anna"]));

        Assert.Empty(this.table.State.Get<Character>("anna")!.SlotsUsed);
    }

    [Fact]
    public void ClassesChangeTheNumbersOfTheSheet()
    {
        var hero = TestTable.Hero("x", null, "monk") with { Level = 5, BaseAbilities = new AbilityScores(10, 16, 12, 10, 14, 16) };
        var monk = new CharacterSheet(hero, Repository.BasePack);
        var sorcerer = new CharacterSheet(hero with { ClassId = "sorcerer", SubclassId = "draconic-bloodline" }, Repository.BasePack);
        var bard = new CharacterSheet(hero with { ClassId = "bard" }, Repository.BasePack);

        Assert.Equal("1d6+3", monk.Actions.Single(a => a.Id == "monk-martial-arts").Damage[0].Dice);
        Assert.Equal((13 + 3, 10 + 3 + 2), (sorcerer.ArmorClass, monk.ArmorClass));
        Assert.Equal((3, RestKind.ShortRest), (bard.Resources.Single(r => r.Id == "bardic-inspiration").Maximum, bard.Resources.Single(r => r.Id == "bardic-inspiration").Recovery));
    }

    [Fact]
    public void EveryClassCanBeFinished()
    {
        Assert.All(Repository.BasePack.Classes, chosen =>
        {
            Assert.All(chosen.Packages.SelectMany(p => p.ItemIds), id => Assert.NotNull(Repository.BasePack.FindItem(id)));
            foreach (var level in Enumerable.Range(1, 20))
            {
                var sheet = new CharacterSheet(TestTable.Hero("x", null, chosen.Id) with { Level = level, SubclassId = chosen.Subclasses[0].Id }, Repository.BasePack);
                Assert.All(sheet.Choices, c => Assert.True(c.Options.Count >= c.Count));
                Assert.All(sheet.Actions.SelectMany(a => a.Damage), d => Assert.True(Waygate.Core.Dice.DiceExpression.TryParse(d.Dice, out _), d.Dice));
                Assert.All(sheet.Actions.SelectMany(a => new[] { a.Healing, a.TemporaryHitPoints, a.HitPointPool, a.HigherLevelDice }).OfType<string>(), d => Assert.True(Waygate.Core.Dice.DiceExpression.TryParse(d, out _), d));
            }
        });
    }

    [Fact]
    public void TheBasePackRefersOnlyToWhatItContains()
    {
        var pack = Repository.BasePack;
        var features = pack.Classes.SelectMany(c => c.Features.Concat(c.Subclasses.SelectMany(s => s.Features)).Select(f => (Resources: c.Resources.Concat(c.Features.Concat(c.Subclasses.SelectMany(s => s.Features)).Select(x => x.Resource).OfType<ResourceDefinition>()).ToList(), Feature: f)))
            .Concat(pack.Species.SelectMany(s => s.Features.Select(f => (Resources: s.Features.Select(x => x.Resource).OfType<ResourceDefinition>().ToList(), Feature: f))))
            .ToList();
        var known = pack.Conditions.Select(c => c.Id).ToHashSet();

        Assert.Equal(features.Count, features.Select(f => f.Feature.Id).Distinct().Count());
        Assert.All(features, f =>
        {
            foreach (var part in (f.Feature.Choice?.Options ?? []).Append(f.Feature))
            {
                Assert.All(part.Effect?.Spells ?? [], s => Assert.NotNull(pack.FindSpell(s)));
                Assert.All(part.Effect?.Skills ?? [], s => Assert.NotNull(pack.FindSkill(s)));
                Assert.All(new[] { part.Action?.ResourceId, part.Effect?.StaysUpWith, part.Effect?.RecoversSlotsWith }.OfType<string>(), id => Assert.Contains(f.Resources, r => r.Id == id));
                Assert.All(part.Action?.Conditions ?? [], c => Assert.Contains(c, known));
            }
        });
        Assert.All(pack.Spells.SelectMany(s => s.Action.Conditions.Concat(s.Action.EndsConditions)), c => Assert.Contains(c, known));
        Assert.All(pack.Spells.SelectMany(s => s.Classes), c => Assert.NotNull(pack.FindClass(c)));
    }

    private static InventoryItem Carried(string itemId) => new() { Id = itemId, ItemId = itemId, IsEquipped = true };

    private void Prepare(Func<Character, Character> anna, Func<Character, Character> ben)
    {
        this.table.Dm(new PutDocument(anna(TestTable.Hero("anna", TestTable.AnnaMember, "fighter"))));
        this.table.Dm(new PutDocument(ben(TestTable.Hero("ben", TestTable.BenMember, "wizard") with { SpellIds = ["sleep"], HitPoints = 8 })));
    }

    private string Start(Func<Character, Character> anna, Func<Character, Character>? second = null, int foeHitPoints = 7)
    {
        this.Prepare(anna, second ?? (c => c));
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, Goblin) { HitPoints = foeHitPoints, MaxHitPoints = foeHitPoints });
        return battle.Id;
    }

    private Waygate.Core.Dice.RollMode Attack(string battle, string actionId)
    {
        this.table.Dice.Then(15, 15);
        var outcome = this.table.As(TestTable.AnnaMember, new UseAction(battle, Anna, actionId, [Goblin]));
        return outcome.Signals.Select(s => s.Throw?.Roll).First(r => r is not null)!.Mode;
    }

    private Combatant Hero(string battle) => this.table.Battle(battle).Find(Anna)!;

    private Combatant Foe(string battle) => this.table.Battle(battle).Find(Goblin)!;

    private CharacterSheet Sheet(string id) => new(this.table.State.Get<Character>(id)!, Repository.BasePack);

    private IEnumerable<string> Lines() => this.table.State.All<LogEntry>().Select(l => l.Text);
}
