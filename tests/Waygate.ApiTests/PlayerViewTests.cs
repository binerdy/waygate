using Waygate.ApiTests.Support;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.ApiTests;

public sealed class PlayerViewTests
{
    private readonly TestTable table = new();

    [Fact]
    public void LockedEntriesNeverLeaveTheHub()
    {
        this.table.Dm(new PutDocument(Spy()));

        var sent = this.table.SentTo(TestTable.AnnaMember);

        Assert.DoesNotContain("Mordecai", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("spy", sent, StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnlockedSnippetReachesOnlyThatCharacterAndHidesTheRest()
    {
        this.table.Dm(new PutDocument(Spy()));
        this.table.Dm(new SetUnlocks("spy", ["clue"], ["anna"]));

        var anna = this.table.SentTo(TestTable.AnnaMember);
        var ben = this.table.SentTo(TestTable.BenMember);

        Assert.Contains("the crow rises", anna, StringComparison.Ordinal);
        Assert.Contains("The hooded stranger", anna, StringComparison.Ordinal);
        Assert.DoesNotContain("Mordecai", anna, StringComparison.Ordinal);
        Assert.DoesNotContain("double agent", anna, StringComparison.Ordinal);
        Assert.DoesNotContain("crow", ben, StringComparison.Ordinal);
        Assert.DoesNotContain("stranger", ben, StringComparison.Ordinal);
    }

    [Fact]
    public void ReferencesToLockedEntriesAreRedacted()
    {
        this.table.Dm(new PutDocument(Spy()));
        this.table.Dm(new PutDocument(new CatalogEntry { Id = "inn", Kind = EntryKind.Location, Name = "The Inn", Snippets = [new Snippet { Id = "s", Text = "Run by @[Mordecai](spy)." }] }));
        this.table.Dm(new SetUnlocks("inn", [Unlock.Name, "s"], ["anna"]));

        Assert.DoesNotContain("Mordecai", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);

        this.table.Dm(new SetUnlocks("spy", [Unlock.Name], ["anna"]));

        Assert.Contains("Mordecai", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
    }

    [Fact]
    public void PlayersSeeTheLookOfTheCampaignOnlyWhileItIsUsed()
    {
        this.table.Dm(new PutDocument(new Picture { Id = "sky", Name = "Betrayal at dawn" }));
        this.table.Dm(new PutDocument(this.table.State.Info with { Theme = CampaignInfo.OwnTheme, Look = new CampaignLook { PictureId = "sky", Animations = [LookAnimation.Snow] } }));

        Assert.True(new PlayerView(this.table.State, TestTable.AnnaMember).CanSeePicture("sky"));
        Assert.Equal([LookAnimation.Snow], ((CampaignInfo)this.table.ViewOf(TestTable.AnnaMember)[CampaignInfo.FixedId]).Look!.Animations);
        Assert.DoesNotContain("Betrayal", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);

        this.table.Dm(new PutDocument(this.table.State.Info with { Theme = "pirate" }));

        Assert.False(new PlayerView(this.table.State, TestTable.AnnaMember).CanSeePicture("sky"));
        Assert.Null(((CampaignInfo)this.table.ViewOf(TestTable.AnnaMember)[CampaignInfo.FixedId]).Look);
    }

    [Fact]
    public void HiddenCombatantsAndFoeNumbersStaySecret()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new PutDocument(battle with { Notes = "Reinforcements in round 3", Combatants = [.. battle.Combatants, new Combatant { Id = "assassin", Name = "Lurking Assassin", IsHidden = true, Cell = new Cell(5, 5) }] }));

        var seen = (Battle)this.table.ViewOf(TestTable.AnnaMember)[battle.Id];
        var goblin = seen.Find("goblin")!;

        Assert.Null(seen.Find("assassin"));
        Assert.Empty(goblin.Actions);
        Assert.Equal(new Combatant().ArmorClass, goblin.ArmorClass);
        Assert.Equal("Unhurt", goblin.Health);
        Assert.NotEmpty(seen.Find("hero-anna")!.Actions);
        Assert.Empty(seen.Find("hero-ben")!.Actions);
        Assert.DoesNotContain("Reinforcements", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
    }

    [Fact]
    public void SecretsOfOtherMembersStayPrivate()
    {
        this.table.As(TestTable.BenMember, new SaveNote(new Note { CharacterId = "ben", Text = "I do not trust Anna." }));
        this.table.Dm(new PutDocument(this.table.State.Get<Character>("ben")! with { Backstory = "Secretly a prince", Weaknesses = ["afraid of the dark"] }));

        var sent = this.table.SentTo(TestTable.AnnaMember);

        Assert.DoesNotContain("trust", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("prince", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("afraid", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("hash", sent, StringComparison.Ordinal);
    }

    [Fact]
    public void HiddenTargetNumbersAreNotSent()
    {
        this.table.Dm(new CallCheck(new Check { Id = "check", TargetNumber = 17, CharacterIds = ["anna"] }));

        Assert.Null(((Check)this.table.ViewOf(TestTable.AnnaMember)["check"]).TargetNumber);
        Assert.Contains("check", this.table.ViewOf(TestTable.BenMember).Keys);
    }

    [Fact]
    public void ASecretRollForAHeroStaysWithTheDungeonMaster()
    {
        var outcome = this.table.Dm(new RollDice("1d20", "Does Anna notice the ambush", "anna", IsSecret: true));

        Assert.DoesNotContain("ambush", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
        Assert.Empty(this.table.SignalsFor(TestTable.AnnaMember, outcome));
    }

    [Fact]
    public void ASecretThrowCanBeProvedLater()
    {
        this.table.Dm(new RollDice("1d20+3", IsSecret: true));
        var thrown = this.table.State.All<LogEntry>().Single(l => l.Kind == LogKind.Roll);
        Assert.DoesNotContain(thrown.Id, this.table.ViewOf(TestTable.AnnaMember).Keys);

        this.table.Dm(new RevealLogEntry(thrown.Id));
        this.table.Dm(new RevealLogEntry(thrown.Id));

        var seen = this.table.ViewOf(TestTable.AnnaMember).Values.OfType<LogEntry>().Where(l => l.Kind == LogKind.Roll).OrderBy(l => l.At).ToList();
        Assert.Equal(2, seen.Count);
        Assert.Contains(seen, l => l.Id == thrown.Id && l.At == thrown.At && l.Roll!.Total == thrown.Roll!.Total);
        Assert.Contains(seen, l => l.Id != thrown.Id && l.Text.StartsWith("The Dungeon Master reveals", StringComparison.Ordinal) && l.Roll!.Dice.SequenceEqual(thrown.Roll!.Dice));
    }

    [Theory]
    [InlineData("summary")]
    [InlineData("check")]
    [InlineData("comment")]
    [InlineData("marker")]
    [InlineData("relation")]
    [InlineData("personality")]
    [InlineData("caption")]
    public void ReferencesAreRedactedEverywhere(string where)
    {
        const string Text = "Beware of @[Mordecai](spy)";
        this.table.Dm(new PutDocument(Spy()));
        switch (where)
        {
            case "summary":
                this.table.Dm(new PutDocument(this.table.State.Info with { Summary = Text }));
                break;
            case "check":
                this.table.Dm(new CallCheck(new Check { Title = Text, CharacterIds = ["anna"] }));
                break;
            case "comment":
                this.table.Dm(new ReviewCharacter("anna", false, [new ReviewComment { Text = Text }]));
                break;
            case "personality":
                this.table.Dm(new PutDocument(this.table.State.Get<Character>("anna")! with { Personality = Text }));
                break;
            case "marker":
                this.table.Dm(new PutDocument(new GameMap { Id = "map", Markers = [new MapMarker { Label = Text, TargetId = "spy" }] }));
                this.table.Dm(new ShowScene(SceneKind.Map, "map", string.Empty, []));
                break;
            case "relation":
                this.table.Dm(new PutDocument(new CatalogEntry { Id = "inn", Name = "Inn", Relations = [new Relation { Id = "r", TargetId = "anna", Label = Text }] }));
                this.table.Dm(new SetUnlocks("inn", ["r"], ["anna"]));
                break;
            default:
                this.table.Dm(new PutDocument(new GameMap { Id = "map" }));
                this.table.Dm(new ShowScene(SceneKind.Map, "map", Text, []));
                break;
        }

        var sent = this.table.SentTo(TestTable.AnnaMember);
        Assert.Contains("Beware of", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("Mordecai", sent, StringComparison.Ordinal);
    }

    [Fact]
    public void AFighterWithAnUnknownNameAppearsUnderTheAlias()
    {
        var spy = Spy() with { Stats = this.table.Engine.Pack.Creatures[0] };
        this.table.Dm(new PutDocument(spy));
        this.table.Dm(new PutDocument(new Battle { Id = "prepared", Name = "Ambush", Combatants = [CombatantFactory.From(spy.Stats, spy.Name, entry: spy) with { Id = "foe", Initiative = 30 }] }));
        var id = this.table.Dm(new StartBattle("prepared")).CreatedId!;
        this.table.Dm(new BeginRounds(id));
        this.table.Dice.Then(20);
        var outcome = this.table.Dm(new UseAction(id, "foe", "scimitar", ["hero-anna"]));

        Assert.Equal("The hooded stranger", this.table.Battle(id) is { } battle ? ((Battle)this.table.ViewOf(TestTable.AnnaMember)[battle.Id]).Find("foe")!.Name : null);
        Assert.DoesNotContain("Mordecai", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
        Assert.DoesNotContain(this.table.SignalsFor(TestTable.AnnaMember, outcome), s => s.Throw?.Thrower.Contains("Mordecai", StringComparison.Ordinal) == true);
        Assert.Contains(outcome.Signals, s => s.Throw?.Thrower.Contains("Mordecai", StringComparison.Ordinal) == true);
    }

    [Fact]
    public void TheOutcomeOfASecretTargetStaysWithThoseInvolved()
    {
        this.table.Dm(new CallCheck(new Check { Id = "check", TargetNumber = 17, CharacterIds = ["anna"] }));
        var outcome = this.table.As(TestTable.AnnaMember, new RollCheck("check", "anna"));

        Assert.Null(Assert.Single(this.table.SignalsFor(TestTable.BenMember, outcome)).Throw!.Outcome);
        Assert.NotNull(Assert.Single(this.table.SignalsFor(TestTable.AnnaMember, outcome)).Throw!.Outcome);
    }

    [Fact]
    public void EverybodyReadsWhatACheckCameTo()
    {
        this.table.Dice.Then(11, 4);
        this.table.Dm(new CallCheck(new Check { Id = "check", Title = "Stealth", TargetNumber = 12, CharacterIds = ["anna", "ben"] }));
        this.table.As(TestTable.BenMember, new RollCheck("check", "ben"));
        this.table.As(TestTable.AnnaMember, new RollCheck("check", "anna"));
        this.table.Dm(new CloseCheck("check"));

        var summary = Assert.Single(this.table.State.All<LogEntry>(), l => l is { Kind: LogKind.Check, IsForEveryone: true });
        Assert.StartsWith("Stealth: Ben ", summary.Text, StringComparison.Ordinal);
        Assert.Contains(", Anna ", summary.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("Success", summary.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void ACheckClosedEarlyTellsWhatWasRolled()
    {
        this.table.Dm(new CallCheck(new Check { Id = "check", Title = "Stealth", CharacterIds = ["anna", "ben"] }));
        this.table.As(TestTable.BenMember, new RollCheck("check", "ben"));
        this.table.Dm(new CloseCheck("check"));

        Assert.Single(this.table.State.All<LogEntry>(), l => l is { Kind: LogKind.Check, IsForEveryone: true });
        Assert.DoesNotContain("check", this.table.ViewOf("member-guest").Keys);
    }

    [Fact]
    public void KeptEnemyRollsAreNotInTheReactionQuestion()
    {
        var battle = this.table.StartBattle();
        this.table.Dm(new PutDocument(battle with { HidesFoeRolls = true }));
        this.table.Dm(new MoveCombatant(battle.Id, "hero-ben", new Cell(3, 1), true));
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { TakesTurnNow = true });
        this.table.Dice.Then(14);
        this.table.Dm(new UseAction(battle.Id, "goblin", "scimitar", ["hero-ben"]));

        var pending = Assert.Single(((Battle)this.table.ViewOf(TestTable.BenMember)[battle.Id]).Pending);
        Assert.Null(pending.About!.Roll);
    }

    [Fact]
    public void AFoesSaveDcStaysHiddenWithItsRolls()
    {
        var battle = this.table.StartBattle();
        var breath = new ActionDefinition { Id = "breath", Name = "Breath", Automation = Automation.Full, Save = new SaveRequirement(Ability.Dexterity, 17), Damage = [new DamagePart("1d6", "fire")] };
        this.table.Dm(new PutDocument(battle with { HidesFoeRolls = true, Combatants = [.. battle.Combatants.Select(c => c.Id == "goblin" ? c with { Actions = [breath] } : c)] }));
        this.table.Dm(new ChangeCombatant(battle.Id, "goblin") { TakesTurnNow = true });
        this.table.Dm(new UseAction(battle.Id, "goblin", "breath", ["hero-anna"]));

        Assert.DoesNotContain("17", string.Join(' ', this.table.ViewOf(TestTable.AnnaMember).Values.OfType<LogEntry>().Select(l => l.Text)), StringComparison.Ordinal);
    }

    [Fact]
    public void SavingTheSheetKeepsReferencesThePlayerCannotRead()
    {
        this.table.Dm(new PutDocument(Spy()));
        this.table.Dm(new PutDocument(this.table.State.Get<Character>("anna")! with { Backstory = "Raised by @[Mordecai](spy)." }));
        var copy = (Character)this.table.ViewOf(TestTable.AnnaMember)["anna"];
        this.table.As(TestTable.AnnaMember, new SaveCharacter(copy with { Backstory = $"{copy.Backstory} Then I left." }));

        Assert.Equal("Raised by @[Mordecai](spy). Then I left.", this.table.State.Get<Character>("anna")!.Backstory);
    }

    [Fact]
    public void ProposalsStayWithTheDungeonMaster()
    {
        this.table.Dm(new PutDocument(new Proposal { Id = "idea", Entry = Spy() }));
        this.table.Dm(new PutDocument(new BattleProposal { Id = "fight", Battle = new Battle { Name = "Night raid" }, Reason = "They sleep" }));

        var view = this.table.ViewOf(TestTable.AnnaMember);

        Assert.DoesNotContain("idea", view.Keys);
        Assert.DoesNotContain("fight", view.Keys);
        Assert.DoesNotContain("Night raid", this.table.SentTo(TestTable.AnnaMember), StringComparison.Ordinal);
        this.table.Refused(TestTable.AnnaMember, new PutDocument(new BattleProposal { Battle = new Battle() }));
    }

    private static CatalogEntry Spy() => new()
    {
        Id = "spy",
        Name = "Mordecai",
        Alias = "The hooded stranger",
        Tags = ["spy"],
        Snippets = [new Snippet { Id = "clue", Title = "A note", Text = "At the dawn of midnight, the crow rises." }, new Snippet { Id = "truth", Text = "He is a double agent." }],
    };
}
