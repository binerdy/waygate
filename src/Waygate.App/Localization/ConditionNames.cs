using System.Globalization;

namespace Waygate.App.Localization;

internal static class ConditionNames
{
    // Rulebooks may bring their own conditions; those stay as they are written there.
    public static string Of(string condition)
    {
        var name = condition.Length > 0 ? string.Concat(condition[..1].ToUpper(CultureInfo.InvariantCulture), condition[1..]) : condition;
        return Tr(name);
    }
}
