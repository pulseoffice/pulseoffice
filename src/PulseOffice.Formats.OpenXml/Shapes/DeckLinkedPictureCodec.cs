using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Assets;
using PulseOffice.Presentations;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

internal sealed class DeckLinkedPictureCodec : DeckDrawingCodec
{
    private const string OleUri = "http://schemas.openxmlformats.org/presentationml/2006/ole";
    private readonly OoxmlRangeLinkMapper _links = new();
    private readonly ExternalRelationshipIndex _externals = new();
    private readonly ExternalTargetUris _targets = new();

    public OpenXmlElement Wrap(ObjectElement element, P.Picture picture, uint id, SlidePart part)
    {
        var link = element.Content.RangeLink!;
        if (picture.NonVisualPictureProperties?.NonVisualDrawingProperties is not { } properties) return picture;
        if (Turned(element, picture) || _links.Target(link) is not { } target)
        {
            _links.Mark(properties, link);
            return picture;
        }

        properties.Id = 0U;
        var frameProperties = new P.NonVisualDrawingProperties { Id = id, Name = "Picture" };
        _links.Mark(frameProperties, link);
        var ole = new P.OleObject(new P.OleObjectLink { AutoUpdate = link.Refresh.IsAutomatic ? true : null }, picture)
        {
            Name = "Worksheet",
            ProgId = OoxmlRangeLinkMapper.ProgId,
            Id = part.AddExternalRelationship(OoxmlRangeLinkMapper.OleRelationship, _targets.Of(target)).Id,
            ImageWidth = (int)Math.Min(int.MaxValue, (long)element.Bounds.Width.Value * PulseOffice.Foundation.Units.Emu.PerTwip),
            ImageHeight = (int)Math.Min(int.MaxValue, (long)element.Bounds.Height.Value * PulseOffice.Foundation.Units.Emu.PerTwip),
        };
        return new P.GraphicFrame(
            new P.NonVisualGraphicFrameProperties(frameProperties, new P.NonVisualGraphicFrameDrawingProperties(), new P.ApplicationNonVisualDrawingProperties()),
            new P.Transform(Offset(element.Bounds), Extents(element.Bounds)),
            new D.Graphic(new D.GraphicData(ole) { Uri = OleUri }));
    }

    public ObjectElement? Read(P.GraphicFrame frame, SlidePart part, Func<P.Picture, ObjectElement?> pictures)
    {
        var objects = frame.Graphic?.GraphicData?.Descendants<P.OleObject>().Where(ole => ole.GetFirstChild<P.OleObjectLink>() is not null).ToList() ?? [];
        if (objects.Select(ole => ole.Descendants<P.Picture>().FirstOrDefault()).FirstOrDefault(found => found is not null) is not { } picture || pictures(picture) is not { } element) return null;
        var link = _links.Read(frame);
        foreach (var ole in objects)
        {
            if (link is not null || ole.ProgId?.Value?.StartsWith("Excel.", StringComparison.OrdinalIgnoreCase) != true || ole.Id?.Value is not { Length: > 0 } relationship) continue;
            if (_externals.Of(part, relationship) is { } external)
                link = _links.FromTarget(external.Uri.OriginalString, ole.GetFirstChild<P.OleObjectLink>()?.AutoUpdate?.Value == true);
        }
        return element with
        {
            Bounds = Bounds(frame.Transform?.Offset, frame.Transform?.Extents) is { IsEmpty: false } bounds ? bounds : element.Bounds,
            Content = element.Content with { RangeLink = link },
        };
    }

    public ObjectElement Marked(ObjectElement element, P.Picture picture) =>
        _links.Read(picture) is { } link ? element with { Content = element.Content with { RangeLink = link } } : element;

    private bool Turned(ObjectElement element, P.Picture picture) =>
        Math.Abs(element.RotationDegrees) > 1e-6
        || picture.ShapeProperties?.Transform2D is { } transform && ((transform.Rotation?.Value ?? 0) != 0 || transform.HorizontalFlip?.Value == true || transform.VerticalFlip?.Value == true);
}
