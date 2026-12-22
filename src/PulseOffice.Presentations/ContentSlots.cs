using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public sealed record ContentSlot(DocumentRect Bounds, TextElement? Placeholder);

public interface IContentSlots
{
    ContentSlot For(Slide slide, DocumentSize page, DocumentSize size);

    DocumentRect FreeArea(Slide slide, DocumentSize page, DocumentSize size);
}

public sealed class ContentSlots(IFreeAreaPlacement placement) : IContentSlots
{
    private static readonly double[] Shrinking = [1, 0.75, 0.5, 0.35];

    public ContentSlot For(Slide slide, DocumentSize page, DocumentSize size)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return EmptyContentPlaceholder(slide) is { } placeholder
            ? new ContentSlot(placeholder.Bounds, placeholder)
            : new ContentSlot(FreeArea(slide, page, size), null);
    }

    public DocumentRect FreeArea(Slide slide, DocumentSize page, DocumentSize size)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var occupied = slide.Elements.Select(element => element.Bounds).Where(rect => !rect.IsEmpty).ToList();
        var fitted = Fit(page, size);
        foreach (var factor in Shrinking)
        {
            var extent = new DocumentSize(new Twip((int)(fitted.Width.Value * factor)), new Twip((int)(fitted.Height.Value * factor)));
            var spot = placement.Place(page, extent, occupied);
            if (occupied.All(rect => !rect.IntersectsWith(spot))) return spot;
        }
        return placement.Place(page, fitted, occupied);
    }

    private static TextElement? EmptyContentPlaceholder(Slide slide) =>
        slide.InZOrder().OfType<TextElement>().FirstOrDefault(text => text.Text.Role is PlaceholderRole.Body or PlaceholderRole.Text && text.Text.IsEmpty);

    private static DocumentSize Fit(DocumentSize page, DocumentSize size) =>
        new(new Twip(Math.Min(size.Width.Value, page.Width.Value)), new Twip(Math.Min(size.Height.Value, page.Height.Value)));
}
