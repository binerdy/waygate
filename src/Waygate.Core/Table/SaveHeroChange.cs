using Waygate.Core.Characters;

namespace Waygate.Core.Table;

public sealed record SaveHeroChange(HeroChange Change) : Command;
