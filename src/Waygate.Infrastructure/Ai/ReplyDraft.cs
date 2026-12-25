using System.ComponentModel;

namespace Waygate.Infrastructure.Ai;

internal sealed record ReplyDraft(
    [property: Description("Id of the comment, from read_my_hero.")] string CommentId,
    [property: Description("A short answer to the Dungeon Master in the name of the player.")] string? Reply = null,
    [property: Description("True when the hero now does what the comment asks for.")] bool IsDone = true);
