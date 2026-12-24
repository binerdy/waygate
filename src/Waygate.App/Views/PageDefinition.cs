namespace Waygate.App.Views;

public sealed record PageDefinition(string Id, string Title, string Glyph, Func<UIElement> Build);
