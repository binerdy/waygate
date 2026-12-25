using Waygate.ApiTests.Support;
using Waygate.Core.Battles;

namespace Waygate.ApiTests;

public sealed class EncounterScalerTests
{
    private static readonly Combatant Rat = CombatantFactory.From(TestPack.Create().Creatures[0]) with { Challenge = 0.25, Experience = 50, MaxHitPoints = 7, HitPoints = 7 };

    [Fact]
    public void ASmallerPartyMeetsFewerOfAKind()
    {
        var battle = new Battle { Combatants = [.. Enumerable.Range(0, 6).Select(i => Rat with { Id = $"rat{i}" })] };

        var four = EncounterScaler.Adjust(battle, [1, 1, 1, 1], Difficulty.Moderate);
        var three = EncounterScaler.Adjust(battle, [1, 1, 1], Difficulty.Moderate);

        Assert.DoesNotContain(four, a => a.IsLeftOut);
        Assert.Equal(1, three.Count(a => a.IsLeftOut));
        Assert.Equal(3, EncounterScaler.Adjust(battle, [1, 1, 1], Difficulty.Low).Count(a => a.IsLeftOut));
        Assert.DoesNotContain(EncounterScaler.Adjust(battle, [1, 1, 1], Difficulty.Low, false), a => a.IsLeftOut);
    }

    [Fact]
    public void ADifferenceSmallerThanAStepCounts()
    {
        var ogre = Rat with { Challenge = 2, Experience = 450, MaxHitPoints = 59, HitPoints = 59 };

        var change = Assert.Single(EncounterScaler.Adjust(new Battle { Combatants = [ogre] }, [2, 2, 1, 1], Difficulty.Moderate));

        Assert.Equal(450, change.After.Experience);
        Assert.True(Assert.Single(EncounterScaler.Adjust(new Battle { Combatants = [ogre] }, [2, 1, 1], Difficulty.Moderate)).After.MaxHitPoints < 59);
    }

    [Fact]
    public void ArmorNeverRisesForAWeakerParty()
    {
        var cube = Rat with { ArmorClass = 6, Challenge = 2, Experience = 450, MaxHitPoints = 84, HitPoints = 84 };

        Assert.InRange(Assert.Single(EncounterScaler.Adjust(new Battle { Combatants = [cube] }, [1, 1], Difficulty.Low)).After.ArmorClass, 1, 6);
    }
}
