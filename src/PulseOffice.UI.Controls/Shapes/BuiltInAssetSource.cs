using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Localization;
using PulseOffice.UI.Icons;

namespace PulseOffice.UI.Controls.Shapes;

public sealed class BuiltInAssetSource : IAssetSource
{
    public const string IconsPackId = "pulseoffice-icons";
    public const string ShapesPackId = "pulseoffice-shapes";

    private readonly IIconCatalog _icons;
    private readonly IShapeGeometry _geometry;
    private readonly IShapePathWriter _writer;
    private readonly IShapePresets _presets;
    private readonly ITextCatalog _texts;

    private readonly (string Icon, string Name)[] _drawings =
    [
        ("ui.folder", "folder"), ("ui.file", "file"), ("ui.cloud", "cloud"), ("ui.server", "server"),
        ("link.kind.mail", "mail"), ("link.kind.web", "globe"), ("ui.notice.history", "bell"),
        ("ui.notice.info", "info"), ("ui.notice.success", "success"), ("ui.notice.warning", "warning"), ("ui.notice.error", "error"),
        ("ui.search", "magnifier"), ("ui.delete", "bin"), ("ledger.number.date", "calendar"), ("ledger.number.time", "clock"),
        ("ui.keyboard", "keyboard"), ("ui.check", "check"),
    ];

    public BuiltInAssetSource(
        IIconCatalog icons, IShapeGeometry geometry, IShapePathWriter writer, IShapePresets presets, ITextCatalog texts)
    {
        _texts = texts;
        _icons = icons;
        _geometry = geometry;
        _writer = writer;
        _presets = presets;
    }

    public IReadOnlyCollection<AssetPack> Packs =>
    [
        new()
        {
            Id = IconsPackId,
            DisplayName = _texts["asset.pack.icons"],
            Kind = AssetPackKind.Icons,
            License = AssetLicense.Apache2,
            IsMonochrome = true,
            IsBundled = true,
            ItemCount = _drawings.Length,
        },
        new()
        {
            Id = ShapesPackId,
            DisplayName = _texts["asset.pack.shapes"],
            Kind = AssetPackKind.Shapes,
            License = AssetLicense.Apache2,
            IsMonochrome = true,
            IsBundled = true,
            ItemCount = Enum.GetValues<ShapeKind>().Length,
        },
    ];

    public IReadOnlyList<VectorAsset> Items(string packId) => packId switch
    {
        IconsPackId => IconItems(),
        ShapesPackId => ShapeItems(),
        _ => [],
    };

    private IReadOnlyList<VectorAsset> IconItems()
    {
        var items = new List<VectorAsset>();

        foreach (var (icon, name) in _drawings)
        {
            if (_icons.Find(icon) is not { } geometry) continue;

            items.Add(Asset(IconsPackId, name, _texts[$"asset.icon.{name}"], Document(geometry.Path, geometry.Filled)));
        }

        return items;
    }

    private IReadOnlyList<VectorAsset> ShapeItems()
    {
        var items = new List<VectorAsset>();

        foreach (var kind in Enum.GetValues<ShapeKind>())
        {
            var path = _writer.Write(
                _geometry.Outline(kind).Scaled(IconGeometry.Grid, IconGeometry.Grid));

            items.Add(Asset(ShapesPackId, _presets.OdfName(kind), _texts[ShapePickerModel.KeyOf(kind)], Document(path, filled: kind is not ShapeKind.Line)));
        }

        return items;
    }

    private static VectorAsset Asset(string packId, string itemId, string name, string svg) => new()
    {
        Id = $"{packId}/{itemId}",
        Name = name,
        SourceKind = VectorSourceKind.InlineSvg,
        SvgContent = svg,
        PackId = packId,
        ItemId = itemId,
        IsRecolorable = true,
        Keywords = [.. itemId.Split(['.', '-'], StringSplitOptions.RemoveEmptyEntries)],
    };

    private static string Document(string path, bool filled)
    {
        var size = IconGeometry.Grid.ToString(System.Globalization.CultureInfo.InvariantCulture);

        var paint = filled
            ? """fill="currentColor" stroke="none" """
            : """fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" """;

        return $"""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {size} {size}"><path d="{path}" {paint}/></svg>""";
    }
}
