namespace Waygate.App.Views;

internal sealed class ChallengeDraft
{
    public int Way { get; set; } = -1;

    // A way that is added later is the player's own idea, just approved.
    public int KnownWays { get; set; }

    public HashSet<string> HelpIds { get; } = [];

    public string Natural { get; set; } = string.Empty;
}
