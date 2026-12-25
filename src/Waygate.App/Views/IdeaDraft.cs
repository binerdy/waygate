using Waygate.Core.Campaigns;

namespace Waygate.App.Views;

internal sealed class IdeaDraft
{
    public bool IsApproving { get; set; }

    public CheckWay? Way { get; set; }

    public int? TargetNumber { get; set; }
}
