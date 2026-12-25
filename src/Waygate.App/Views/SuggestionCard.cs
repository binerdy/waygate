using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Infrastructure.Ai;

namespace Waygate.App.Views;

// What the assistant prepared for a player, with everything it would change.
public static class SuggestionCard
{
    public static Border Build(GameContext game, SuggestionBox box, Suggestion suggestion)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(box);
        ArgumentNullException.ThrowIfNull(suggestion);
        return Ui.Card(Ui.Column(8,
            Ui.Row(8, Ui.Chip(Topic(suggestion)), suggestion.IsShared ? Ui.Soft(Tr("Everyone can read it")) : null),
            Ui.Heading(Title(suggestion)),
            suggestion.Reason.Length > 0 ? Ui.Soft(suggestion.Reason, 12) : null,
            suggestion.Text.Length > 0 ? Ui.Rich(suggestion.Text, game.Open, 13) : null,
            suggestion.Details.Count > 0 ? Ui.Column(2, suggestion.Details.Select(d => Ui.Text($"{Tr(d.Label)}: {Tr(d.Value)}", 13))) : null,
            suggestion.Changes.Count > 0 ? ChangePanel.List(game, suggestion.Changes, true) : null,
            suggestion.IsSent ? Ui.Soft(Tr("After that it goes to your Dungeon Master for review."), 12) : null,
            suggestion.IsDraft ? Ui.Soft(Tr("After that it waits under “Your changes” until you send it to your Dungeon Master."), 12) : null,
            Ui.Row(8, Ui.Primary(Tr("Accept"), () => AcceptAsync(game, box, suggestion), Glyph.Check), Ui.Button(Tr("Discard"), () => box.Discard(suggestion.Id)))), 14, "PanelRaisedBrush");
    }

    private static string Topic(Suggestion suggestion) => suggestion.Topic switch
    {
        SuggestionTopic.Character => Tr("Character"),
        SuggestionTopic.Note when suggestion.IsRemoval => Tr("Delete the note"),
        SuggestionTopic.Note => Tr("Note"),
        _ => Tr("At the table"),
    };

    private static string Title(Suggestion suggestion) => suggestion switch
    {
        { Title.Length: > 0 } => Read(suggestion.Title),
        { Topic: SuggestionTopic.Character } => Tr("Unnamed"),
        _ => Tr("Untitled"),
    };

    // What is still being typed belongs to the version the suggestion is applied to.
    private static async Task AcceptAsync(GameContext game, SuggestionBox box, Suggestion suggestion)
    {
        foreach (var save in game.Unsaved.ToList())
        {
            await save();
        }

        var outcome = await box.AcceptAsync(game.Session, suggestion.Id);
        if (outcome.Error is { } error)
        {
            Toaster.Fail(error);
        }
        else if (suggestion.IsSent)
        {
            Toaster.Say(Tr("Your Dungeon Master will have a look."));
        }
        else if (suggestion.Topic != SuggestionTopic.Table)
        {
            Toaster.Say(Tr("Saved."));
        }

        game.Refresh();
    }
}
