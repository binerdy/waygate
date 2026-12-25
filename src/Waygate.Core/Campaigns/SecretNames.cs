using System.Text.RegularExpressions;
using Waygate.Core.Catalog;
using Waygate.Core.Characters;
using Waygate.Core.Table;

namespace Waygate.Core.Campaigns;

// A linked name is hidden from whoever does not know it; a name that is only typed is not.
public static class SecretNames
{
    private const int ShortestName = 3;

    public static IReadOnlyList<CatalogEntry> In(CampaignState state, string text)
    {
        ArgumentNullException.ThrowIfNull(state);
        var typed = ReferenceText.Replace(text, (_, _) => " ");
        var heroes = state.All<Character>().Where(c => c is { IsActive: true, MemberId: not null }).Select(c => c.Id).ToList();
        return [.. state.All<CatalogEntry>().Where(e => e.Name.Length >= ShortestName && heroes.Exists(h => !e.IsUnlocked(Unlock.Name, [h])) && Word(e.Name).IsMatch(typed)).OrderByDescending(e => e.Name.Length)];
    }

    public static string Link(CampaignState state, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return In(state, text).Aggregate(text, (known, entry) => string.Concat(ReferenceText.Split(known).Select(p => p.TargetId is { } id ? ReferenceText.Write(p.Text, id) : Word(entry.Name).Replace(p.Text, m => ReferenceText.Write(m.Value, entry.Id)))));
    }

    private static Regex Word(string name) => new($@"(?<!\w){Regex.Escape(name)}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}
