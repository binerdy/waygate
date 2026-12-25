using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class ReactionTests
{
    private readonly TestTable table = new();

    [Fact]
    public void ADeclinedOpportunityAttackIsNotAskedAgain()
    {
        var battle = this.AnnaWalksAway();
        this.table.Dm(new AnswerReaction(battle.Id, battle.Pending[0].Id, null));

        var after = this.table.Battle(battle.Id);

        Assert.Empty(after.Pending);
        Assert.Equal(new Cell(1, 5), after.Find("hero-anna")!.Cell);
    }

    [Fact]
    public void EndingTheTurnLetsAWaitingHitLand()
    {
        var battle = this.GoblinHitsBen();
        this.table.Dm(new EndTurn(battle.Id));

        var after = this.table.Battle(battle.Id);

        Assert.True(after.Find("hero-ben")!.HitPoints < 12);
        Assert.Empty(after.Pending);
        Assert.Equal("hero-ben", after.CurrentId);
    }

    [Fact]
    public void ADeathSaveDoesNotSkipAWaitingReaction()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new PutDocument(battle with { Combatants = [.. battle.Combatants, battle.Find("goblin")! with { Id = "second", Cell = new Cell(0, 1) }] }));
        this.table.As(TestTable.AnnaMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(1, 5)));
        this.table.Dice.Then(20, 6, 6);
        this.table.Dm(new AnswerReaction(battle.Id, this.table.Battle(battle.Id).Pending[0].Id, "scimitar"));

        Assert.True(this.table.Battle(battle.Id).Find("hero-anna")!.IsDown);
        Assert.Single(this.table.Battle(battle.Id).Pending);
        this.table.Refused(TestTable.AnnaMember, new RollDeathSave(battle.Id, "hero-anna"));
    }

    [Fact]
    public void RemovingTheMoverDoesNotBlockLaterReactions()
    {
        var battle = this.AnnaWalksAway();
        this.table.Dm(new ChangeCombatant(battle.Id, "hero-anna") { LeavesBattle = true });

        battle = this.GoblinHitsBen(battle);

        this.table.As(TestTable.BenMember, new AnswerReaction(battle.Id, battle.Pending[0].Id, null));
    }

    [Fact]
    public void RemovingTheReactorLetsTheMoveContinue()
    {
        var battle = this.AnnaWalksAway();
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { LeavesBattle = true });

        var after = this.table.Battle(battle.Id);

        Assert.Null(after.Suspended);
        Assert.Equal(new Cell(1, 5), after.Find("hero-anna")!.Cell);
    }

    [Fact]
    public void ReactionsWithoutTriggerNeedARunningBattle()
    {
        var battle = this.table.StartBattle();
        var riposte = new ActionDefinition { Id = "riposte", Name = "Riposte", Cost = ActionCost.Reaction, IsAttack = true, AttackBonus = 20, Automation = Automation.Full, Damage = [new DamagePart("1d8", "x")] };
        this.table.Dm(new PutDocument(battle with { Combatants = [.. battle.Combatants.Select(c => c.Id == "hero-anna" ? c with { Actions = [riposte] } : c)] }));
        this.table.Dm(new EndBattle(battle.Id));

        this.table.Refused(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", "riposte", ["goblin"]));
    }

    [Fact]
    public void AReactionSavedByAnOlderVersionIsLetGo()
    {
        var battle = this.AnnaWalksAway();
        this.table.Dm(new PutDocument(battle with { Suspended = null, Pending = [battle.Pending[0] with { About = null }] }));

        this.table.Dm(new AnswerReaction(battle.Id, battle.Pending[0].Id, battle.Pending[0].ActionIds[0]));

        Assert.Empty(this.table.Battle(battle.Id).Pending);
    }

    private Battle AnnaWalksAway()
    {
        var battle = this.table.StartBattle();
        this.table.As(TestTable.AnnaMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(1, 5)));
        battle = this.table.Battle(battle.Id);
        Assert.Single(battle.Pending);
        return battle;
    }

    private Battle GoblinHitsBen(Battle? running = null)
    {
        var battle = running ?? this.table.StartBattle();
        this.table.Dm(new MoveCombatant(battle.Id, "hero-ben", new Cell(3, 1), true));
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { TakesTurnNow = true });
        this.table.Dice.Then(18, 4);
        this.table.Dm(new UseAction(battle.Id, "goblin", "scimitar", ["hero-ben"]));
        battle = this.table.Battle(battle.Id);
        Assert.Single(battle.Pending);
        return battle;
    }
}
