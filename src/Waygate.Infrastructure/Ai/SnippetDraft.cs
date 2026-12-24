using System.ComponentModel;

namespace Waygate.Infrastructure.Ai;

internal sealed record SnippetDraft(
    [property: Description("One paragraph. The Dungeon Master reveals paragraphs one by one, so keep secrets in their own snippet.")] string Text,
    [property: Description("A short heading.")] string? Title = null);
