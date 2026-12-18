using PulseOffice.Foundation.Units;

namespace PulseOffice.Presentations.UI;

public interface IDeckCommentPlacement
{
    DocumentPoint Place(SlideSize size, DocumentPoint? pressed, SlideElement? selected);
}

public sealed class DeckCommentPlacement : IDeckCommentPlacement
{
    public static readonly Twip Margin = Twip.FromCentimeters(1);

    public DocumentPoint Place(SlideSize size, DocumentPoint? pressed, SlideElement? selected)
    {
        if (pressed is { } point && Inside(size, point)) return point;
        if (selected is not null)
            return Clamp(size, new DocumentPoint(new Twip(selected.Bounds.Right.Value), selected.Bounds.Top));
        return new DocumentPoint(Margin, Margin);
    }

    private static bool Inside(SlideSize size, DocumentPoint point) =>
        point.X.Value >= 0 && point.Y.Value >= 0 && point.X.Value <= size.Width.Value && point.Y.Value <= size.Height.Value;

    private static DocumentPoint Clamp(SlideSize size, DocumentPoint point) => new(
        new Twip(Math.Clamp(point.X.Value, 0, Math.Max(0, size.Width.Value - Margin.Value))),
        new Twip(Math.Clamp(point.Y.Value, 0, Math.Max(0, size.Height.Value - Margin.Value))));
}
