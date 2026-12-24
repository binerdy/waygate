using System.Globalization;

namespace Waygate.PackImport.Markup;

internal sealed class UniqueIds
{
    private readonly HashSet<string> taken = [];

    public string For(string name)
    {
        var slug = Names.Slug(name);
        var id = slug;
        var copy = 1;
        while (!this.taken.Add(id))
        {
            copy++;
            id = string.Create(CultureInfo.InvariantCulture, $"{slug}-{copy}");
        }

        return id;
    }
}
