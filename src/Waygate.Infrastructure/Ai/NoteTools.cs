using System.ComponentModel;
using System.Globalization;
using Microsoft.Extensions.AI;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Infrastructure.Sessions;

namespace Waygate.Infrastructure.Ai;

internal sealed class NoteTools(IGameSession session)
{
    private const int MaxNotes = 40;

    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.Read, "read_notes", "Returns notes and the records of past evenings, newest first, with their ids."),
    ];

    private string Read([Description("Words to look for. Leave empty to read everything.")] string? query = null)
    {
        var words = TextSearch.Words(query);
        var notes = session.State.All<Note>().Select(n => (At: n.UpdatedAt, n.Title, n.Text, About: this.Describe(n)));
        var records = session.State.All<SessionRecord>().Select(r => (At: new DateTimeOffset(r.Day.ToDateTime(TimeOnly.MaxValue), TimeSpan.Zero), r.Title, r.Text, About: string.Create(CultureInfo.InvariantCulture, $"record of {r.Day:yyyy-MM-dd}")));
        var found = notes.Concat(records).Where(n => words.Count == 0 || TextSearch.Score(words, n.Title, n.Text) > 0).OrderByDescending(n => n.At).ToList();
        return found.Count == 0 ? "There are no notes about this." : string.Join("\n\n", found.Take(MaxNotes).Select(n => $"[{n.About}] {n.Title}\n{n.Text}".TrimEnd()));
    }

    private string Describe(Note note) => $"note {note.Id} of {session.State.Get<Character>(note.CharacterId)?.Name ?? "the Dungeon Master"}{(note.IsShared ? ", shared" : string.Empty)}";
}
