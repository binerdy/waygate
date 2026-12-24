namespace Waygate.App.Controls.Shaping;

internal sealed record SolidPatch(SolidPatchKind Kind, IReadOnlyList<Vec> Points, Vec Center, Vec Normal, int FaceIndex);
