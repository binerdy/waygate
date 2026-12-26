using Waygate.Core.Characters;

namespace Waygate.App.Printing;

internal sealed record PrintedHero(CharacterSheet Sheet, string Player, ReadOnlyMemory<byte> Portrait);
