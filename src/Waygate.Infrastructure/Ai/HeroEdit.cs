using System.ComponentModel;
using Waygate.Core.Rules;

namespace Waygate.Infrastructure.Ai;

internal sealed record HeroEdit
{
    [Description("The name of the hero.")]
    public string? Name { get; init; }

    [Description("Name of the species or origin.")]
    public string? Species { get; init; }

    [Description("Name of the class. A new class clears skills, expertise, spells and choices, so give them as well.")]
    public string? Class { get; init; }

    [Description("Name of the subclass, once the level grants one.")]
    public string? Subclass { get; init; }

    [Description("Name of the background.")]
    public string? Background { get; init; }

    [Description("The six scores before bonuses. They have to be the rolled scores, or 15, 14, 13, 12, 10 and 8, in any order.")]
    public AbilityScores? Scores { get; init; }

    [Description("The abilities that get the free bonuses of the species, complete list.")]
    public IReadOnlyList<Ability>? SpeciesBonuses { get; init; }

    [Description("One ability per improvement point, complete list. An ability can occur twice.")]
    public IReadOnlyList<Ability>? Improvements { get; init; }

    [Description("The chosen skills, complete list, without those that come from species or background.")]
    public IReadOnlyList<string>? Skills { get; init; }

    [Description("The skills with expertise, complete list.")]
    public IReadOnlyList<string>? Expertise { get; init; }

    [Description("Chosen options of features, such as a fighting style. Features that are not touched keep their options.")]
    public IReadOnlyList<string>? Choices { get; init; }

    [Description("The feats, complete list.")]
    public IReadOnlyList<string>? Feats { get; init; }

    [Description("The special powers of this setting, complete list.")]
    public IReadOnlyList<string>? Powers { get; init; }

    [Description("The cantrips and spells the hero knows, complete list, without those that are always known.")]
    public IReadOnlyList<string>? Spells { get; init; }

    [Description("Only the belongings that change.")]
    public IReadOnlyList<BelongingDraft>? Belongings { get; init; }

    [Description("The gold the hero has afterwards.")]
    public int? Gold { get; init; }

    [Description("What others see. Every other player can read it.")]
    public string? Appearance { get; init; }

    [Description("The background story, complete text. Write @Name to link something the player knows.")]
    public string? Backstory { get; init; }

    [Description("The personality, complete text.")]
    public string? Personality { get; init; }

    [Description("Weaknesses for role-play, complete list, one short sentence each.")]
    public IReadOnlyList<string>? Weaknesses { get; init; }

    [Description("Name or id of a picture from list_hero_options with Pictures.")]
    public string? Portrait { get; init; }

    [Description("Answers to comments of the Dungeon Master.")]
    public IReadOnlyList<ReplyDraft>? Replies { get; init; }
}
