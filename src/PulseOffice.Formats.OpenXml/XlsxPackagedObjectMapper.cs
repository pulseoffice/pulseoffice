using System.Globalization;
using System.Xml.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Worksheet = PulseOffice.Sheets.Worksheet;

namespace PulseOffice.Formats.OpenXml;

public sealed record DrawnPackage(PlacedObject Placed, PackagedObject Package, int ShapeNumber);

public sealed class XlsxPackagedObjectMapper(ISheetPlacement placement)
{
    private const string OleType = "application/vnd.openxmlformats-officedocument.oleObject";

    private readonly XlsxCellAnchors _cellAnchors = new();
    private readonly XlsxVmlAnchor _vmlAnchors = new(new SheetPlacement());
    private readonly VmlStyle _styles = new();
    private readonly PulseOffice.Formats.OpenXml.Embedding.OoxmlOleIdentity _identity = new();
    private readonly Embedding.OoxmlOleReplacement _replacement = new();

    public XlsxPackagedObjectMapper() : this(new SheetPlacement()) { }

    public IReadOnlyList<DrawnPackage> Assign(Worksheet sheet, XlsxVmlShapes shapes)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(shapes);

        return sheet.Objects
            .Where(item => item.Content is PackagedObject { IsLinked: false })
            .OrderBy(item => item.ZOrder)
            .Select(item => new DrawnPackage(item, (PackagedObject)item.Content, shapes.NextNumber()))
            .ToList();
    }

    public IEnumerable<XElement> Shapes(VmlDrawingPart vml, Worksheet sheet, IReadOnlyList<DrawnPackage> drawn, XlsxVmlShapes shapes)
    {
        if (drawn.Count == 0) yield break;
        if (!sheet.Objects.Any(item => item.Content is SignatureLineObject))
            yield return new XElement(shapes.Vml + "shapetype",
                new XAttribute("id", "_x0000_t75"),
                new XAttribute("coordsize", "21600,21600"),
                new XAttribute(shapes.Office + "spt", "75"),
                new XAttribute(shapes.Office + "preferrelative", "t"),
                new XAttribute("filled", "f"),
                new XAttribute("stroked", "f"),
                new XElement(shapes.Vml + "imagedata", new XAttribute(shapes.Office + "relid", string.Empty)));

        foreach (var package in drawn)
        {
            var item = package.Placed;
            var image = vml.AddImagePart(ImagePartType.Png);
            Fill(image, _replacement.Picture(package.Package));
            var left = sheet.Layout.ColumnOffset(item.Anchor.Column) + item.OffsetX;
            var top = sheet.Layout.RowOffset(item.Anchor.Row) + item.OffsetY;
            var style = string.Create(CultureInfo.InvariantCulture,
                $"position:absolute;margin-left:{_styles.Points(left)};margin-top:{_styles.Points(top)};width:{_styles.Points(item.Size.Width)};height:{_styles.Points(item.Size.Height)};z-index:{Math.Max(0, item.ZOrder) + 1}");
            yield return new XElement(shapes.Vml + "shape",
                new XAttribute("id", shapes.Name(package.ShapeNumber)),
                new XAttribute("type", "#_x0000_t75"),
                new XAttribute("style", style),
                new XAttribute("alt", package.Package.FileName),
                new XElement(shapes.Vml + "imagedata", new XAttribute(shapes.Office + "relid", vml.GetIdOfPart(image)), new XAttribute(shapes.Office + "title", package.Package.FileName)),
                new XElement(shapes.Excel + "ClientData", new XAttribute("ObjectType", "Pict"),
                    new XElement(shapes.Excel + "SizeWithCells"),
                    new XElement(shapes.Excel + "Anchor", _vmlAnchors.Write(sheet.Layout, item)),
                    new XElement(shapes.Excel + "CF", "Pict")));
        }
    }

    public void Write(WorksheetPart part, Worksheet sheet, IReadOnlyList<DrawnPackage> drawn)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(sheet);
        if (drawn.Count == 0) return;

        var objects = new OleObjects();
        foreach (var package in drawn)
        {
            var written = _identity.Written(package.Package);
            OpenXmlPart data = written.PackageContentType is { } packageType
                ? part.AddEmbeddedPackagePart(packageType)
                : part.AddNewPart<EmbeddedObjectPart>(OleType, null);
            using (var stream = data.GetStream(FileMode.Create)) stream.Write(written.Data);
            var image = part.AddImagePart(ImagePartType.Png);
            Fill(image, _replacement.Picture(package.Package));
            objects.AppendChild(Choice(Object(part.GetIdOfPart(data), part.GetIdOfPart(image), sheet, package)));
        }

        part.Worksheet?.AppendChild(objects);
    }

    public void Read(WorksheetPart part, Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(sheet);
        if (part.Worksheet is not { } content) return;

        var anchors = new XlsxAnchorLayout(sheet.Layout);
        var used = new HashSet<string>(sheet.Objects.Select(item => item.Id), StringComparer.Ordinal);
        foreach (var ole in content.Descendants<OleObject>().Where(candidate => candidate.EmbeddedObjectProperties is not null).ToList())
        {
            if (ole.Id?.Value is not { } id || !part.TryGetPartById(id, out var data) || data is not (EmbeddedObjectPart or EmbeddedPackagePart)) continue;
            var properties = ole.EmbeddedObjectProperties!;
            if (properties.ObjectAnchor is not { } anchor) continue;

            var read = _identity.Read(ole.ProgId?.Value, Bytes(data), properties.AltText?.Value);
            var mediaType = read.MediaType;
            var replacement = properties.Id?.Value is { } pictureId && part.TryGetPartById(pictureId, out var picture)
                ? _replacement.Replacement(Bytes(picture))
                : null;
            var name = read.FileName is { Length: > 0 } alt ? alt : mediaType;
            var objectId = Unique(used, "ole" + (ole.ShapeId?.Value ?? 0).ToString(CultureInfo.InvariantCulture));
            var package = new PackagedObject
            {
                Id = objectId,
                FileName = name,
                MediaType = mediaType,
                Data = read.Data,
                Replacement = replacement,
                ShownAsIcon = ole.DataOrViewAspect?.Value == DataViewAspectValues.DataViewAspectIcon,
                Packaged = mediaType.StartsWith("video/", StringComparison.Ordinal) || mediaType.StartsWith("audio/", StringComparison.Ordinal)
                    ? PackagedObjectKind.Media
                    : PackagedObjectKind.File,
            };
            var box = anchors.Markers(anchor.FromMarker, anchor.ToMarker);
            var seed = new PlacedObject { Id = objectId, Anchor = new CellAddress(0, 0), Content = package };
            var placed = placement.Place(sheet.Layout, new CellAddress(0, 0), seed, box) with
            {
                Anchoring = anchor.SizeWithCells?.Value == true ? ObjectAnchoring.MoveAndSize
                    : anchor.MoveWithCells?.Value == false ? ObjectAnchoring.Fixed
                    : ObjectAnchoring.Move,
            };
            sheet.Objects.Add(placed with { Content = package with { NaturalSize = placed.Size } });
        }
    }

    private OleObject Object(string dataId, string imageId, Worksheet sheet, DrawnPackage package)
    {
        var item = package.Placed;
        var end = placement.End(sheet.Layout, item);
        return new OleObject(
            new EmbeddedObjectProperties(
                new ObjectAnchor(
                    _cellAnchors.Marker(new FromMarker(), item.Anchor, item.OffsetX, item.OffsetY),
                    _cellAnchors.Marker(new ToMarker(), end.Cell, end.X, end.Y))
                {
                    MoveWithCells = item.Anchoring != ObjectAnchoring.Fixed,
                    SizeWithCells = item.Anchoring == ObjectAnchoring.MoveAndSize ? true : null,
                })
            {
                DefaultSize = false,
                AutoPict = false,
                AltText = package.Package.FileName,
                Id = imageId,
            })
        {
            ProgId = _identity.Written(package.Package).ProgId,
            DataOrViewAspect = package.Package.HasReplacement && !package.Package.ShownAsIcon ? null : DataViewAspectValues.DataViewAspectIcon,
            ShapeId = (uint)package.ShapeNumber,
            Id = dataId,
        };
    }

    private AlternateContent Choice(OpenXmlElement content)
    {
        var alternate = new AlternateContent();
        alternate.AddNamespaceDeclaration("x14", "http://schemas.microsoft.com/office/spreadsheetml/2009/9/main");
        alternate.AppendChild(new AlternateContentChoice(content) { Requires = "x14" });
        return alternate;
    }

    private string Unique(HashSet<string> used, string id)
    {
        var candidate = id;
        for (var suffix = 2; !used.Add(candidate); suffix++) candidate = id + "_" + suffix.ToString(CultureInfo.InvariantCulture);
        return candidate;
    }

    private void Fill(ImagePart part, byte[] bytes)
    {
        using var stream = part.GetStream(FileMode.Create);
        stream.Write(bytes, 0, bytes.Length);
    }

    private byte[] Bytes(OpenXmlPart part)
    {
        using var stream = part.GetStream();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }
}
