using PulseOffice.Document.Embedding;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Exchange;

namespace PulseOffice.Presentations.UI.Exchange;

public sealed record DeckSlidesNative(Presentation Source, IReadOnlyList<Slide> Slides);

public sealed record DeckNative(IReadOnlyList<SlideElement> Elements)
{
    public IReadOnlyList<SlideGroup> Groups { get; init; } = [];

    public ElementBehaviourSet? Behaviours { get; init; }
}

public sealed class DeckExchange(
    IActiveDeckContext context,
    IDeckSelectionPicture pictures,
    IDeckTextInsertion insertion,
    IDeckRichTextTransfer richText,
    ICellGridConversions grids,
    IDeckSelectionPackages packages,
    PulseOffice.UI.Embedding.ISheetObjectFactory sheets,
    IDeckPortableTextBox textBoxes,
    PulseOffice.Shell.IHtmlTableGrids htmlTables,
    PulseOffice.Shell.IExchangeTextReader textPieces,
    IContentSlots slots,
    ISlideGroupEditing groupEditing,
    ISlideGroupDecomposition decomposition,
    IDeckGrouping grouping,
    ISlideGroupUnits units,
    IDeckSlideClipboard slideClipboard,
    IDeckImagePlacement images,
    IExchangePictures taken,
    PulseOffice.UI.Controls.Objects.IRangePictures rangePictures,
    IRangeDigests digests,
    PulseOffice.Drawing.Assets.IImageExtents extents,
    PulseOffice.Data.UI.ITableWordFit wordFit,
    ITableScaling scaling) : IExchangeParticipant
{
    private const int PasteOffset = 200;
    private const double FreeFontSize = 18;
    private const string PasteLabel = "deck.action.paste";

    public ModuleKind Module => ModuleKind.Presentations;

    public bool CanCapture => context.Target is { } target && target.CurrentSlide() is not null && (target.SelectedMany().Count > 0 || target.CopiesSlides());

    public bool CanReceive => context.Target is { } target && target.CurrentSlide() is not null && !target.Actions.IsReadOnly;

    public ExchangePackage? Capture(string id, bool cut)
    {
        if (context.Target is not { } target || target.CurrentSlide() is not { } slide) return null;
        if (target.CopiesSlides()) return slideClipboard.Capture(id, target, cut);
        var selection = target.SelectedMany();
        if (selection.Count == 0) return null;

        var groups = groupEditing.Within(slide.Groups, [.. selection.Select(element => element.Id)]);
        var objects = Portables(slide, selection, groups, target.Deck.ThemeOf(slide));
        var text = string.Join("\n", selection.Select(Text).Where(part => part.Length > 0));
        var (html, rtf) = richText.Export([.. selection.OfType<TextElement>().SelectMany(element => element.Text.Paragraphs)]);
        if (html is not { Length: > 0 } && selection is [ObjectElement { Content: DataTableObject table }])
            html = grids.Html(grids.Grid(table, System.Globalization.CultureInfo.CurrentCulture));
        var representations = new List<ExchangeRepresentation>();
        if (text.Length > 0) representations.Add(ExchangeRepresentation.OfText(ExchangeFlavor.Text, text));
        if (html is { Length: > 0 }) representations.Add(ExchangeRepresentation.OfText(ExchangeFlavor.Html, html));
        if (rtf is { Length: > 0 }) representations.Add(ExchangeRepresentation.OfText(ExchangeFlavor.Rtf, rtf));
        if (pictures.Render(target.Deck, slide, selection) is { Length: > 0 } png) representations.Add(new ExchangeRepresentation(ExchangeFlavor.Png, png));
        var behaviours = target.Actions.BehavioursOf(slide, selection);
        representations.AddRange(packages.Packages(target.Deck, slide, selection, behaviours));

        var package = new ExchangePackage
        {
            Id = id,
            Origin = Module,
            Content = objects.Count > 0 ? new ObjectsContent(objects) : null,
            Native = new DeckNative([.. selection]) { Groups = groups, Behaviours = behaviours },
            Representations = representations,
        };
        if (cut && !target.Actions.IsReadOnly)
        {
            target.Actions.DeleteElements(slide, selection, "deck.action.cut");
            target.Select([]);
        }
        return package;
    }

    public IReadOnlyList<ExchangePasteMode> Modes(ExchangePackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        var modes = new List<ExchangePasteMode>();
        if (package.NativeFrom<DeckSlidesNative>(Module) is { } slides) return slideClipboard.Modes(context.Target, slides);
        if (package.NativeFrom<DeckNative>(Module) is not null) modes.Add(ExchangePasteMode.Native);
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
        else if (htmlTables.Grid(package) is not null)
        {
            if (Mixed(package) is not null)
            {
                modes.Add(ExchangePasteMode.FormattedText);
                modes.Add(ExchangePasteMode.Table);
            }
            else modes.Add(ExchangePasteMode.Table);
        }
        if (!modes.Contains(ExchangePasteMode.FormattedText) && Paragraphs(package) is not null) modes.Add(ExchangePasteMode.FormattedText);
        if (package.TextOf(ExchangeFlavor.Text) is { Length: > 0 }) modes.Add(ExchangePasteMode.UnformattedText);
        if (package.Find(ExchangeFlavor.Png) is not null) modes.Add(ExchangePasteMode.Image);
        return modes;
    }

    public bool Receive(ExchangePackage package, ExchangePasteMode mode)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (context.Target is not { } target || target.CurrentSlide() is not { } slide || target.Actions.IsReadOnly) return false;
        var aim = target.TakeDropAim();
        switch (mode)
        {
            case ExchangePasteMode.Native or ExchangePasteMode.KeepSourceFormatting when package.NativeFrom<DeckSlidesNative>(Module) is { } copied:
                return slideClipboard.Receive(target, copied, mode);
            case ExchangePasteMode.Native when package.NativeFrom<DeckNative>(Module) is { } native:
                return aim is { } point && Shift(native.Elements, point) is var (dx, dy)
                    ? Place(target, slide, native.Elements, dx, dy, native.Groups, native.Behaviours)
                    : Place(target, slide, native.Elements, PasteOffset, PasteOffset, native.Groups, native.Behaviours);
            case ExchangePasteMode.Objects when package.Content is ObjectsContent { Objects: [var single] } content && aim is null
                && single.Object is not Drawing.Shapes.ShapeGroupObject
                && slots.For(slide, new DocumentSize(target.Deck.Size.Width, target.Deck.Size.Height), single.Size.IsEmpty ? single.Object.NaturalSize : single.Size).Placeholder is { } placeholder:
                var taking = new ObjectElement { Id = single.Object.Id, Content = single.Object, Bounds = placeholder.Bounds, ZOrder = placeholder.ZOrder };
                target.Actions.ReplaceElementsWith(slide, [placeholder.Id], taking, PasteLabel);
                target.Select([taking]);
                return true;
            case ExchangePasteMode.Objects when package.Content is ObjectsContent content:
                return PlaceForeign(target, slide, Elements(target.Deck, slide, content.Objects, aim));
            case ExchangePasteMode.Table when (package.Content as CellRangeContent ?? htmlTables.Grid(package)) is { } grid:
                var table = wordFit.Widen(grids.Table(grid, target.Deck.NextId()), System.Globalization.CultureInfo.CurrentCulture);
                return PlaceTable(target, slide, table, aim);
            case ExchangePasteMode.LinkedTable when package.Content is CellRangeContent { Source: { } link } linkedGrid:
                var linked = wordFit.Widen(grids.Table(linkedGrid, target.Deck.NextId()), System.Globalization.CultureInfo.CurrentCulture) with { RangeLink = link with { Digest = digests.Of(linkedGrid) } };
                return PlaceTable(target, slide, linked, aim);
            case ExchangePasteMode.LinkedPicture when package.Content is CellRangeContent { Source: { } origin }:
                if (rangePictures.Take(package) is not { } drawn
                    || rangePictures.Create(target.Deck.NextId(), drawn, origin with { Digest = digests.Of(drawn) }) is not { } shown) return false;
                var fitted = extents.Natural(1, 1, new PulseOffice.Drawing.Assets.ImageBounds(new DocumentSize(target.Deck.Size.Width, target.Deck.Size.Height), Twip.FromPoints(1)), shown.NaturalSize);
                return Place(target, slide, Elements(target.Deck, slide, [new ExchangedObject(shown, fitted)], aim), 0, 0, []);
            case ExchangePasteMode.SheetObject when package.Content is CellRangeContent grid && package.Find(ExchangeFlavor.OpenDocument, ExchangeMediaTypes.Spreadsheet) is { } ods:
                var sheet = sheets.Create(target.Deck.NextId(), grid, ods);
                return Place(target, slide, Elements(target.Deck, slide, [new ExchangedObject(sheet, sheet.NaturalSize)], aim), 0, 0, []);
            case ExchangePasteMode.FormattedText when Mixed(package) is { } mixed:
                return PlaceMixed(target, slide, mixed);
            case ExchangePasteMode.FormattedText when Paragraphs(package) is { } paragraphs:
                insertion.Insert(target, paragraphs, FreeFontSize, PasteLabel);
                return true;
            case ExchangePasteMode.UnformattedText when package.TextOf(ExchangeFlavor.Text) is { Length: > 0 } text:
                var lines = text.ReplaceLineEndings("\n").Split('\n');
                if (lines.Length > 1 && target.TypeAtCaret(string.Join("\n", lines))) return true;
                if (lines.Length > 1 && !target.IsTyping() && target.Selected() is TextElement { } destination)
                {
                    target.Actions.EditText(slide, destination.Id, destination.Text.WithPlainText(destination.Text.PlainText + string.Join("\n", lines)), PasteLabel);
                    return true;
                }
                if (lines.Length == 1) insertion.Insert(target, new TextRun(lines[0]), FreeFontSize, PasteLabel);
                else insertion.Insert(target, [.. lines.Select(line => new TextParagraph(line))], FreeFontSize, PasteLabel);
                return true;
            case ExchangePasteMode.Image when taken.Take(package) is { } picture:
                if (images.Element(target.Deck, slide, picture.Data.ToArray(), "image.png", null, picture.Size) is not { } image) return false;
                if (aim is { } spot)
                    image = image with { Bounds = Centered(new DocumentSize(target.Deck.Size.Width, target.Deck.Size.Height), new DocumentSize(image.Bounds.Width, image.Bounds.Height), spot) };
                target.Actions.InsertObject(slide, image);
                target.Select([image]);
                return true;
            default:
                return false;
        }
    }

    private PulseOffice.Shell.ExchangeTextPieces? Mixed(ExchangePackage package) =>
        htmlTables.Grid(package) is not null && textPieces.Read(package) is { HasTable: true, IsOnlyTable: false } read ? read : null;

    private bool PlaceMixed(DeckTarget target, Slide slide, PulseOffice.Shell.ExchangeTextPieces mixed)
    {
        var margin = Twip.FromCentimeters(1).Value;
        var width = Math.Max(1, target.Deck.Size.Width.Value - 2 * margin);
        var top = margin;
        var elements = new List<SlideElement>();
        foreach (var piece in mixed.Pieces)
        {
            if (piece.Table is { } grid)
            {
                var table = wordFit.Widen(grids.Table(grid, target.Deck.NextId()), System.Globalization.CultureInfo.CurrentCulture);
                var natural = table.NaturalSize;
                var scale = natural.Width.Value > width ? (double)width / natural.Width.Value : 1;
                var fitted = scale < 1 ? scaling.Scaled(table, scale) : table;
                var height = (int)Math.Round(natural.Height.Value * scale);
                elements.Add(new ObjectElement { Id = fitted.Id, Content = fitted, Bounds = new DocumentRect(new Twip(margin), new Twip(top), new Twip((int)Math.Round(natural.Width.Value * scale)), new Twip(height)) });
                top += height + PasteOffset;
                continue;
            }
            var boxHeight = Twip.FromCentimeters(1.0 + 0.8 * piece.Paragraphs.Count).Value;
            elements.Add(new TextElement
            {
                Id = Guid.NewGuid().ToString("N"),
                Bounds = new DocumentRect(new Twip(margin), new Twip(top), new Twip(width), new Twip(boxHeight)),
                Text = new RichText(PlaceholderRole.Free, [.. piece.Paragraphs.Select(paragraph => paragraph with { FontSize = FreeFontSize })]),
            });
            top += boxHeight + PasteOffset;
        }
        return Place(target, slide, elements, 0, 0, []);
    }

    private IReadOnlyList<TextParagraph>? Paragraphs(ExchangePackage package) =>
        package.Content is ObjectsContent ? null : richText.Import(package.TextOf(ExchangeFlavor.Rtf), package.TextOf(ExchangeFlavor.Html));

    private static (int Dx, int Dy) Shift(IReadOnlyList<SlideElement> elements, DocumentPoint aim)
    {
        if (elements.Count == 0) return (0, 0);
        var left = elements.Min(element => element.Bounds.Left.Value);
        var top = elements.Min(element => element.Bounds.Top.Value);
        var right = elements.Max(element => element.Bounds.Right.Value);
        var bottom = elements.Max(element => element.Bounds.Bottom.Value);
        return (aim.X.Value - (left + right) / 2, aim.Y.Value - (top + bottom) / 2);
    }

    private static DocumentRect Centered(DocumentSize slide, DocumentSize extent, DocumentPoint aim) =>
        new(new Twip(Math.Clamp(aim.X.Value - extent.Width.Value / 2, 0, Math.Max(0, slide.Width.Value - extent.Width.Value))),
            new Twip(Math.Clamp(aim.Y.Value - extent.Height.Value / 2, 0, Math.Max(0, slide.Height.Value - extent.Height.Value))),
            extent.Width, extent.Height);

    private bool PlaceTable(DeckTarget target, Slide slide, DataTableObject table, DocumentPoint? aim)
    {
        var size = new DocumentSize(target.Deck.Size.Width, target.Deck.Size.Height);
        if (aim is not null || slots.For(slide, size, table.NaturalSize).Placeholder is not { } placeholder)
            return Place(target, slide, Elements(target.Deck, slide, [new ExchangedObject(table, table.NaturalSize)], aim), 0, 0, []);
        var box = placeholder.Bounds;
        var natural = TableMetrics.TotalHeight(table) * 20;
        var room = Math.Max(1, size.Height.Value - box.Top.Value);
        var fitted = natural > room ? scaling.Scaled(table, room / natural) : table;
        var taking = new ObjectElement
        {
            Id = fitted.Id,
            Content = fitted,
            Bounds = new DocumentRect(box.Left, box.Top, box.Width, new Twip((int)Math.Round(TableMetrics.TotalHeight(fitted) * 20))),
            ZOrder = placeholder.ZOrder,
        };
        target.Actions.ReplaceElementsWith(slide, [placeholder.Id], taking, PasteLabel);
        target.Select([taking]);
        return true;
    }

    private List<SlideElement> Elements(Presentation deck, Slide slide, IReadOnlyList<ExchangedObject> objects, DocumentPoint? aim = null)
    {
        var arrangement = new ObjectsContent(objects);
        if (arrangement.IsArranged) return Arranged(deck, slide, arrangement, aim);
        var size = deck.Size;
        DocumentRect? first = null;
        var scale = 1.0;
        return [.. objects.Select((item, index) =>
        {
            var extent = item.Size.IsEmpty ? item.Object.NaturalSize : item.Size;
            var width = Math.Min(extent.Width.Value, size.Width.Value);
            var height = Math.Min(extent.Height.Value, size.Height.Value);
            if (first is null)
            {
                first = aim is { } point
                    ? Centered(new DocumentSize(size.Width, size.Height), new DocumentSize(new Twip(width), new Twip(height)), point)
                    : slots.FreeArea(slide, new DocumentSize(size.Width, size.Height), new DocumentSize(new Twip(width), new Twip(height)));
                scale = width > 0 ? Math.Min(1, (double)first.Value.Width.Value / width) : 1;
            }
            var shift = PasteOffset * index;
            return (SlideElement)new ObjectElement
            {
                Id = item.Object.Id,
                Content = scale < 1 && item.Object is DataTableObject table ? scaling.Scaled(table, scale) : item.Object,
                Bounds = new DocumentRect(new Twip(first.Value.Left.Value + shift), new Twip(first.Value.Top.Value + shift), new Twip((int)(width * scale)), new Twip((int)(height * scale))),
            };
        })];
    }

    private List<SlideElement> Arranged(Presentation deck, Slide slide, ObjectsContent content, DocumentPoint? aim)
    {
        var page = new DocumentSize(deck.Size.Width, deck.Size.Height);
        var parts = content.Objects.Select(item => (item.Object, Offset: content.OffsetOf(item), Size: item.Size.IsEmpty ? item.Object.NaturalSize : item.Size)).ToList();
        var width = Math.Max(1, parts.Max(part => part.Offset.X.Value + part.Size.Width.Value));
        var height = Math.Max(1, parts.Max(part => part.Offset.Y.Value + part.Size.Height.Value));
        var fitting = Math.Min(1, Math.Min((double)page.Width.Value / width, (double)page.Height.Value / height));
        var whole = new DocumentSize(new Twip((int)(width * fitting)), new Twip((int)(height * fitting)));
        var area = aim is { } point ? Centered(page, whole, point) : slots.FreeArea(slide, page, whole);
        var scale = Math.Min(fitting, (double)area.Width.Value / width);
        Twip Scaled(Twip length) => new((int)Math.Round(length.Value * scale));
        return [.. parts.Select(part => (SlideElement)new ObjectElement
        {
            Id = part.Object.Id,
            Content = scale < 1 && part.Object is DataTableObject table ? scaling.Scaled(table, scale) : part.Object,
            Bounds = new DocumentRect(area.Left + Scaled(part.Offset.X), area.Top + Scaled(part.Offset.Y), Scaled(part.Size.Width), Scaled(part.Size.Height)),
        })];
    }

    private bool PlaceForeign(DeckTarget target, Slide slide, IReadOnlyList<SlideElement> elements)
    {
        var leaves = new List<SlideElement>();
        var groups = new List<SlideGroup>();
        foreach (var element in elements)
        {
            if (element is not ObjectElement { Content: Drawing.Shapes.ShapeGroupObject } placed)
            {
                leaves.Add(element);
                continue;
            }
            var layout = decomposition.Decompose(placed);
            leaves.AddRange(layout.Leaves);
            groups.AddRange(layout.Groups);
        }
        return Place(target, slide, leaves, 0, 0, groups);
    }

    private List<ExchangedObject> Portables(Slide slide, IReadOnlyList<SlideElement> selection, IReadOnlyList<SlideGroup> groups, Theme theme)
    {
        var result = new List<ExchangedObject>();
        var covered = new HashSet<string>(StringComparer.Ordinal);
        foreach (var group in groupEditing.Outermost(groups))
        {
            var leaves = units.Leaves(slide, group).Select(slide.Find).ToList();
            if (leaves.Any(leaf => leaf is not ObjectElement) || grouping.Group([.. leaves.OfType<ObjectElement>()], group.Id) is not { } composed) continue;
            result.Add(new ExchangedObject(composed.Content, new DocumentSize(composed.Bounds.Width, composed.Bounds.Height)) { Position = new DocumentPoint(composed.Bounds.Left, composed.Bounds.Top) });
            foreach (var leaf in leaves) covered.Add(leaf!.Id);
        }
        result.AddRange(selection.Where(element => !covered.Contains(element.Id)).Select(element => Portable(element, theme)).OfType<ExchangedObject>());
        return result;
    }

    private bool Place(DeckTarget target, Slide slide, IReadOnlyList<SlideElement> elements, int dx, int dy, IReadOnlyList<SlideGroup> groups,
        ElementBehaviourSet? behaviours = null)
    {
        var clones = target.Actions.AddClones(slide, elements, dx, dy, "deck.action.paste", groups, behaviours);
        if (clones.Count == 0) return false;
        target.Select(clones);
        return true;
    }

    private ExchangedObject? Portable(SlideElement element, Theme theme) => element switch
    {
        ObjectElement placed => new ExchangedObject(placed.Content, new DocumentSize(placed.Bounds.Width, placed.Bounds.Height)) { Position = new DocumentPoint(placed.Bounds.Left, placed.Bounds.Top) },
        TextElement text when textBoxes.Portable(text, theme) is { } shape => new ExchangedObject(shape, new DocumentSize(text.Bounds.Width, text.Bounds.Height)) { Position = new DocumentPoint(text.Bounds.Left, text.Bounds.Top) },
        _ => null,
    };

    private string Text(SlideElement element) => element switch
    {
        TextElement text => text.Text.PlainText,
        ObjectElement { Content: Drawing.Shapes.ShapeObject { Text: { Length: > 0 } shape } } => shape,
        ObjectElement { Content: DataTableObject table } => grids.Tabular(grids.Grid(table, System.Globalization.CultureInfo.CurrentCulture)).TrimEnd('\n'),
        _ => string.Empty,
    };
}
