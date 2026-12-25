using System.Text.Json;
using Microsoft.UI.Dispatching;
using Waygate.Core;
using Waygate.Core.Campaigns;
using Waygate.Core.Table;
using Waygate.Infrastructure.Sessions;

namespace Waygate.App.Services;

public sealed class ReadMarks
{
    private const string Start = "start";

    private readonly GameContext game;
    private readonly RemoteSession session;
    private readonly Dictionary<string, DateTimeOffset> marks;
    private CampaignState? counted;
    private ILookup<string, LogEntry> found = Enumerable.Empty<LogEntry>().ToLookup(l => l.Id);

    public ReadMarks(GameContext game, RemoteSession session)
    {
        this.game = game;
        this.session = session;
        this.marks = session.ReadMarks is { Length: > 0 } json ? JsonSerializer.Deserialize<Dictionary<string, DateTimeOffset>>(json, WaygateJson.Options)! : [];
        if (this.marks.Count == 0)
        {
            this.Mark(Start, session.State.All<LogEntry>().Select(l => l.At).Concat(session.State.All<Note>().Select(n => n.UpdatedAt)).DefaultIfEmpty().Max());
        }
    }

    public bool IsNew(string id) => this.AtOf(id) is { } at && at > this.ReadAt(id);

    public IReadOnlySet<string> NewTexts(string entryId)
    {
        var known = this.ReadAt(entryId);
        return this.Discoveries()[entryId].Where(l => l.At > known).Select(l => l.SnippetId).OfType<string>().ToHashSet();
    }

    public int CountEntries(string page) => this.Count(page, this.Discoveries().Select(g => g.Key).Where(this.game.State.Documents.ContainsKey));

    public int CountNotes(string page) => this.Count(page, this.game.State.All<Note>().Select(n => n.Id).Concat(this.game.State.All<SessionRecord>().Select(r => r.Id)));

    public void Read(string id)
    {
        if (this.IsNew(id))
        {
            this.Mark(id, this.AtOf(id)!.Value);

            // Pages read while they are drawn, and what was drawn before them still says "New".
            DispatcherQueue.GetForCurrentThread().TryEnqueue(this.game.Refresh);
        }
    }

    public void OpenPage(string page)
    {
        var latest = this.Discoveries().SelectMany(g => g).Select(l => l.At).Concat(this.game.State.All<Note>().Select(n => n.UpdatedAt)).Concat(this.game.State.All<SessionRecord>().Select(r => r.PublishedAt).OfType<DateTimeOffset>()).DefaultIfEmpty().Max();
        if (latest > this.ReadAt(page))
        {
            this.Mark(page, latest);
        }
    }

    private int Count(string page, IEnumerable<string> ids)
    {
        var opened = this.ReadAt(page);
        return ids.Count(id => this.AtOf(id) is { } at && at > opened && at > this.ReadAt(id));
    }

    private DateTimeOffset ReadAt(string id) => this.marks.TryGetValue(id, out var own) ? own : this.marks.GetValueOrDefault(Start);

    // A shared note counts once; its author may still be typing.
    private DateTimeOffset? AtOf(string id)
    {
        if (this.game.State.Get<SessionRecord>(id) is { } record)
        {
            return record.PublishedAt;
        }

        if (this.game.State.Get<Note>(id) is not { } note)
        {
            return this.Discoveries()[id].Max(l => (DateTimeOffset?)l.At);
        }

        return (!note.IsByDungeonMaster && this.game.OwnHeroes.Any(h => h.Id == note.CharacterId)) || this.marks.ContainsKey(id) ? null : note.UpdatedAt;
    }

    private ILookup<string, LogEntry> Discoveries()
    {
        if (!ReferenceEquals(this.counted, this.game.State))
        {
            this.counted = this.game.State;
            this.found = this.counted.All<LogEntry>().Where(l => l is { Kind: LogKind.Discovery, EntryId: not null }).ToLookup(l => l.EntryId!);
        }

        return this.found;
    }

    private void Mark(string id, DateTimeOffset at)
    {
        this.marks[id] = at;
        this.session.ReadMarks = JsonSerializer.Serialize(this.marks, WaygateJson.Options);
    }
}
