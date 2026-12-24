using Waygate.Core.Rules;

namespace Waygate.PackImport.Reading;

// Without a cost the entry is a trait.
internal sealed record CreatureEntry(string Name, string Text, ActionCost? Cost, bool IsLegendary = false);
