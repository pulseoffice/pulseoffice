using PulseOffice.Documents.Layout.Queries;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioCaretRoom
{
    ImageBounds Within(FolioEditor editor, ImageBounds largest);

    DocumentSize Fitted(FolioEditor editor, DocumentSize size);
}

public sealed class FolioCaretRoom(IStoryPlaces places) : IFolioCaretRoom
{
    private const double SmallestSide = 12;

    public ImageBounds Within(FolioEditor editor, ImageBounds largest)
    {
        ArgumentNullException.ThrowIfNull(largest);
        return Room(editor) is { } room
            ? largest with { Largest = new DocumentSize(Smaller(largest.Largest.Width, room.Width), Smaller(largest.Largest.Height, room.Height)) }
            : largest;
    }

    public DocumentSize Fitted(FolioEditor editor, DocumentSize size)
    {
        if (Room(editor) is not { } room) return size;
        var share = Math.Min(1, Math.Min(room.Width.Value / (double)Math.Max(1, size.Width.Value), room.Height.Value / (double)Math.Max(1, size.Height.Value)));
        return share >= 1 ? size : new DocumentSize(new Twip((int)Math.Floor(size.Width.Value * share)), new Twip(Math.Max(1, (int)Math.Floor(size.Height.Value * share))));
    }

    private DocumentSize? Room(FolioEditor editor)
    {
        ArgumentNullException.ThrowIfNull(editor);
        if (places.Room(editor.Layout, editor.Caret.ParagraphId, editor.RegionPage) is not { Width: > 0, Height: > 0 } room) return null;
        var paragraph = editor.EffectiveParagraph();
        var width = room.Width - Math.Max(0, Finite(paragraph.MarginLeft)) - Math.Max(0, Finite(paragraph.MarginRight));
        return new DocumentSize(Down(Math.Max(Math.Min(SmallestSide, room.Width), width)), Down(room.Height));
    }

    private double Finite(double? value) => value is { } number && double.IsFinite(number) ? number : 0;

    private Twip Down(double points) => new((int)Math.Floor(points * Twip.PerPoint));

    private Twip Smaller(Twip first, Twip second) => first.Value <= second.Value ? first : second;
}
