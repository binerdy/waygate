namespace Waygate.App.Theming;

public sealed record ThemePalette
{
    public static IReadOnlyList<ThemePalette> All { get; } =
    [
        new()
        {
            Id = "tavern", Name = "Tavern", Stage = "#1E1620", StageDeep = "#100B12", Panel = "#2D2127", PanelRaised = "#3D2D30", Line = "#604743", Text = "#FCF1E0", TextSoft = "#CDB49F",
            Accent = "#F5A742", AccentSoft = "#533822", OnAccent = "#241305", Danger = "#EC6A54", Success = "#8CC683", DisplayFont = "Georgia",
        },
        new()
        {
            Id = "pirate", Name = "Pirate", Stage = "#0C2430", StageDeep = "#061219", Panel = "#12323F", PanelRaised = "#1A4252", Line = "#2B5B6C", Text = "#FBF3DF", TextSoft = "#A9C4C6",
            Accent = "#F2B632", AccentSoft = "#4B4526", OnAccent = "#231804", Danger = "#F0644B", Success = "#5CC9A0", DisplayFont = "Rockwell",
        },
        new()
        {
            Id = "wizard", Name = "Wizard", Stage = "#15122B", StageDeep = "#0A0818", Panel = "#211C40", PanelRaised = "#2D2756", Line = "#443B78", Text = "#F3EEFF", TextSoft = "#B2A8D8",
            Accent = "#D9B45B", AccentSoft = "#40385C", OnAccent = "#1D1606", Danger = "#E76B86", Success = "#6FCBB2", DisplayFont = "Palatino Linotype",
        },
    ];

    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Stage { get; init; }

    public required string StageDeep { get; init; }

    public required string Panel { get; init; }

    public required string PanelRaised { get; init; }

    public required string Line { get; init; }

    public required string Text { get; init; }

    public required string TextSoft { get; init; }

    public required string Accent { get; init; }

    public required string AccentSoft { get; init; }

    public required string OnAccent { get; init; }

    public required string Danger { get; init; }

    public required string Success { get; init; }

    public required string DisplayFont { get; init; }

    public static ThemePalette Find(string? id) => All.FirstOrDefault(p => p.Id == id) ?? All[0];
}
