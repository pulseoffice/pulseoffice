using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Formats.Packaging;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Namespaces = PulseOffice.Formats.Packaging.OdfPackage.Namespaces;

namespace PulseOffice.Formats.Odf;

internal sealed class OdsPackagedObjects
{
    private readonly XNamespace _pulse = "urn:pulseoffice:media";
    private readonly XName _plugin = Namespaces.Draw + "plugin";
    private readonly XName _ole = Namespaces.Draw + "object-ole";
    private readonly AnchoredFrames _frames = new();
    private readonly OdfDrawUnits _units = new();
    private readonly OdfDrawRotation _rotation = new();
    private readonly MediaTypes _types = new();
    private readonly List<(string Path, string MediaType, byte[] Content)> _files = [];

    public IReadOnlyList<(string Path, string MediaType, byte[] Content)> Files => _files;

    public IReadOnlyDictionary<CellAddress, List<XElement>> BuildFrames(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        var frames = new Dictionary<CellAddress, List<XElement>>();
        foreach (var placed in sheet.Objects)
        {
            if (placed.Content is not PackagedObject packaged || packaged.IsLinked) continue;
            if (!frames.TryGetValue(placed.Anchor, out var list)) frames[placed.Anchor] = list = [];
            list.Add(Frame(placed, packaged));
        }
        return frames;
    }

    public IReadOnlyList<PlacedObject> Read(XElement table, OdfPackage package)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(package);

        var placed = new List<PlacedObject>();
        foreach (var (frame, anchor) in _frames.In(table))
        {
            var holder = frame.Element(_plugin) ?? frame.Element(_ole);
            if (holder is null || (string?)holder.Attribute(Namespaces.Xlink + "href") is not { Length: > 0 } href) continue;
            var path = href.TrimStart('.', '/');
            if (package.ReadBytes(path) is not { } data) continue;

            var media = holder.Name == _plugin;
            var fileName = (string?)frame.Attribute(_pulse + "file-name")
                ?? (media ? null : (string?)holder.Attribute(Namespaces.Draw + "name"))
                ?? path.Split('/').Last();
            var mediaType = _types.Resolve((string?)holder.Attribute(Namespaces.Draw + "mime-type"), fileName, data);
            var size = new DocumentSize(
                _units.Parse((string?)frame.Attribute(Namespaces.Svg + "width"), 1),
                _units.Parse((string?)frame.Attribute(Namespaces.Svg + "height"), 1));
            var position = _rotation.Read(frame, size.Width, size.Height);
            var id = (string?)frame.Attribute(Namespaces.Draw + "name") ?? $"object{placed.Count + 1}";

            placed.Add(new PlacedObject
            {
                Id = id,
                Content = new PackagedObject
                {
                    Id = id,
                    Packaged = media ? PackagedObjectKind.Media : PackagedObjectKind.File,
                    FileName = fileName,
                    MediaType = mediaType,
                    Data = data,
                    NaturalSize = size,
                    ShownAsIcon = (string?)holder.Attribute(_pulse + "shown-as-icon") == "true",
                },
                Anchor = anchor,
                OffsetX = position.X,
                OffsetY = position.Y,
                Size = size,
                ZOrder = _units.Order(frame) is var order and >= 0 ? order : placed.Count,
            });
        }
        return placed;
    }

    private XElement Frame(PlacedObject placed, PackagedObject packaged)
    {
        var media = packaged.Packaged == PackagedObjectKind.Media;
        var path = $"{(media ? "Media" : "Objects")}/{_files.Count + 1:0000}{Extension(packaged.FileName)}";
        _files.Add((path, packaged.MediaType, packaged.Data.ToArray()));

        var holder = new XElement(media ? _plugin : _ole,
            new XAttribute(Namespaces.Xlink + "href", path),
            new XAttribute(Namespaces.Xlink + "type", "simple"),
            new XAttribute(Namespaces.Xlink + "show", "embed"),
            new XAttribute(Namespaces.Xlink + "actuate", "onLoad"),
            new XAttribute(Namespaces.Draw + "mime-type", packaged.MediaType));
        if (!media) holder.Add(new XAttribute(Namespaces.Draw + "name", packaged.FileName));
        if (packaged.ShownAsIcon) holder.Add(new XAttribute(_pulse + "shown-as-icon", "true"));

        var frame = new XElement(Namespaces.Draw + "frame",
            new XAttribute(XNamespace.Xmlns + "pulsemedia", _pulse.NamespaceName),
            new XAttribute(Namespaces.Draw + "name", placed.Id),
            new XAttribute(Namespaces.Draw + "z-index", placed.ZOrder.ToString(CultureInfo.InvariantCulture)),
            new XAttribute(Namespaces.Svg + "width", _units.Length(placed.Size.Width)),
            new XAttribute(Namespaces.Svg + "height", _units.Length(placed.Size.Height)),
            new XAttribute(_pulse + "file-name", packaged.FileName),
            holder);
        _rotation.Place(frame, placed.OffsetX, placed.OffsetY, placed.Size.Width, placed.Size.Height, 0);
        return frame;
    }

    private static string Extension(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        return extension.Length is > 1 and <= 8 && extension.Skip(1).All(char.IsAsciiLetterOrDigit) ? extension.ToLowerInvariant() : "";
    }
}
