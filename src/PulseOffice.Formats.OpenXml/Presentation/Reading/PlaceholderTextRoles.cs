using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

internal sealed class PlaceholderTextRoles(ShapeClassifier shapes, PlaceholderInheritance inheritance)
{
    public PlaceholderRole InLayout(P.Shape shape, SlideMasterPart? master, SlideLayout kind) =>
        shapes.Slot(shape) is { Kind: "body" } && kind != SlideLayout.CenteredText && inheritance.ForLayout(shape, master).Style.At(0).Bullet == false
            ? PlaceholderRole.Text
            : shapes.Role(shape);

    public PlaceholderRole OnSlide(P.Shape shape, SlidePart slide, SlideLayout kind) =>
        shapes.Role(shape) == PlaceholderRole.Body && inheritance.InLayout(shape, slide) is { } source
            && InLayout(source, slide.SlideLayoutPart?.SlideMasterPart, kind) == PlaceholderRole.Text
            ? PlaceholderRole.Text
            : shapes.Role(shape);
}
