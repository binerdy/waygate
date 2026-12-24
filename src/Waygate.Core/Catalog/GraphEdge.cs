namespace Waygate.Core.Catalog;

// Mentions come from references in a text, everything else was linked by hand.
public sealed record GraphEdge(string FromId, string ToId, string Label, bool IsMention);
