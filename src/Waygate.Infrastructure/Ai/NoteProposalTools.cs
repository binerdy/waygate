using System.ComponentModel;
using Microsoft.Extensions.AI;
using Waygate.Core.Campaigns;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.Infrastructure.Ai;

internal sealed class NoteProposalTools(PlayerDesk desk)
{
    private const int MaxTitle = 200;
    private const int MaxText = 8000;

    public IReadOnlyList<AIFunction> Functions =>
    [
        ToolFactory.Create(this.Propose, "propose_note", "Suggests a new note in the player's journal, or a change to one of their notes. Nothing is written until the player accepts it."),
    ];

    private string Propose(
        [Description("The heading.")] string? title = null,
        [Description("The complete text. Write @Name to link something the player knows.")] string? text = null,
        [Description("Id of the note to change, from read_notes. Leave empty for a new one.")] string? noteId = null,
        [Description("True when all players should be able to read it.")] bool? isShared = null,
        [Description("True to delete the note with this id.")] bool isDeleted = false,
        [Description("One sentence for the player.")] string? reason = null,
        [Description("Name of the hero, only when the player has several.")] string? hero = null) => PlayerDesk.Answer(() =>
    {
        var known = noteId is null ? new Note { CharacterId = desk.Hero(hero).Id } : this.Own(noteId.Trim());
        var suggestion = new Suggestion { Topic = SuggestionTopic.Note, Title = known.Title, Text = known.Text, Reason = reason ?? string.Empty, Commands = _ => [new RemoveNote(known.Id)] };
        if (isDeleted)
        {
            return noteId is null ? throw PlayerDesk.No("say which note.") : desk.Put(suggestion with { IsRemoval = true, StillFits = s => s.Get<Note>(known.Id) is not null });
        }

        var link = new CampaignDirectory(desk.State);
        var newTitle = title is null ? null : PlayerDesk.Limit(title, MaxTitle);
        var newText = text is null ? null : link.Link(PlayerDesk.Limit(text, MaxText));
        Note Written(Note note) => note with { Title = newTitle ?? note.Title, Text = newText ?? note.Text, IsShared = isShared ?? note.IsShared };
        var written = Written(known);
        return written == known || written.Title.Length + written.Text.Length == 0
            ? throw PlayerDesk.No("give the note a title or a text.")
            : desk.Put(suggestion with { Title = written.Title, Text = written.Text, IsShared = written.IsShared, Commands = s => [new SaveNote(Written(s.State.Get<Note>(known.Id) ?? known))] });
    });

    private Note Own(string id)
    {
        var note = desk.State.Get<Note>(id) ?? throw PlayerDesk.No($"There is no note \"{id}\". Use read_notes.");
        return desk.State.Get<Character>(note.CharacterId)?.MemberId == desk.Session.MemberId ? note : throw PlayerDesk.No("This note belongs to somebody else.");
    }
}
