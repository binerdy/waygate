using Waygate.App.Services;
using Waygate.App.Toolkit;
using Waygate.Core.Characters;
using Waygate.Core.Rules;
using Waygate.Core.Table;

namespace Waygate.App.Views;

// Spells and features outside a battle.
public static class UseDialog
{
    public static bool IsOffered(ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return action is { IsForRests: false, GrantsAction: false, Trigger: ReactionTrigger.None } && (action.IsSpell || !action.IsAttack) && (action.Healing is not null || action.Effect is not { EndsWithBattle: true });
    }

    public static async Task UseAsync(GameContext game, CharacterSheet sheet, ActionDefinition action)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(action);
        var hero = sheet.Character;
        var isForOthers = !action.IsSelfOnly && game.Heroes.Count > 1 && (action.Healing is not null || action.TemporaryHitPoints is not null || action.Effect is not null || action.EndsConditions.Count > 0);
        var levels = action is { SpellLevel: > 0, HigherLevelDice: not null } ? sheet.Slots.Where(s => s.Level >= action.SpellLevel && s.Left > 0).Select(s => s.Level).ToList() : [];
        var level = levels.Count > 0 ? levels[0] : action.SpellLevel;
        var whom = action.MaxTargets > 1 ? Tr($"For whom? Up to {action.MaxTargets}") : Tr("For whom?");
        HashSet<string> chosen = [hero.Id];
        if (isForOthers || levels.Count > 1)
        {
            var form = Ui.Column(12,
                isForOthers ? Ui.Column(6, Ui.Label(whom), new HeroPicker(game, chosen, limit: Math.Max(1, action.MaxTargets))) : null,
                levels.Count > 1 ? Ui.Choice(levels, level, l => Tr($"Level {l}"), l => level = l, Tr("Slot")) : null);
            if (!await Ask.ShowAsync(action.Name, form, action.IsSpell ? Tr("Cast") : Tr("Use")))
            {
                return;
            }
        }

        await game.SendAsync(new UseAbility(hero.Id, action.Id, [.. chosen], level));
    }
}
