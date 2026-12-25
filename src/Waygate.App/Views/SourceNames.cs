using Waygate.Core.Rules;

namespace Waygate.App.Views;

internal static class SourceNames
{
    public static string Of(ActionDefinition action) => action.Source switch
    {
        "" when action.Id.StartsWith("basic-", StringComparison.Ordinal) => Tr("Everybody can"),
        "" when action.IsAttack => Tr("Weapon"),
        var itself when itself == action.Name => string.Empty,
        "Spell" => Tr("Spell"),
        "Feat" => Tr("Feat"),
        _ => Read(action.Source),
    };
}
