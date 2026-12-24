namespace Waygate.PackImport.Wizard;

internal sealed class ChapterOrder : IComparer<string>
{
    public int Compare(string? x, string? y)
    {
        var byKind = IsAppendix(x).CompareTo(IsAppendix(y));
        return byKind != 0 ? byKind : string.CompareOrdinal(x, y);
    }

    private static bool IsAppendix(string? name) => name?.StartsWith("Appendix", StringComparison.Ordinal) == true;
}
