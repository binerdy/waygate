using System.Text.RegularExpressions;
using Waygate.Core.Battles;
using Waygate.Core.Campaigns;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Rules;

namespace Waygate.Core.Table;

// The single place that decides what leaves the hub. Anything not explicitly allowed here stays there.
public sealed partial class PlayerView(CampaignState state, string memberId)
{
    private readonly HashSet<string> own = [.. state.All<Character>().Where(c => c.MemberId == memberId && c.IsActive).Select(c => c.Id)];
    private HashSet<string>? remembered;

    public IReadOnlyDictionary<string, Document> Documents()
    {
        var visible = new Dictionary<string, Document>();
        foreach (var document in state.Documents.Values)
        {
            if (this.Project(document) is { } projected)
            {
                visible[document.Id] = projected;
            }
        }

        return visible;
    }

    public bool CanSeePicture(string pictureId) =>
        this.IsShown(state.Scene, SceneKind.Picture, pictureId) ||
        this.PicturesOnceShown().Contains(pictureId) ||
        this.FoggedMap(pictureId) is not null ||
        state.All<GameMap>().Any(m => !m.HasFog && m.PictureId == pictureId && this.CanSeeMap(m.Id)) ||
        state.All<Character>().Any(c => c.IsActive && c.PortraitId == pictureId) ||
        state.Info.DungeonMasterPictureId == pictureId ||
        state.All<Member>().Any(m => m.IsApproved && m.PictureId == pictureId) ||
        state.Get<Picture>(pictureId)?.IsFrom(memberId) == true ||
        state.All<CatalogEntry>().Any(e => e.PictureIds.Contains(pictureId) && e.IsUnlocked(pictureId, this.own)) ||
        (this.VisibleBattle() is { } battle && this.Seen(battle).Any(c => c.PictureId == pictureId)) ||
        (state.Info is { Theme: CampaignInfo.OwnTheme, Look.PictureId: { } background } && background == pictureId);

    public GameMap? FoggedMap(string pictureId) => Fog.IsPicture(pictureId) ? state.All<GameMap>().FirstOrDefault(m => m.HasFog && this.CanSeeMap(m.Id) && Fog.PictureIdOf(m) == pictureId) : null;

    // Knowing an id is not enough: a portrait is public, so only what was shown or uploaded may become one.
    public bool MayUsePicture(string pictureId) => state.Get<Picture>(pictureId) is not null && this.CanSeePicture(pictureId);

    public IReadOnlyList<TableSignal> Signals(IReadOnlyList<TableSignal> signals) =>
        [.. signals.Where(s => !s.IsForDungeonMasterOnly && (s.CharacterIds is null || s.CharacterIds.Any(this.own.Contains))).Select(this.OutOfFog).OfType<TableSignal>().Select(this.ProjectSignal)];

    public string PlainText(string text) => ReferenceText.ToPlainText(this.Narrate(text));

    public string Restore(string original, string edited) => this.Restore([original], [edited])[0];

    public IReadOnlyList<string> Restore(IReadOnlyList<string> originals, IReadOnlyList<string> edited)
    {
        var restorer = new ReferenceRestorer(originals, edited, id => this.Redact(id, string.Empty) == ReferenceText.Unknown);
        return [.. edited.Select(restorer.Restore)];
    }

    public Document? Project(Document document) => document switch
    {
        CampaignInfo info => info with { Name = this.Rename(info.Name), Summary = this.Rename(info.Summary), Look = info.Theme == CampaignInfo.OwnTheme ? info.Look : null },
        Scene scene => this.IsAddressed(scene.CharacterIds, scene.CharacterIds.Count == 0) ? this.ProjectScene(scene) : new Scene(),
        Member member => new Member { Id = member.Id, Name = member.Name, IsApproved = member.IsApproved, DiceSkinId = member.DiceSkinId, PictureId = member.PictureId },
        Character character => this.ProjectCharacter(character),
        HeroChange change => this.own.Contains(change.CharacterId) ? change with { Base = this.ProjectOwn(change.Base), Edited = this.ProjectOwn(change.Edited) } : null,
        Note note => this.ProjectNote(note),
        SessionRecord record => record.IsPublished ? record with { Title = this.Rename(record.Title), Text = this.Rename(record.Text) } : null,
        LogEntry entry => this.IsAddressed(entry.CharacterIds, entry.IsForEveryone) ? this.ProjectLog(entry) : null,
        Check check => this.ProjectCheck(check),
        CatalogEntry entry => this.ProjectEntry(entry),
        Picture picture => this.CanSeePicture(picture.Id) ? this.ProjectPicture(picture) : null,
        GameMap map => this.CanSeeMap(map.Id) ? this.ProjectMap(map) : null,
        Battle battle => battle.Id == this.VisibleBattle()?.Id ? this.ProjectBattle(battle) : null,
        _ => null,
    };

    private static string HealthOf(Combatant combatant)
    {
        if (combatant.IsDead)
        {
            return "Defeated";
        }

        return ((double)combatant.HitPoints / Math.Max(1, combatant.MaxHitPoints)) switch
        {
            <= 0 => "Down",
            <= 0.25 => "Barely standing",
            <= 0.5 => "Bloodied",
            < 1 => "Hurt",
            _ => "Unhurt",
        };
    }

    private static PendingReaction Outline(PendingReaction pending) => new() { Id = pending.Id, Moment = pending.Moment, ReactorId = pending.ReactorId, SourceId = pending.SourceId };

    private static string NumberOf(string name) => TrailingNumber().Match(name).Value;

    // References are left out, so two entries that mention each other cannot send this into a circle.
    private static string HeadingOf(Snippet snippet)
    {
        const int Few = 6;
        var title = ReferenceText.Replace(snippet.Title, (_, _) => "…").Trim();
        var words = ReferenceText.Replace(snippet.Text.Replace("**", string.Empty, StringComparison.Ordinal), (_, _) => "…").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var beginning = words.Length > Few ? [.. words.Take(Few), "…"] : words;
        return title.Length > 0 ? title : string.Join(' ', beginning);
    }

    [GeneratedRegex(@"\s+\d+$")]
    private static partial Regex TrailingNumber();

    private Combatant Outline(Combatant combatant) => new()
    {
        Id = combatant.Id,
        Name = this.NameOf(combatant),
        Side = combatant.Side,
        CharacterId = combatant.CharacterId,
        PictureId = combatant.PictureId,
        Color = combatant.Color,
        Cell = combatant.Cell,
        Size = combatant.Size,
        Initiative = combatant.Initiative,
        Conditions = combatant.Conditions,
        IsDead = combatant.IsDead,
        DeathSaveSuccesses = combatant.DeathSaveSuccesses,
        DeathSaveFailures = combatant.DeathSaveFailures,
        HitPoints = combatant.IsDown ? 0 : 1,
        Health = HealthOf(combatant),
    };

    private List<string> Mine(IReadOnlyList<string> characterIds) => [.. characterIds.Where(this.own.Contains)];

    private bool IsAddressed(IReadOnlyList<string> characterIds, bool isForEveryone) => isForEveryone || characterIds.Any(this.own.Contains);

    // Whatever was once put on the table can be looked at again.
    private HashSet<string> PicturesOnceShown() =>
        this.remembered ??= [.. state.All<LogEntry>().Where(l => l.PictureId is not null && this.IsAddressed(l.CharacterIds, l.IsForEveryone)).Select(l => l.PictureId!).Except(state.All<GameMap>().Where(m => m.HasFog).Select(m => m.PictureId!))];

    private bool IsShown(Scene scene, SceneKind kind, string id) =>
        scene.Kind == kind && scene.TargetId == id && this.IsAddressed(scene.CharacterIds, scene.CharacterIds.Count == 0);

    private Battle? VisibleBattle()
    {
        var scene = state.Scene;
        return scene.Kind == SceneKind.Battle && this.IsAddressed(scene.CharacterIds, scene.CharacterIds.Count == 0) && state.Get<Battle>(scene.TargetId) is { Status: not BattleStatus.Prepared } battle ? battle : null;
    }

    private bool CanSeeMap(string mapId) => this.IsShown(state.Scene, SceneKind.Map, mapId) || this.VisibleBattle()?.MapId == mapId;

    private Scene ProjectScene(Scene scene) => scene.Kind == SceneKind.Battle && this.VisibleBattle() is null ? new Scene() : scene with { CharacterIds = [], Caption = this.Rename(scene.Caption) };

    private LogEntry ProjectLog(LogEntry entry) => entry with
    {
        Text = entry.Kind == LogKind.Battle ? this.Narrate(entry.Text) : this.NewsOf(entry) ?? this.Rename(entry.Text),
        CharacterIds = this.Mine(entry.CharacterIds),
        IsForOthersToo = entry.IsForEveryone || entry.CharacterIds.Any(c => !this.own.Contains(c)),
    };

    // As long as the name is unknown, what was learned says more than "Unknown Event".
    private string? NewsOf(LogEntry entry)
    {
        if (state.Get<CatalogEntry>(entry.EntryId) is not { Alias.Length: 0 } about || about.IsUnlocked(Unlock.Name, this.own))
        {
            return null;
        }

        var heading = about.Snippets.Where(s => s.Id == entry.SnippetId && about.IsUnlocked(s.Id, this.own)).Select(HeadingOf).FirstOrDefault(h => h.Length > 0);
        return heading is null ? null : $"Something new: {ReferenceText.Write(heading, about.Id)}";
    }

    private Picture ProjectPicture(Picture picture) => picture with
    {
        Name = string.Empty,
        Tags = [],
        MemberId = picture.IsFrom(memberId) ? memberId : null,
        OtherMemberIds = [],
    };

    private Character? ProjectCharacter(Character character)
    {
        if (!character.IsActive)
        {
            return null;
        }

        if (character.MemberId == memberId)
        {
            return this.ProjectOwn(character);
        }

        return new Character
        {
            Id = character.Id,
            Name = character.Name,
            MemberId = character.MemberId,
            Status = character.Status,
            SpeciesId = character.SpeciesId,
            ClassId = character.ClassId,
            Level = character.Level,
            PortraitId = character.PortraitId,
            Appearance = this.Rename(character.Appearance),
        };
    }

    private Character ProjectOwn(Character character) => character with
    {
        Appearance = this.Rename(character.Appearance),
        Backstory = this.Rename(character.Backstory),
        Personality = this.Rename(character.Personality),
        Weaknesses = [.. character.Weaknesses.Select(this.Rename)],
        Inventory = [.. character.Inventory.Select(i => i with { Name = this.Rename(i.Name), Notes = this.Rename(i.Notes), Powers = [.. i.Powers.Select(this.Rename)] })],
        Comments = [.. character.Comments.Select(c => c with { Topic = this.Rename(c.Topic), Text = this.Rename(c.Text), Reply = this.Rename(c.Reply) })],
        ExtraActions = [.. character.ExtraActions.Select(this.Rename)],
    };

    private Note? ProjectNote(Note note)
    {
        if (!this.CanRead(note))
        {
            return null;
        }

        string Read(string text) => ReferenceText.Replace(text, (id, shown) =>
            note.CharacterId is not null && state.Get<Note>(id) is { } other && other.CharacterId == note.CharacterId && !this.CanRead(other) ? shown : this.Redact(id, shown));
        return note with { Text = Read(note.Text), Title = Read(note.Title) };
    }

    private bool CanRead(Note note) => note.IsShared || (note.CharacterId is not null && this.own.Contains(note.CharacterId));

    private Check? ProjectCheck(Check check)
    {
        // Everyone sees who has to roll what; numbers stay with the people involved unless the target is public.
        var isInvolved = check.CharacterIds.Any(this.own.Contains);
        if (!check.IsOpen && !isInvolved)
        {
            return null;
        }

        return check with
        {
            Title = this.Rename(check.Title),
            TargetNumber = check.ShowsTargetNumber ? check.TargetNumber : null,
            OtherWays = [.. check.OtherWays.Where(w => w.CharacterId is null || this.own.Contains(w.CharacterId)).Select(w => w with { TargetNumber = check.ShowsTargetNumber ? w.TargetNumber : null })],
            Ideas = [.. check.Ideas.Where(i => this.own.Contains(i.CharacterId))],
            Results = [.. check.Results.Where(r => isInvolved || r.IsSuccess is null || check.ShowsTargetNumber).Select(r => this.own.Contains(r.CharacterId) || r.Way is null ? r : r with { Way = r.Way with { Text = string.Empty } })],
        };
    }

    private CatalogEntry? ProjectEntry(CatalogEntry entry)
    {
        if (!entry.Unlocks.Any(u => this.own.Contains(u.CharacterId)))
        {
            return null;
        }

        return new CatalogEntry
        {
            Id = entry.Id,
            Kind = entry.Kind,
            Name = this.KnownName(entry),
            ParentId = state.Get<CatalogEntry>(entry.ParentId) is { } parent && this.Knows(parent) ? parent.Id : null,
            Snippets = [.. entry.Snippets.Where(s => entry.IsUnlocked(s.Id, this.own)).Select(s => s with { Title = this.Rename(s.Title), Text = this.Rename(s.Text) })],
            Relations = [.. entry.Relations.Where(r => entry.IsUnlocked(r.Id, this.own) && this.KnowsTarget(r.TargetId)).Select(r => r with { Label = this.Rename(r.Label) })],
            PictureIds = [.. entry.PictureIds.Where(p => entry.IsUnlocked(p, this.own))],
            Unlocks = [.. entry.Unlocks.Where(u => this.own.Contains(u.CharacterId))],
        };
    }

    private GameMap ProjectMap(GameMap map)
    {
        var fog = new Fog(map);
        return map with
        {
            Name = string.Empty,
            PictureId = Fog.PictureIdOf(map),
            Walls = fog.IsThere ? [.. map.Walls.Where(c => !fog.Covers(c))] : map.Walls,
            DifficultTerrain = fog.IsThere ? [.. map.DifficultTerrain.Where(c => !fog.Covers(c))] : map.DifficultTerrain,
            Markers = [.. map.Markers.Where(m => !m.IsHidden && !fog.Hides(m)).Select(m => m with { Label = this.Rename(m.Label), TargetId = m.TargetId is not null && this.KnowsTarget(m.TargetId) ? m.TargetId : null })],
        };
    }

    private IEnumerable<Combatant> Seen(Battle battle)
    {
        var fog = new Fog(state.Get<GameMap>(battle.MapId));
        return battle.Combatants.Where(c => !c.IsHidden && !fog.Hides(c));
    }

    // A path must not show where somebody went after stepping into the fog.
    private TableSignal? OutOfFog(TableSignal signal)
    {
        if (signal.Path.Count == 0 || state.Get<Battle>(signal.BattleId) is not { } battle)
        {
            return signal;
        }

        var fog = new Fog(state.Get<GameMap>(battle.MapId));
        var mover = signal.Kind == SignalKind.Move ? battle.Find(signal.SourceId) : null;
        if (!fog.IsThere || mover is { CharacterId: not null })
        {
            return signal;
        }

        IReadOnlyList<Cell> seen = mover is null ? [.. signal.Path.Where(c => !fog.Covers(c))] : [.. signal.Path.TakeWhile(c => !fog.Covers(c, mover.Size))];
        return seen.Count > 0 ? signal with { Path = seen } : null;
    }

    private Battle ProjectBattle(Battle battle)
    {
        var visible = this.Seen(battle).ToList();
        var ids = visible.Select(c => c.Id).ToHashSet();
        return battle with
        {
            Name = this.Rename(battle.Name),
            Notes = string.Empty,
            Combatants = [.. visible.Select(c => this.IsOwn(c) ? c with { Actions = [.. c.Actions.Select(this.Rename)] } : this.Outline(c))],
            CurrentId = battle.CurrentId is not null && ids.Contains(battle.CurrentId) ? battle.CurrentId : null,
            Pending = [.. battle.Pending.Where(p => ids.Contains(p.ReactorId) && ids.Contains(p.SourceId)).Select(p => this.IsOwn(battle.Find(p.ReactorId)!) ? this.ProjectReaction(p, battle) : Outline(p))],
            Suspended = null,
        };
    }

    private bool IsOwn(Combatant combatant) => combatant.CharacterId is not null && this.own.Contains(combatant.CharacterId);

    private PendingReaction ProjectReaction(PendingReaction pending, Battle battle)
    {
        if (pending.About is not { } about)
        {
            return pending;
        }

        var source = battle.Find(about.SourceId);
        var isOwnRoll = about.Ability is not null || source is null || this.IsOwn(source);
        return pending with
        {
            About = new Occasion
            {
                SourceId = about.SourceId,
                TargetId = about.TargetId,
                ActionId = isOwnRoll ? about.ActionId : null,
                Title = this.Rename(about.Title),
                Roll = battle.HidesFoeRolls && !isOwnRoll && source!.Side != Side.Heroes ? null : about.Roll,
                WasSuccess = about.WasSuccess,
                Ability = about.Ability,
                SpellLevel = about.SpellLevel,
            },
        };
    }

    private TableSignal ProjectSignal(TableSignal signal)
    {
        var named = signal.WithTexts(t => signal.BattleId is null ? ReferenceText.ToPlainText(this.Rename(t)) : this.PlainText(t)) with { CharacterIds = null, HidesOutcome = false };
        return signal is { HidesOutcome: true, Throw.CharacterId: var thrower } && (thrower is null || !this.own.Contains(thrower)) ? named with { Throw = named.Throw! with { Outcome = null } } : named;
    }

    private bool Knows(CatalogEntry entry) => entry.Unlocks.Any(u => this.own.Contains(u.CharacterId));

    private bool KnowsTarget(string id) => state.Get<Character>(id) is { IsActive: true } || (state.Get<CatalogEntry>(id) is { } entry && this.Knows(entry));

    private string KnownName(CatalogEntry entry)
    {
        if (entry.IsUnlocked(Unlock.Name, this.own))
        {
            return entry.Name;
        }

        if (entry.Alias.Length > 0)
        {
            return entry.Alias;
        }

        var heading = EntryKind.Happenings.Contains(entry.Kind) ? entry.Snippets.Where(s => entry.IsUnlocked(s.Id, this.own)).Select(HeadingOf).FirstOrDefault(h => h.Length > 0) : null;
        return heading ?? $"Unknown {entry.Kind}";
    }

    // On the field everybody sees a figure, known or not, so it needs a name; a number tells several of a kind apart.
    private string NameOnTheField(CatalogEntry entry, string shown) => entry.IsUnlocked(Unlock.Name, this.own) ? shown : this.KnownName(entry) + NumberOf(shown);

    private string NameOf(Combatant combatant)
    {
        if (combatant.EntryId is null)
        {
            return this.Rename(combatant.Name);
        }

        return state.Get<CatalogEntry>(combatant.EntryId) is { } entry ? this.NameOnTheField(entry, combatant.Name) : ReferenceText.Unknown;
    }

    private string Rename(string text) => ReferenceText.Replace(text, this.Redact);

    private ActionDefinition Rename(ActionDefinition action) => action with { Name = this.Rename(action.Name), Text = this.Rename(action.Text) };

    private string Narrate(string text) => ReferenceText.Replace(text, (id, shown) =>
    {
        if (state.Get<CatalogEntry>(id) is not { } entry)
        {
            return this.Redact(id, shown);
        }

        var name = this.NameOnTheField(entry, shown);
        return this.Knows(entry) ? ReferenceText.Write(name, id) : name;
    });

    private string Redact(string id, string shown)
    {
        if (state.Get<CatalogEntry>(id) is { } entry)
        {
            if (!this.Knows(entry))
            {
                return ReferenceText.Unknown;
            }

            // The Dungeon Master may have written "the baker" instead of the name; that wording is only safe once the name is known.
            return ReferenceText.Write(entry.IsUnlocked(Unlock.Name, this.own) ? shown : this.KnownName(entry), id);
        }

        if (state.Get<Note>(id) is { } note && this.CanRead(note))
        {
            return ReferenceText.Write(shown, id);
        }

        return state.Get<Character>(id) is { IsActive: true } character ? ReferenceText.Write(character.Name, id) : ReferenceText.Unknown;
    }
}
