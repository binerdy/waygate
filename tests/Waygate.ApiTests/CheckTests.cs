using Waygate.ApiTests.Support;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Checks;
using Waygate.Core.Dice;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class CheckTests
{
    private readonly TestTable table = new(Repository.BasePack);

    [Fact]
    public void AToolGivesAdvantageOnlyWhenThePlayerAddsIt()
    {
        this.Anna(c => c with { Inventory = [new InventoryItem { Id = "c", ItemId = "crowbar" }] });
        this.Call(new Check { Kind = CheckKind.Ability, Ability = Ability.Strength, TargetNumber = 15 });
        var help = Assert.Single(CheckRules.Helps(this.Sheet(), CheckKind.Ability, new CheckWay(Ability.Strength)));
        this.table.Dice.Then(4, 17);
        this.table.As(TestTable.AnnaMember, new RollCheck("check", "anna") { HelpIds = [help.Id] });

        var result = this.Result();
        Assert.True(result.IsSuccess);
        Assert.Equal(RollMode.Advantage, result.Roll.Mode);
        Assert.Equal(["Crowbar"], result.Helped);
        Assert.False(this.Check().IsOpen);
    }

    [Fact]
    public void APlayerTakesAnotherWay()
    {
        this.Anna(c => c with { SkillIds = ["acrobatics"] });
        this.Call(new Check { Title = "Cross the beam", Kind = CheckKind.Skill, Ability = Ability.Strength, SkillId = "athletics", TargetNumber = 15, OtherWays = [new CheckWay(Ability.Dexterity, "acrobatics") { TargetNumber = 12 }] });
        this.table.Dice.Then(9);
        this.table.As(TestTable.AnnaMember, new RollCheck("check", "anna") { Way = 1 });

        Assert.Equal(13, this.Result().Roll.Total);
        Assert.True(this.Result().IsSuccess);
        Assert.Contains(this.table.State.All<LogEntry>(), l => l.Text.Contains("Cross the beam (Acrobatics)", StringComparison.Ordinal));
        this.table.Refused(TestTable.AnnaMember, new RollCheck("check", "anna") { Way = 7 });
    }

    [Fact]
    public void TheDungeonMasterDecidesWhatAnIdeaTakes()
    {
        this.CallForBoth();
        this.table.As(TestTable.AnnaMember, new SuggestWay("check", "anna", "I talk to the guard."));
        Assert.Empty(((Check)this.table.ViewOf(TestTable.BenMember)["check"]).Ideas);
        this.table.Refused(TestTable.AnnaMember, new AnswerIdea("check", this.Check().Ideas[0].Id, true));
        this.table.Dm(new AnswerIdea("check", this.Check().Ideas[0].Id, true, new CheckWay(Ability.Charisma, "persuasion") { TargetNumber = 10 }));

        Assert.Equal(2, this.Check().WaysFor("anna").Count);
        Assert.Single(this.Check().WaysFor("ben"));
        Assert.Null(((Check)this.table.ViewOf(TestTable.AnnaMember)["check"]).OtherWays[0].TargetNumber);
        Assert.Empty(((Check)this.table.ViewOf(TestTable.BenMember)["check"]).OtherWays);
    }

    [Fact]
    public void TheNumberOfAnIdeaIsReadOnlyOnceTheDungeonMasterRevealsIt()
    {
        this.CallForBoth();
        this.table.As(TestTable.AnnaMember, new SuggestWay("check", "anna", "I talk to the guard."));
        this.table.Dm(new AnswerIdea("check", this.Check().Ideas[0].Id, true, new CheckWay(Ability.Charisma, "persuasion") { TargetNumber = 10 }));
        var entry = this.table.State.All<LogEntry>().Single(l => l.Text.Contains("against 10", StringComparison.Ordinal));
        Assert.False(this.table.ViewOf(TestTable.AnnaMember).ContainsKey(entry.Id));
        this.table.Refused(TestTable.AnnaMember, new RevealLogEntry(entry.Id));
        this.table.Dm(new RevealLogEntry(entry.Id));

        Assert.True(this.table.ViewOf(TestTable.AnnaMember).ContainsKey(entry.Id));
        Assert.True(this.table.ViewOf(TestTable.BenMember).ContainsKey(entry.Id));
    }

    [Fact]
    public void AnIdeaMayWorkWithoutARoll()
    {
        this.CallForBoth();
        this.table.As(TestTable.AnnaMember, new SuggestWay("check", "anna", "I talk to the guard."));
        this.table.Dm(new AnswerIdea("check", this.Check().Ideas[0].Id, true));
        Assert.True(this.Check().IsOpen);
        this.table.Refused(TestTable.AnnaMember, new RollCheck("check", "anna"));
        this.table.Dice.Then(9);
        this.table.As(TestTable.BenMember, new RollCheck("check", "ben"));

        Assert.False(this.Check().IsOpen);
    }

    [Fact]
    public void AGiftOfTheDungeonMasterHelpsAsOftenAsItMay()
    {
        this.Anna(c => c with { Inventory = [new InventoryItem { Id = "coin", Name = "Old coin", Powers = [Luck()] }] });
        this.Call(new Check { Kind = CheckKind.Ability, Ability = Ability.Wisdom, TargetNumber = 12 });
        this.table.Dice.Then(2, 15);
        this.table.As(TestTable.AnnaMember, new RollCheck("check", "anna"));
        this.table.As(TestTable.AnnaMember, new TurnCheck("check", "anna", "luck"));

        Assert.True(this.Result().IsSuccess);
        Assert.Equal("Old coin", this.Sheet().Triggers.Single(t => t.Id == "luck").Source);
        Assert.Empty(CheckRules.SecondChances(this.Sheet(), CheckKind.Ability, new CheckWay(Ability.Wisdom)));
    }

    [Fact]
    public void PlayersCannotGiveTheirThingsPowers()
    {
        this.Anna(c => c with { Inventory = [new InventoryItem { Id = "coin", Name = "Old coin", Powers = [Luck()] }] });
        var anna = this.table.State.Get<Character>("anna")!;
        this.table.As(TestTable.AnnaMember, new SaveCharacter(anna with
        {
            ExtraActions = [Luck()],
            Inventory = [anna.Inventory[0] with { Powers = [] }, new InventoryItem { Id = "ring", Name = "Ring", Powers = [Luck()] }],
        }));

        var saved = this.table.State.Get<Character>("anna")!;
        Assert.Empty(saved.ExtraActions);
        Assert.Single(saved.Inventory[0].Powers);
        Assert.Empty(saved.Inventory[1].Powers);
    }

    [Fact]
    public void WithoutPermissionNoIdeaIsTaken()
    {
        this.Call(new Check { Kind = CheckKind.Ability, Ability = Ability.Strength });

        this.table.Refused(TestTable.AnnaMember, new SuggestWay("check", "anna", "I talk to the guard."));
    }

    [Fact]
    public void GuidanceIsCastBeforeAndUsedAfterTheRoll()
    {
        this.Anna(c => c with { ClassId = "cleric", SpellIds = ["guidance"] });
        this.Call(new Check { Kind = CheckKind.Ability, Ability = Ability.Wisdom, TargetNumber = 12 });
        this.table.Dice.Then(10);
        this.table.As(TestTable.AnnaMember, new RollCheck("check", "anna") { HelpIds = ["spell-guidance"] });
        Assert.True(this.Result().IsUndecided);
        Assert.True(this.Check().IsOpen);
        this.table.Dice.Then(3);
        this.table.As(TestTable.AnnaMember, new TurnCheck("check", "anna", "guidance-die"));

        Assert.Equal(13, this.Result().Roll.Total);
        Assert.True(this.Result().IsSuccess);
        Assert.False(this.Check().IsOpen);
        Assert.Empty(this.table.State.Get<Character>("anna")!.Effects);
        this.table.Refused(TestTable.AnnaMember, new TurnCheck("check", "anna", null));
    }

    [Fact]
    public void WhateverIsAlwaysOnCountsByItself()
    {
        this.Anna(c => c with { ClassId = "bard", Level = 2, Conditions = ["poisoned"] });
        this.Call(new Check { Kind = CheckKind.Skill, Ability = Ability.Intelligence, SkillId = "arcana" });
        this.table.Dice.Then(12, 8);
        this.table.As(TestTable.AnnaMember, new RollCheck("check", "anna"));

        // The lower die, +3 for Intelligence, +1 as a jack of all trades.
        Assert.Equal(12, this.Result().Roll.Total);
        Assert.Equal(["Jack of All Trades", "Poisoned"], this.Result().Helped);
    }

    [Theory]
    [InlineData(11, 0, RollMode.Normal, null, 0.5)]
    [InlineData(11, 0, RollMode.Advantage, null, 0.75)]
    [InlineData(11, 5, RollMode.Normal, null, 0.75)]
    [InlineData(11, 0, RollMode.Normal, "1d4", 0.625)]
    [InlineData(30, 0, RollMode.Normal, null, 0)]
    public void ChancesAreExact(int target, int bonus, RollMode mode, string? added, double expected) =>
        Assert.Equal(expected, CheckRules.Chance(target, bonus, mode, added is null ? [] : [new RollChange { Bonus = added }]), 6);

    private static ActionDefinition Luck() => new()
    {
        Id = "luck",
        Name = "Luck",
        Cost = ActionCost.Free,
        Trigger = new Trigger(Moment.CheckFails),
        Change = new RollChange { Rerolls = true },
        Limit = new ResourceDefinition("luck", "Luck", [1]),
    };

    private void CallForBoth() => this.Call(new Check { Kind = CheckKind.Skill, Ability = Ability.Strength, SkillId = "athletics", TargetNumber = 15, AllowsIdeas = true, CharacterIds = ["anna", "ben"] });

    private void Anna(Func<Character, Character> change) => this.table.Dm(new PutDocument(change(TestTable.Hero("anna", TestTable.AnnaMember, "fighter"))));

    private void Call(Check check) => this.table.Dm(new CallCheck(check with { Id = "check", CharacterIds = check.CharacterIds.Count > 0 ? check.CharacterIds : ["anna"] }));

    private Check Check() => this.table.State.Get<Check>("check")!;

    private CheckResult Result() => this.Check().ResultOf("anna")!;

    private CharacterSheet Sheet() => new(this.table.State.Get<Character>("anna")!, Repository.BasePack);
}
