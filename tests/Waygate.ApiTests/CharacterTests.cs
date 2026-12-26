using Waygate.ApiTests.Support;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class CharacterTests
{
    private readonly TestTable table = new();

    [Fact]
    public void TheSheetFollowsTheRules()
    {
        var hero = TestTable.Hero("x", null, "fighter") with
        {
            Level = 5,
            SkillIds = ["athletics"],
            Inventory = [new InventoryItem { Id = "a", ItemId = "chain", IsEquipped = true }, new InventoryItem { Id = "b", ItemId = "buckler", IsEquipped = true }, new InventoryItem { Id = "c", ItemId = "bow" }],
        };

        var sheet = new CharacterSheet(hero, this.table.Engine.Pack);

        Assert.Equal(3, sheet.Proficiency);
        Assert.Equal(16, sheet.Abilities.Strength);
        Assert.Equal(18, sheet.ArmorClass);
        Assert.Equal(12 + (4 * (6 + 2)), sheet.MaxHitPoints);
        Assert.Equal(6, sheet.SaveBonus(Ability.Strength));
        Assert.Equal(6, sheet.CheckBonus(Ability.Strength, "athletics"));
        Assert.Equal(2, sheet.AttacksPerAction);
        var bow = sheet.Actions.Single(a => a.Id == "weapon-c");
        Assert.Equal(5, bow.AttackBonus);
        Assert.Equal("1d8+2", bow.Damage[0].Dice);
    }

    [Fact]
    public void ReviewLoopRunsUntilApproval()
    {
        this.table.Dm(new PutDocument(new Character { Id = "seat", Name = "Empty seat" }));
        this.table.As(TestTable.AnnaMember, new ClaimCharacter("seat"));
        this.table.Refused(TestTable.BenMember, new ClaimCharacter("seat"));
        this.table.As(TestTable.AnnaMember, new RollAbilityScores("seat"));
        this.table.Refused(TestTable.AnnaMember, new RollAbilityScores("seat"));
        this.table.As(TestTable.AnnaMember, new SaveCharacter(this.table.State.Get<Character>("seat")! with { Name = "Nyra", SpeciesId = "human", ClassId = "fighter", Level = 20, MaxHitPointsOverride = 999 }));
        this.table.As(TestTable.AnnaMember, new SubmitCharacter("seat"));
        this.table.Refused(TestTable.AnnaMember, new SubmitCharacter("seat"));

        this.table.Dm(new ReviewCharacter("seat", false, [new ReviewComment { Id = "c1", Text = "Tell me more about her past." }]));
        this.table.Refused(TestTable.AnnaMember, new SubmitCharacter("seat"));
        var commented = this.table.State.Get<Character>("seat")!;
        this.table.As(TestTable.AnnaMember, new SaveCharacter(commented with { Backstory = "Born at sea.", Comments = [commented.Comments[0] with { IsResolved = true, Reply = "Done", Text = "changed" }] }));
        this.table.As(TestTable.AnnaMember, new SubmitCharacter("seat"));
        this.table.Dm(new ReviewCharacter("seat", true, []));

        var approved = this.table.State.Get<Character>("seat")!;
        Assert.Equal(CharacterStatus.Approved, approved.Status);
        Assert.Equal(1, approved.Level);
        Assert.Null(approved.MaxHitPointsOverride);
        Assert.Equal("Tell me more about her past.", approved.Comments[0].Text);
        Assert.True(approved.HitPoints > 0);
    }

    [Fact]
    public void TheNextReviewShowsWhatIsNew()
    {
        this.table.Dm(new PutDocument(new Character { Id = "seat", Name = "Nyra", MemberId = TestTable.AnnaMember, SpeciesId = "human", ClassId = "fighter", Backstory = "Born at sea." }));
        this.table.As(TestTable.AnnaMember, new SubmitCharacter("seat"));
        Assert.Null(this.table.State.Get<SeenHero>("seat-seen"));

        this.table.Dm(new ReviewCharacter("seat", false, []));
        this.table.As(TestTable.AnnaMember, new SaveCharacter(this.table.State.Get<Character>("seat")! with { Backstory = "Born on a mountain.", Weaknesses = ["afraid of water"] }));
        this.table.As(TestTable.AnnaMember, new SubmitCharacter("seat"));

        var news = HeroComparison.Between(this.table.State.Get<SeenHero>("seat-seen")!.Hero, this.table.State.Get<Character>("seat")!, this.table.Engine.Pack);
        Assert.Equal(["Background story", "Weaknesses"], news.Select(n => n.Field));
        Assert.Equal(("Born at sea.", "Born on a mountain."), (news[0].Before, news[0].After));
        Assert.DoesNotContain("seat-seen", this.table.ViewOf(TestTable.AnnaMember).Keys);

        this.table.Dm(new ReviewCharacter("seat", true, []));
        Assert.Null(this.table.State.Get<SeenHero>("seat-seen"));

        var hero = this.table.State.Get<Character>("seat")!;
        var rolled = Assert.Single(HeroComparison.Between(hero, hero with { HitPointRolls = [4, 6] }, this.table.Engine.Pack));
        Assert.Equal(("Rolled hit points", "4, 6"), (rolled.Field, rolled.After));

        this.table.Dm(new GrantLevel(["seat"]));
        Assert.Equal(1, this.table.State.Get<SeenHero>("seat-seen")!.Hero.Level);

        this.table.Dm(new RemoveDocument("seat"));
        Assert.Null(this.table.State.Get<SeenHero>("seat-seen"));
    }

    [Fact]
    public void ChecksAreRolledByTheHubAndOnlyThoseInvolvedLearnWhetherItWasEnough()
    {
        this.table.Dm(new CallCheck(new Check { Id = "check", Kind = CheckKind.Ability, Ability = Ability.Strength, TargetNumber = 15, CharacterIds = ["anna"] }));
        this.table.Refused(TestTable.BenMember, new RollCheck("check", "anna"));
        this.table.Dice.Then(12);

        var outcome = this.table.As(TestTable.AnnaMember, new RollCheck("check", "anna"));

        var check = this.table.State.Get<Check>("check")!;
        Assert.False(check.IsOpen);
        Assert.True(check.Results[0].IsSuccess);
        Assert.Equal(15, check.Results[0].Roll.Total);
        Assert.Equal("ember", Assert.Single(outcome.Signals).Throw!.SkinId);
        Assert.Contains(this.table.ViewOf(TestTable.AnnaMember).Values.OfType<LogEntry>(), l => l.Kind == LogKind.Check);
        Assert.Equal("Strength check: Anna 15", Assert.Single(this.table.ViewOf(TestTable.BenMember).Values.OfType<LogEntry>(), l => l.Kind == LogKind.Check).Text);
        this.table.Refused(TestTable.AnnaMember, new RollCheck("check", "anna"));
    }

    [Fact]
    public void ALongRestRestoresAndALevelReopensTheSheet()
    {
        this.table.As(TestTable.BenMember, new TrackCharacter("ben") { HitPoints = 3, SlotsUsed = [2, 1] });
        this.table.Dm(new TakeRest(RestKind.LongRest, ["ben"]));
        var rested = this.table.State.Get<Character>("ben")!;
        Assert.Empty(rested.SlotsUsed);
        Assert.Equal(new CharacterSheet(rested, this.table.Engine.Pack).MaxHitPoints, rested.HitPoints);

        this.table.Dm(new GrantLevel(["ben"]));
        this.table.Dice.Then(5);
        this.table.As(TestTable.BenMember, new RollHitPoints("ben"));
        this.table.Refused(TestTable.BenMember, new RollHitPoints("ben"));
        Assert.Equal([5], this.table.State.Get<Character>("ben")!.HitPointRolls);
    }

    [Fact]
    public void PlayersCannotUseDungeonMasterCommands()
    {
        this.table.Refused(TestTable.AnnaMember, new PutDocument(new CampaignInfo { Name = "Mine now" }));
        this.table.Refused(TestTable.AnnaMember, new RemoveDocument("ben"));
        this.table.Refused(TestTable.AnnaMember, new SetUnlocks("x", ["name"], ["anna"]));
        this.table.Refused(TestTable.AnnaMember, new UndoLast());
        this.table.Refused(TestTable.AnnaMember, new GrantLevel(["anna"]));
        this.table.Refused(TestTable.AnnaMember, new SaveNote(new Note { Id = "ben", CharacterId = "anna" }));
    }

    [Fact]
    public void TheAuditSeesExtraFeatsAndExpertise()
    {
        var pack = this.table.Engine.Pack with { Feats = [new Feat { Id = "tough", Name = "Tough" }] };
        var honest = TestTable.Hero("x", null, "fighter") with { SkillIds = ["athletics"] };

        var before = CharacterAudit.Review(new CharacterSheet(honest, pack));
        var after = CharacterAudit.Review(new CharacterSheet(honest with { FeatIds = ["tough"], ExpertiseIds = ["athletics"] }, pack));

        Assert.Equal(["1 feat chosen; the level grants 0.", "Expertise in 1 skill chosen, 0 to choose."], after.Except(before));
    }

    [Fact]
    public void AFeatNeedsTheLevelOrAnOriginThatGrantsIt()
    {
        var pack = this.table.Engine.Pack with { Feats = [new Feat { Id = "tough", Name = "Tough" }] };
        var gifted = pack with { Species = [new Species { Id = "human", Name = "Human", Features = [new RuleFeature { Id = "gift", Name = "Feat", Level = 1 }] }] };
        var beginner = TestTable.Hero("x", null, "fighter") with { SpeciesId = "human", Level = 1 };
        var veteran = beginner with { Level = 4 };

        Assert.Equal(0, new CharacterSheet(beginner, pack).FeatsLeft);
        Assert.Equal(1, new CharacterSheet(veteran, pack).FeatsLeft);
        Assert.Equal(0, new CharacterSheet(veteran with { FeatIds = ["tough"] }, pack).FeatsLeft);
        Assert.Equal(0, new CharacterSheet(veteran with { Improvements = [Ability.Strength] }, pack).FeatsLeft);
        Assert.Equal(1, new CharacterSheet(beginner, gifted).FeatsLeft);
        Assert.Contains("0 feats chosen; the level grants 1.", CharacterAudit.Review(new CharacterSheet(beginner, gifted)));

        var chosen = new CharacterSheet(veteran with { FeatIds = ["tough"] }, gifted);
        Assert.Equal((1, 2), (chosen.FeatsLeft, chosen.ImprovementPoints));
    }
}
