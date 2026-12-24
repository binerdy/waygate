namespace Waygate.Core.Catalog;

// Players edit a redacted copy; this puts the Dungeon Master's references back where the copy only had placeholders.
internal sealed class ReferenceRestorer
{
    private readonly Dictionary<string, Queue<string>> visible;
    private readonly Queue<string> missing;

    public ReferenceRestorer(IEnumerable<string> originals, IReadOnlyCollection<string> edited, Func<string, bool> isHidden)
    {
        var references = originals.SelectMany(ReferenceText.Split).Where(p => p.TargetId is not null).ToList();
        var present = edited.SelectMany(ReferenceText.TargetsIn).ToHashSet();
        this.visible = references.Where(r => present.Contains(r.TargetId!)).GroupBy(r => r.TargetId!).ToDictionary(g => g.Key, g => new Queue<string>(g.Select(Written)));
        var absent = references.Where(r => !present.Contains(r.TargetId!)).ToList();
        this.missing = new Queue<string>(absent.Where(r => isHidden(r.TargetId!)).Concat(absent.Where(r => !isHidden(r.TargetId!))).Select(Written));
    }

    public string Restore(string text) => string.Concat(ReferenceText.Split(text).Select(this.RestorePart));

    private static string Written(TextPart reference) => ReferenceText.Write(reference.Text, reference.TargetId!);

    private string RestorePart(TextPart part)
    {
        if (part.TargetId is not null)
        {
            return this.visible.TryGetValue(part.TargetId, out var originals) && originals.TryDequeue(out var original) ? original : Written(part);
        }

        var pieces = part.Text.Split(ReferenceText.Unknown);
        return pieces[0] + string.Concat(pieces.Skip(1).Select(p => (this.missing.TryDequeue(out var original) ? original : ReferenceText.Unknown) + p));
    }
}
