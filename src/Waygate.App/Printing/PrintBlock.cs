namespace Waygate.App.Printing;

internal sealed record PrintBlock(IReadOnlyList<PrintPart> Parts, float Indent);
