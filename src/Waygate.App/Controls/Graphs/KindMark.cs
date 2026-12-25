using SkiaSharp;
using Waygate.App.Controls.Painting;
using Waygate.Core.Catalog;

namespace Waygate.App.Controls.Graphs;

internal sealed class KindMark
{
    private static readonly Dictionary<string, KindMark> Known = new(StringComparer.OrdinalIgnoreCase)
    {
        [EntryKind.Hero] = new("#FFD166", "M12,2 L20,5 V11 C20,16.5 16.5,20 12,22 C7.5,20 4,16.5 4,11 V5 Z M12,6.6 L10.6,9.9 L7,10.2 L9.8,12.5 L8.9,16 L12,14.1 L15.1,16 L14.2,12.5 L17,10.2 L13.4,9.9 Z"),
        [EntryKind.Battle] = new("#F2554A", "M3,2.5 L7,3 L21,17 L19.4,18.6 L21.5,20.7 L20.7,21.5 L18.6,19.4 L17,21 L3,7 Z M21,2.5 L17,3 L13.4,6.6 L17.4,10.6 L21,7 Z M10.6,13.4 L7,17 L4.6,19.4 L2.5,20.7 L3.3,21.5 L5.4,19.4 L7,21 L9,19 L6.6,16.6 L11.8,14.6 Z"),
        [EntryKind.Person] = new("#F0A56B", "M12,3 A4.4,4.4 0 1 1 11.99,3 Z M3.8,21 C3.8,15.6 7.4,13.4 12,13.4 C16.6,13.4 20.2,15.6 20.2,21 Z"),
        [EntryKind.Creature] = new("#E0685A", "M4,3 C6,7 6.4,10 5.4,15 C3.4,11 2.8,7 4,3 Z M10,2 C12.4,8 12.6,14 10.6,21 C8.4,15 8,8 10,2 Z M17,2.6 C19.6,8 19.6,14 16.8,20.4 C15,14.6 14.8,8 17,2.6 Z"),
        [EntryKind.Faction] = new("#B98AE8", "M4,2 H6 V22 H4 Z M7,3.5 H20 L16.6,8.5 L20,13.5 H7 Z"),
        [EntryKind.Location] = new("#5FBF9B", "M12,2 C16.4,2 19.5,5.2 19.5,9.4 C19.5,14.4 14.6,18.4 12,22 C9.4,18.4 4.5,14.4 4.5,9.4 C4.5,5.2 7.6,2 12,2 Z M12,6.2 A3.2,3.2 0 1 0 12.01,6.2 Z"),
        [EntryKind.Item] = new("#E8CC55", "M7,3.5 H17 L22,9.5 L12,21.5 L2,9.5 Z M7.8,9.5 L12,17 L16.2,9.5 Z"),
        [EntryKind.Event] = new("#64B5F0", "M14,1.5 L4.5,13.5 H11 L9.6,22.5 L19.5,9.8 H13 Z"),
        [EntryKind.Quest] = new("#F28DB2", "M5,3 H17 A2.5,2.5 0 0 1 19.5,5.5 V16 H22 V18.5 A2.5,2.5 0 0 1 19.5,21 H8 A3,3 0 0 1 5,18 Z M8,7 V9 H16.5 V7 Z M8,11.5 V13.5 H16.5 V11.5 Z"),
        [EntryKind.Secret] = new("#93A0D0", "M12,5 C17,5 20.6,8.4 22.4,12 C20.6,15.6 17,19 12,19 C7,19 3.4,15.6 1.6,12 C3.4,8.4 7,5 12,5 Z M12,8 A4,4 0 1 0 12.01,8 Z M12,10.2 A1.8,1.8 0 1 1 11.99,10.2 Z"),
        [EntryKind.Handout] = new("#DCCDAF", "M5,2 H14.5 L19.5,7 V22 H5 Z M13.5,3.5 V8 H18 Z M8,11 V12.8 H16.5 V11 Z M8,15 V16.8 H16.5 V15 Z"),
        [EntryKind.Note] = new("#F4F0D8", "M17.2,2.6 L21.4,6.8 L8.6,19.6 L3,21 L4.4,15.4 Z M6.2,16.4 L5.6,18.4 L7.6,17.8 Z"),
        [EntryKind.Session] = new("#97CC6B", "M2,4.5 C5.4,3 9,3.4 11.2,5.4 V20.4 C9,18.6 5.4,18.4 2,19.6 Z M22,4.5 C18.6,3 15,3.4 12.8,5.4 V20.4 C15,18.6 18.6,18.4 22,19.6 Z"),
    };

    private static readonly KindMark Other = new("#A7B4BD", "M12,3 L14.6,9.4 L21,12 L14.6,14.6 L12,21 L9.4,14.6 L3,12 L9.4,9.4 Z");

    private KindMark(string color, string drawing)
    {
        this.Tone = Tone.Of(color);
        this.Drawing = SKPath.ParseSvgPathData(drawing);
        this.Drawing.FillType = SKPathFillType.EvenOdd;
    }

    public Tone Tone { get; }

    public SKPath Drawing { get; }

    public static KindMark Of(string kind) => Known.GetValueOrDefault(kind, Other);
}
