using PulseOffice.Document.Commands;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;

namespace PulseOffice.Documents.UI.Editing;

public interface IInlineObjectStops
{
    IReadOnlyList<string> At(TextDocument document, DocumentPosition position);

    bool? Step(TextDocument document, DocumentPosition caret, bool before, CaretMotion motion);

    bool Lands(TextDocument document, DocumentPosition from, DocumentPosition target, CaretMotion motion);

    double Width(TextDocument document, DocumentPosition position);

    void Follow(TextDocument document, UndoStack history, DocumentPosition from, DocumentPosition to);
}

public sealed class InlineObjectStops(IStoryCatalog stories, IDocumentEditor editor) : IInlineObjectStops
{
    public IReadOnlyList<string> At(TextDocument document, DocumentPosition position)
    {
        ArgumentNullException.ThrowIfNull(document);
        return [.. stories.Find(document, position.ParagraphId).Paragraph.Marks.OfType<ObjectMark>()
            .Where(mark => mark.Offset == position.Offset && document.Objects.Find(mark.ObjectId)?.Anchor is AsCharacterAnchor)
            .Select(mark => mark.ObjectId)];
    }

    public bool? Step(TextDocument document, DocumentPosition caret, bool before, CaretMotion motion) => motion switch
    {
        CaretMotion.Left when !before && At(document, caret).Count > 0 => true,
        CaretMotion.Right when before => false,
        _ => null,
    };

    public bool Lands(TextDocument document, DocumentPosition from, DocumentPosition target, CaretMotion motion) =>
        from != target
        && (motion == CaretMotion.Right || motion == CaretMotion.LineStart && target.Offset == 0)
        && At(document, target).Count > 0;

    public double Width(TextDocument document, DocumentPosition position) =>
        At(document, position).Sum(id => document.Objects.Find(id)?.Size.Width.ToPoints() ?? 0);

    public void Follow(TextDocument document, UndoStack history, DocumentPosition from, DocumentPosition to)
    {
        ArgumentNullException.ThrowIfNull(history);
        if (from == to) return;
        foreach (var id in At(document, from)) editor.ChangeObject(document, history, id, _ => { }, to);
    }
}
