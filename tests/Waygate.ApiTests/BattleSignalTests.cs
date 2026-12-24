using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class BattleSignalTests
{
    private readonly TestTable table = new();

    [Fact]
    public void ACriticalHitIsShownAsOne()
    {
        var battle = this.table.StartBattle();
        this.table.Dice.Then(20, 1, 1);

        var strike = Assert.Single(this.table.As(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", "weapon-s", ["goblin"])).Signals, s => s.Kind == SignalKind.Strike);

        Assert.True(strike.IsCritical);
        Assert.NotEmpty(strike.Style);
    }

    [Fact]
    public void AFallingHeroIsFollowedUntilDeath()
    {
        var battle = this.table.StartBattle();

        Assert.Contains(SignalKind.Down, Kinds(this.Hurt(battle, 12)));

        this.table.Dice.Then(12);
        Assert.Contains(SignalKind.DeathSaveSucceeded, Kinds(this.table.As(TestTable.AnnaMember, new RollDeathSave(battle.Id, "hero-anna"))));

        this.table.Dice.Then(1);
        var failed = Assert.Single(this.table.Dm(new RollDeathSave(battle.Id, "hero-anna")).Signals, s => s.Kind == SignalKind.DeathSaveFailed);
        Assert.Equal(2, failed.Amount);

        this.table.Dice.Then(4);
        Assert.Contains(SignalKind.Death, Kinds(this.table.Dm(new RollDeathSave(battle.Id, "hero-anna"))));
    }

    [Fact]
    public void ANaturalTwentyBringsAHeroBack()
    {
        var battle = this.table.StartBattle();
        this.Hurt(battle, 12);
        this.table.Dice.Then(20);

        Assert.Contains(SignalKind.Revived, Kinds(this.table.Dm(new RollDeathSave(battle.Id, "hero-anna"))));
    }

    [Fact]
    public void ConditionsShowWhenTheyStartAndEnd()
    {
        var battle = this.table.StartBattle();

        var started = this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { Conditions = ["poisoned"] });
        var ended = this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { Conditions = [] });

        Assert.Equal((SignalKind.Condition, "poisoned"), Only(started));
        Assert.Equal((SignalKind.ConditionEnded, "poisoned"), Only(ended));
        static (SignalKind Kind, string Text) Only(CommandOutcome outcome) => outcome.Signals.Select(s => (s.Kind, s.Text)).Single();
    }

    [Fact]
    public void ResistedDamageSaysSo()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new PutDocument(battle with { Combatants = [.. battle.Combatants.Select(c => c with { MaxHitPoints = 50, HitPoints = 50, Resistances = [.. c.Actions.Concat(battle.Find("hero-anna")!.Actions).SelectMany(a => a.Damage).Select(d => d.Type).Distinct()] })] }));
        this.table.Dice.Then(15, 6);

        var outcome = this.table.As(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", "weapon-s", ["goblin"]));

        Assert.Equal("Resisted", Assert.Single(outcome.Signals, s => s.Kind == SignalKind.Defence).Text);
    }

    [Fact]
    public void AnEditedSheetIsShownOnTheBoard()
    {
        var battle = this.table.StartBattle();

        var outcome = this.table.As(TestTable.AnnaMember, new TrackCharacter("anna") { HitPoints = 5, TemporaryHitPoints = 4 });

        Assert.Equal([(SignalKind.Damage, 7), (SignalKind.Shield, 4)], outcome.Signals.Where(s => s.BattleId == battle.Id).Select(s => (s.Kind, s.Amount)));
    }

    [Fact]
    public void AHiddenFoeGivesNothingAway()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { IsHidden = true });

        var outcome = this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { HitPointChange = -2, Conditions = ["poisoned"] });

        Assert.NotEmpty(outcome.Signals);
        Assert.Empty(this.table.SignalsFor(TestTable.AnnaMember, outcome));
    }

    [Fact]
    public void AWonBattleIsOnlyWonWhenNobodyVisibleIsLeft()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { HitPointChange = -100 });

        Assert.Equal(1, Assert.Single(this.table.Dm(new EndBattle(battle.Id)).Signals, s => s.Kind == SignalKind.BattleEnded).Amount);
    }

    [Fact]
    public void ALevelAndARestAreMomentsOfTheirOwn()
    {
        Assert.Equal(2, Assert.Single(this.table.Dm(new GrantLevel(["anna"])).Signals, s => s.Kind == SignalKind.LevelUp).Amount);
        var rest = this.table.Dm(new TakeRest(RestKind.LongRest, ["anna"]));

        Assert.Single(this.table.SignalsFor(TestTable.AnnaMember, rest), s => s.Kind == SignalKind.Rest);
        Assert.Empty(this.table.SignalsFor(TestTable.BenMember, rest));
    }

    private static IEnumerable<SignalKind> Kinds(CommandOutcome outcome) => outcome.Signals.Select(s => s.Kind);

    private CommandOutcome Hurt(Battle battle, int amount) => this.table.Dm(new ChangeCombatant(battle.Id, "hero-anna") { HitPointChange = -amount });
}
