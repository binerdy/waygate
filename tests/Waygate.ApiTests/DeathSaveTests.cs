using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class DeathSaveTests
{
    private readonly TestTable table = new();

    [Fact]
    public void OneHitWithTwoDamageTypesIsOneHit()
    {
        var battle = this.WithBite();
        this.Hurt(battle, 9);
        this.table.Dice.Then(15, 6, 1);
        this.table.Dm(new UseAction(battle.Id, "goblin", "bite", ["hero-anna"]));

        var anna = this.Anna(battle);

        Assert.Equal((0, 0), (anna.HitPoints, anna.DeathSaveFailures));
    }

    [Fact]
    public void ACriticalHitOnAFallenHeroIsTwoFailures()
    {
        var battle = this.WithBite();
        this.Hurt(battle, 12);
        this.table.Dice.Then(15, 15, 1, 1, 1, 1);
        this.table.Dm(new UseAction(battle.Id, "goblin", "bite", ["hero-anna"]));

        var anna = this.Anna(battle);

        Assert.Equal((false, 2), (anna.IsDead, anna.DeathSaveFailures));
    }

    [Fact]
    public void TheLogCountsSaves()
    {
        var battle = this.table.StartBattle();
        this.Hurt(battle, 12);
        this.table.Dice.Then(5);
        this.table.As(TestTable.AnnaMember, new RollDeathSave(battle.Id, "hero-anna"));

        Assert.Contains(this.table.State.All<LogEntry>(), l => l.Text.EndsWith("0 successes, 1 failure.", StringComparison.Ordinal));
    }

    [Fact]
    public void AStableHeroStopsRolling()
    {
        var battle = this.table.StartBattle();
        this.Hurt(battle, 12);
        this.SaveThreeTimes(battle);
        this.table.Dm(new ChangeCombatant(battle.Id, "hero-anna") { TakesTurnNow = true });

        Assert.True(this.Anna(battle).IsStable);
        this.table.Refused(TestTable.AnnaMember, new RollDeathSave(battle.Id, "hero-anna"));
        this.table.As(TestTable.AnnaMember, new EndTurn(battle.Id));
    }

    [Fact]
    public void AStableHeroHurtAgainStartsOver()
    {
        var battle = this.table.StartBattle();
        this.Hurt(battle, 12);
        this.SaveThreeTimes(battle);
        this.Hurt(battle, 1);

        Assert.Equal((0, 1), (this.Anna(battle).DeathSaveSuccesses, this.Anna(battle).DeathSaveFailures));
    }

    [Fact]
    public void AHeroHealedOnTheSheetWakesUp()
    {
        var battle = this.table.StartBattle();
        this.Hurt(battle, 12);
        Assert.True(this.Anna(battle).Has(Combatant.Unconscious));

        this.table.As(TestTable.AnnaMember, new TrackCharacter("anna") { HitPoints = 5 });

        Assert.Equal(5, this.Anna(battle).HitPoints);
        Assert.False(this.Anna(battle).Has(Combatant.Unconscious));
    }

    [Fact]
    public void ALongRestWakesAFallenHero()
    {
        var battle = this.table.StartBattle();
        this.Hurt(battle, 12);
        this.table.Dm(new EndBattle(battle.Id));
        this.table.Dm(new TakeRest(RestKind.LongRest, ["anna"]));

        var anna = this.table.State.Get<Character>("anna")!;

        Assert.True(anna.HitPoints > 0);
        Assert.DoesNotContain(Combatant.Unconscious, anna.Conditions);
    }

    [Fact]
    public void HitPointsOnTheSheetReachTheBattle()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, "hero-ben") { HitPointChange = -5 });
        this.table.Dm(new SaveCharacter(this.table.State.Get<Character>("ben")! with { HitPoints = 11 }));
        this.table.As(TestTable.AnnaMember, new EndTurn(battle.Id));

        Assert.Equal(11, this.table.Battle(battle.Id).Find("hero-ben")!.HitPoints);
        Assert.Equal(11, this.table.State.Get<Character>("ben")!.HitPoints);
    }

    private Battle WithBite()
    {
        var battle = this.table.StartBattle();
        var bite = new ActionDefinition { Id = "bite", Name = "Bite", Automation = Automation.Full, IsAttack = true, AttackBonus = 9, Damage = [new DamagePart("1d6", "piercing"), new DamagePart("1d6", "fire")] };
        this.table.Dm(new PutDocument(battle with { Combatants = [.. battle.Combatants.Select(c => c.Id == "goblin" ? c with { Actions = [bite] } : c)] }));
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { TakesTurnNow = true });
        return this.table.Battle(battle.Id);
    }

    private Combatant Anna(Battle battle) => this.table.Battle(battle.Id).Find("hero-anna")!;

    private void Hurt(Battle battle, int amount) => this.table.Dm(new ChangeCombatant(battle.Id, "hero-anna") { HitPointChange = -amount });

    private void SaveThreeTimes(Battle battle)
    {
        for (var i = 0; i < 3; i++)
        {
            this.table.Dice.Then(12);
            this.table.Dm(new RollDeathSave(battle.Id, "hero-anna"));
        }
    }
}
