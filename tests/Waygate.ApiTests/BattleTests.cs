using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class BattleTests
{
    private readonly TestTable table = new();

    [Fact]
    public void InitiativeDecidesTheOrderAndRoundsAdvance()
    {
        var battle = this.table.StartBattle();

        Assert.Equal(["hero-anna", "goblin", "hero-ben"], battle.InOrder.Select(c => c.Id));
        Assert.Equal("hero-anna", battle.CurrentId);

        this.table.As(TestTable.AnnaMember, new EndTurn(battle.Id));
        this.table.Dm(new EndTurn(battle.Id));
        this.table.As(TestTable.BenMember, new EndTurn(battle.Id));

        Assert.Equal("hero-anna", this.table.Battle(battle.Id).CurrentId);
        Assert.Equal(2, this.table.Battle(battle.Id).Round);
    }

    [Fact]
    public void AnAttackRollsHitsAndDefeats()
    {
        var battle = this.table.StartBattle();
        this.table.Dice.Then(15, 8);

        var outcome = this.table.As(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", "weapon-s", ["goblin"]));

        Assert.True(this.table.Battle(battle.Id).Find("goblin")!.IsDead);
        Assert.Equal(["Hit", null], outcome.Signals.Where(s => s.Kind == SignalKind.Throw).Select(s => s.Throw!.Outcome));
        Assert.Contains("already used", this.table.Refused(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", "weapon-s", ["goblin"])), StringComparison.Ordinal);
    }

    [Fact]
    public void CriticalHitsDoubleTheDiceAndOnesMiss()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { HitPoints = 100, MaxHitPoints = 100 });
        this.table.Dice.Then(20, 4, 5);

        this.table.As(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", "weapon-s", ["goblin"]));

        Assert.Equal(100 - (4 + 5 + 3), this.table.Battle(battle.Id).Find("goblin")!.HitPoints);
    }

    [Fact]
    public void LeavingReachAsksForAReactionAndThenContinues()
    {
        var battle = this.table.StartBattle();

        this.table.As(TestTable.AnnaMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(1, 5)));
        var waiting = this.table.Battle(battle.Id);
        var pending = Assert.Single(waiting.Pending);

        Assert.Equal("goblin", pending.ReactorId);
        Assert.Equal(new Cell(1, 2), waiting.Find("hero-anna")!.Cell);

        this.table.Dice.Then(16, 3);
        this.table.Dm(new AnswerReaction(battle.Id, pending.Id, pending.ActionIds[0]));
        var after = this.table.Battle(battle.Id);

        Assert.Equal(new Cell(1, 5), after.Find("hero-anna")!.Cell);
        Assert.Equal(12 - 5, after.Find("hero-anna")!.HitPoints);
        Assert.Equal(7, this.table.State.Get<Character>("anna")!.HitPoints);
        Assert.False(after.Find("goblin")!.HasReaction);
    }

    [Fact]
    public void DisengagingAvoidsTheReaction()
    {
        var battle = this.table.StartBattle();

        this.table.As(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", BasicActions.Disengage, []));
        this.table.As(TestTable.AnnaMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(1, 5)));

        Assert.Empty(this.table.Battle(battle.Id).Pending);
        Assert.Equal(new Cell(1, 5), this.table.Battle(battle.Id).Find("hero-anna")!.Cell);
    }

    [Fact]
    public void SpeedLimitsMovementAndDashExtendsIt()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new MoveCombatant(battle.Id, "goblin", new Cell(11, 11), true));

        Assert.Contains("out of reach", this.table.Refused(TestTable.AnnaMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(1, 9))), StringComparison.Ordinal);

        this.table.As(TestTable.AnnaMember, new UseAction(battle.Id, "hero-anna", BasicActions.Dash, []));
        this.table.As(TestTable.AnnaMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(1, 9)));

        Assert.Equal(20, this.table.Battle(battle.Id).Find("hero-anna")!.Turn.FeetLeft);
    }

    [Fact]
    public void ShieldCanTurnAHitIntoAMissAndCostsASlot()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new MoveCombatant(battle.Id, "hero-ben", new Cell(3, 1), true));
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { TakesTurnNow = true });
        this.table.Dice.Then(11);

        this.table.Dm(new UseAction(battle.Id, "goblin", "scimitar", ["hero-ben"]));
        var pending = Assert.Single(this.table.Battle(battle.Id).Pending);
        this.table.As(TestTable.BenMember, new AnswerReaction(battle.Id, pending.Id, "spell-shield"));

        Assert.Equal(12, this.table.Battle(battle.Id).Find("hero-ben")!.HitPoints);
        Assert.Equal([1], this.table.State.Get<Character>("ben")!.SlotsUsed);
    }

    [Fact]
    public void AreaSpellsHitEveryoneInsideWithSaves()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { HitPoints = 40, MaxHitPoints = 40 });
        this.table.Dm(new ChangeCombatant(battle.Id, "hero-ben") { TakesTurnNow = true });
        this.table.Dice.Then(6, 4, 2, 20, 1);

        this.table.As(TestTable.BenMember, new UseAction(battle.Id, "hero-ben", "spell-burst", []) { AreaCell = new Cell(2, 2), SpellLevel = 2 });
        var own = Assert.Single(this.table.Battle(battle.Id).Pending);
        this.table.Refused(TestTable.BenMember, new AnswerReaction(battle.Id, own.Id, null));
        this.table.As(TestTable.AnnaMember, new AnswerReaction(battle.Id, own.Id, null));
        var after = this.table.Battle(battle.Id);

        Assert.Equal(12 + 40 - 12 - 6, after.Find("hero-anna")!.HitPoints + after.Find("goblin")!.HitPoints);
        Assert.Equal([0, 1], this.table.State.Get<Character>("ben")!.SlotsUsed);
    }

    [Fact]
    public void FallenHeroesRollDeathSaves()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new ChangeCombatant(battle.Id, "hero-anna") { HitPointChange = -12 });
        Assert.True(this.table.Battle(battle.Id).Find("hero-anna")!.Has("unconscious"));

        this.table.Dice.Then(20);
        this.table.As(TestTable.AnnaMember, new RollDeathSave(battle.Id, "hero-anna"));

        var anna = this.table.Battle(battle.Id).Find("hero-anna")!;
        Assert.Equal(1, anna.HitPoints);
        Assert.False(anna.Has("unconscious"));
    }

    [Fact]
    public void PlayersCannotActForOthersOrOutOfTurn()
    {
        var battle = this.table.StartBattle();

        this.table.Refused(TestTable.BenMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(1, 2)));
        this.table.Refused(TestTable.BenMember, new EndTurn(battle.Id));
        this.table.Refused(TestTable.BenMember, new MoveCombatant(battle.Id, "hero-ben", new Cell(8, 9)));
        this.table.Refused(TestTable.AnnaMember, new MoveCombatant(battle.Id, "hero-anna", new Cell(1, 2), true));
        this.table.Refused(TestTable.AnnaMember, new ChangeCombatant(battle.Id, "goblin") { HitPoints = 0 });
    }

    [Fact]
    public void AdjustingFollowsThePartyInBothDirections()
    {
        var foe = CombatantFactory.From(TestPack.Create().Creatures[0]);
        var battle = new Battle { Combatants = [foe, foe with { Id = "second" }] };

        var strong = EncounterScaler.Adjust(battle, [5, 5, 5, 5], Difficulty.Moderate)[0].After;
        var weak = EncounterScaler.Adjust(battle with { Combatants = [strong, strong with { Id = "x" }] }, [1], Difficulty.Low)[0].After;

        Assert.True(strong.MaxHitPoints > foe.MaxHitPoints * 3);
        Assert.True(strong.Actions[0].AttackBonus > foe.Actions[0].AttackBonus);
        Assert.InRange(strong.Experience * 2, 2900, 3100);
        Assert.True(weak.MaxHitPoints < strong.MaxHitPoints);
    }

    [Fact]
    public void TheTurnPassesOnWhenTheCurrentCombatantLeaves()
    {
        var battle = this.table.StartBattle();

        this.table.Dm(new ChangeCombatant(battle.Id, "hero-anna") { LeavesBattle = true });
        Assert.Equal("goblin", this.table.Battle(battle.Id).CurrentId);

        this.table.Dm(new EndTurn(battle.Id));
        Assert.Equal("hero-ben", this.table.Battle(battle.Id).CurrentId);
    }
}
