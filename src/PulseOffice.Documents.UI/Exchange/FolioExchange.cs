using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Assets;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Exchange;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Exchange;

public sealed record FolioNative(DocumentFragment Fragment);

public sealed class FolioExchange(
    IActiveFolioContext context,
    IFolioRichTransfer richText,
    IObjectFragments fragments,
    IFolioImages images,
    IFolioCaretRoom room,
    ICellGridConversions grids,
    IEmbeddedObjectPicture pictures,
    PulseOffice.UI.Embedding.ISheetObjectFactory sheets,
    IPortableObjects portable,
    IFolioCellText cellText,
    IExchangePictures taken,
    IFolioRangeTables linkedTables,
    IRangePictures rangePictures,
    IRangeDigests digests,
    IImageExtents extents) : IExchangeParticipant
{
    public ModuleKind Module => ModuleKind.Documents;

    public bool CanCapture => context.Target?.Editor is not null;

    public bool CanReceive => context.Target?.Editor is { } editor && !editor.ReadOnly();

    public ExchangePackage? Capture(string id, bool cut)
    {
        if (context.Target?.Editor is not { } editor) return null;
        if (!editor.HasSelection && editor.LayoutTexts is { Count: > 0 } layoutTexts)
            return cut ? null : new ExchangePackage
            {
                Id = id,
                Origin = Module,
                Representations = [new ExchangeRepresentation(ExchangeFlavor.Text, System.Text.Encoding.UTF8.GetBytes(string.Join('\n', layoutTexts.Select(text => text.Text))))],
            };
        var text = editor.SelectedText();
        var selected = editor.SelectedObjectId is { } objectId ? editor.Document.Objects.Find(objectId) : null;
        var fragment = cut ? editor.Cut() : editor.Copy();
        if (fragment is null) return null;

        var covered = selected is null && string.IsNullOrWhiteSpace(text) ? Inline(fragment) : [];
        var embedded = selected is null ? null : portable.Portable(selected.Content);
        var picture = embedded is null ? null : pictures.Png(embedded, selected!.Size, editor.Services.Cultures.For(editor.Document.Language));
        var representations = embedded is RasterImageObject { MediaType: "image/png" } && picture is not null
            ? [new ExchangeRepresentation(ExchangeFlavor.Png, picture)]
            : picture is null ? richText.Export(fragment, text) : [.. richText.Export(fragment, text), new ExchangeRepresentation(ExchangeFlavor.Png, picture)];
        return new ExchangePackage
        {
            Id = id,
            Origin = Module,
            Content = embedded is not null ? new ObjectsContent([new ExchangedObject(embedded, selected!.Size)])
                : covered.Count > 0 ? new ObjectsContent(covered) : null,
            Native = new FolioNative(fragment),
            Representations = representations,
        };
    }

    public IReadOnlyList<ExchangePasteMode> Modes(ExchangePackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        var modes = new List<ExchangePasteMode>();
        if (Native(package) is not null) modes.Add(ExchangePasteMode.Native);
        else if (package.Content is ObjectsContent) modes.Add(ExchangePasteMode.Objects);
        if (package.Content is CellRangeContent)
        {
            modes.Add(ExchangePasteMode.Table);
            if (package.Content is CellRangeContent { Source: not null })
            {
                modes.Add(ExchangePasteMode.LinkedTable);
                if (package.Find(ExchangeFlavor.Svg) is not null || package.Find(ExchangeFlavor.Png) is not null) modes.Add(ExchangePasteMode.LinkedPicture);
            }
            if (package.Find(ExchangeFlavor.OpenDocument, ExchangeMediaTypes.Spreadsheet) is not null) modes.Add(ExchangePasteMode.SheetObject);
        }
        if (package.Content is CellRangeContent cells ? cellText.HasText(cells) : package.Origin != Module && Formatted(package).Representations.Count > 0)
        {
            modes.Add(ExchangePasteMode.FormattedText);
            if (package.Content is not CellRangeContent)
                modes.AddRange(FormattedFlavors.Where(flavor => package.Representations.Any(flavor.Holds)).Select(flavor => flavor.Mode));
        }
        if (package.TextOf(ExchangeFlavor.Text) is { Length: > 0 } || package.Origin != Module && package.Content is null && Formatted(package).Representations.Count > 0)
            modes.Add(ExchangePasteMode.UnformattedText);
        if (package.Find(ExchangeFlavor.Png) is not null) modes.Add(ExchangePasteMode.Image);
        return modes;
    }

    public bool Receive(ExchangePackage package, ExchangePasteMode mode)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (context.Target?.Editor is not { } editor || editor.ReadOnly()) return false;
        return mode switch
        {
            ExchangePasteMode.Native => Native(package) is { } native && editor.Paste(native),
            ExchangePasteMode.Objects when package.Content is ObjectsContent { IsArranged: true } arranged =>
                editor.Paste(fragments.Arrange(editor.Document, editor.Caret.ParagraphId, [.. arranged.Objects.Select(item => (item.Object, item.Size, arranged.OffsetOf(item)))])),
            ExchangePasteMode.Objects when package.Content is ObjectsContent content =>
                editor.Paste(fragments.Wrap(editor.Document, editor.Caret.ParagraphId, [.. content.Objects.Select(item => (item.Object, item.Size))])),
            ExchangePasteMode.Table when package.Content is CellRangeContent grid =>
                richText.ImportHtml(grids.Html(grid)) is { } table && editor.Paste(table),
            ExchangePasteMode.LinkedTable when package.Content is CellRangeContent { Source: { } link } grid =>
                linkedTables.Table(grid, link with { Digest = digests.Of(grid) }) is { } linked && editor.Paste(linked),
            ExchangePasteMode.LinkedPicture when package.Content is CellRangeContent { Source: { } link } => LinkedPicture(editor, package, link),
            ExchangePasteMode.SheetObject when package.Content is CellRangeContent grid && package.Find(ExchangeFlavor.OpenDocument, ExchangeMediaTypes.Spreadsheet) is { } ods =>
                editor.Paste(fragments.Wrap(editor.Document, editor.Caret.ParagraphId, [(sheets.Create(editor.Document.NextId("sheet"), grid, ods), default)])),
            ExchangePasteMode.FormattedText when package.Content is CellRangeContent grid => editor.Paste(cellText.Fragment(grid)),
            ExchangePasteMode.FormattedText => richText.Import(Formatted(package)) is { } formatted && editor.Paste(formatted),
            _ when FormattedFlavors.FirstOrDefault(flavor => flavor.Mode == mode) is { } flavor =>
                richText.Import(package with { Representations = [.. package.Representations.Where(flavor.Holds)] }) is { } only && editor.Paste(only),
            ExchangePasteMode.UnformattedText when package.TextOf(ExchangeFlavor.Text) is { Length: > 0 } text => editor.PasteText(text),
            ExchangePasteMode.UnformattedText when richText.PlainText(Formatted(package)) is { Length: > 0 } text => editor.PasteText(text),
            ExchangePasteMode.Image when taken.Take(package) is { } picture => images.Paste(editor, picture.Data.ToArray(), picture.Size),
            _ => false,
        };
    }

    private bool LinkedPicture(FolioEditor editor, ExchangePackage package, SheetRangeLink link) =>
        rangePictures.Take(package) is { } picture
        && rangePictures.Create(editor.Document.NextId("img"), picture, link with { Digest = digests.Of(picture) }) is { } linked
        && editor.Paste(fragments.Wrap([(linked, extents.Natural(1, 1, room.Within(editor, _bounds), linked.NaturalSize))]));

    private readonly ImageBounds _bounds = new(new DocumentSize(Twip.FromCentimeters(16), Twip.FromCentimeters(24)), Twip.FromPoints(1));

    private List<ExchangedObject> Inline(DocumentFragment fragment) =>
        [.. fragment.Objects.Where(item => item.Anchor is AsCharacterAnchor)
            .Select(item => (Portable: portable.Portable(item.Content), item.Size))
            .Where(pair => pair.Portable is not null)
            .Select(pair => new ExchangedObject(pair.Portable!, pair.Size))];

    private sealed record FormattedFlavor(ExchangePasteMode Mode, Func<ExchangeRepresentation, bool> Holds);

    private static readonly FormattedFlavor[] FormattedFlavors =
    [
        new(ExchangePasteMode.OpenDocumentText, item => item.Flavor == ExchangeFlavor.OpenDocument && item.MediaType == ExchangeMediaTypes.Text),
        new(ExchangePasteMode.WordText, item => item.Flavor == ExchangeFlavor.OpenXml && item.MediaType == ExchangeMediaTypes.WordDocument),
        new(ExchangePasteMode.RichText, item => item.Flavor == ExchangeFlavor.Rtf),
        new(ExchangePasteMode.Html, item => item.Flavor == ExchangeFlavor.Html),
    ];

    private ExchangePackage Formatted(ExchangePackage package) => package with
    {
        Representations = [.. package.Representations.Where(item => item.Flavor is ExchangeFlavor.Html or ExchangeFlavor.Rtf
            || item.Flavor == ExchangeFlavor.OpenDocument && item.MediaType == ExchangeMediaTypes.Text
            || item.Flavor == ExchangeFlavor.OpenXml && item.MediaType == ExchangeMediaTypes.WordDocument)],
    };

    private DocumentFragment? Native(ExchangePackage package) =>
        package.NativeFrom<FolioNative>(Module)?.Fragment
        ?? (package.Origin == Module && package.Find(ExchangeFlavor.OpenDocument, ExchangeMediaTypes.Text) is not null ? richText.Import(package) : null);
}
