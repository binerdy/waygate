using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Dice;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

internal sealed class CommandContext(CampaignState state, Actor actor, RulePack pack, IDiceSource dice, TimeProvider timeProvider)
{
    private readonly Dictionary<string, Document?> changed = [];
    private readonly List<TableSignal> animated = [];

    public Actor Actor { get; } = actor;

    public RulePack Pack { get; } = pack;

    public IDiceSource Dice { get; } = dice;

    public DateTimeOffset Now { get; } = timeProvider.GetUtcNow();

    public string? CreatedId { get; set; }

    public string Label { get; set; } = string.Empty;

    // Housekeeping such as joining must not be what "undo" takes back.
    public bool IsUndoable { get; set; } = true;

    public IReadOnlyList<TableSignal> Signals => this.animated;

    public IReadOnlyList<DocumentChange> Changes =>
    [
        .. this.changed
            .Select(c => new DocumentChange(c.Key, state.Documents.GetValueOrDefault(c.Key), c.Value))
            .Where(c => !ReferenceEquals(c.Before, c.After)),
    ];

    public T? Find<T>(string? id)
        where T : Document
    {
        if (id is null)
        {
            return null;
        }

        return this.changed.TryGetValue(id, out var own) ? own as T : state.Get<T>(id);
    }

    public T Require<T>(string? id)
        where T : Document => this.Find<T>(id) ?? throw new RuleException("This no longer exists.");

    public IEnumerable<T> All<T>()
        where T : Document => state.All<T>().Where(d => !this.changed.ContainsKey(d.Id)).Concat(this.changed.Values.OfType<T>());

    public void Put(Document document) => this.changed[document.Id] = document;

    public void Remove(string id) => this.changed[id] = null;

    public void RequireDungeonMaster()
    {
        if (!this.Actor.IsDungeonMaster)
        {
            throw new RuleException("Only the Dungeon Master can do this.");
        }
    }

    public PlayerView ViewOfPlayer() => new(state, this.Actor.MemberId!);

    public Character RequireOwnCharacter(string? characterId)
    {
        var character = this.Find<Character>(characterId);
        return character is not null && (this.Actor.IsDungeonMaster || (character is { IsActive: true, MemberId: not null } && character.MemberId == this.Actor.MemberId))
            ? character
            : throw new RuleException("This is not your character.");
    }

    public CharacterSheet Sheet(Character character) => new(character, this.Pack);

    public string SkinFor(string? characterId) => this.Find<Member>(this.Find<Character>(characterId)?.MemberId)?.DiceSkinId ?? DungeonMasterSkin(this.Find<CampaignInfo>(CampaignInfo.FixedId)?.BaseTheme);

    public void Log(LogKind kind, string text, IReadOnlyList<string> characterIds, bool isForEveryone = false, DiceRoll? roll = null, string? entryId = null, string? snippetId = null, string? pictureId = null) =>
        this.Put(new LogEntry { At = this.Now.AddTicks(this.changed.Count), Kind = kind, Text = text, CharacterIds = characterIds, IsForEveryone = isForEveryone, Roll = roll, EntryId = entryId, SnippetId = snippetId, PictureId = pictureId });

    public void Signal(TableSignal signal) => this.animated.Add(signal);

    public void Throw(DiceRoll roll, string thrower, string label, string? characterId, string? outcome = null, bool isSecret = false, bool hidesOutcome = false) =>
        this.Signal(new TableSignal
        {
            Kind = SignalKind.Throw,
            IsForDungeonMasterOnly = isSecret,
            HidesOutcome = hidesOutcome,
            Throw = new DiceThrow { Thrower = thrower, CharacterId = characterId, Label = label, SkinId = this.SkinFor(characterId), Seed = this.Dice.Roll(1_000_000), Roll = roll, Outcome = outcome, IsSecret = isSecret },
        });

    private static string DungeonMasterSkin(string? theme) => DiceSkin.All.LastOrDefault(s => s.Theme == theme)?.Id ?? DiceSkin.DefaultId;
}
