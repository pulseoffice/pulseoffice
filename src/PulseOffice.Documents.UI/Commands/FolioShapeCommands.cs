using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Fontwork;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Documents.UI.Commands;

public sealed record FolioShapeServices(
    IFolioObjectEditing Objects,
    IObjectGrouping Grouping,
    IFolioObjectHits Hits,
    IShapeStyling Styling,
    IFontworkPrompt Fontwork,
    ISignatureLinePrompt Signatures,
    PulseOffice.UI.Controls.Shapes.IShapeStyleEditors Editors,
    IDialogService Dialogs,
    ITextCatalog Texts,
    PulseOffice.UI.Controls.Objects.IBitmapPixels Pixels,
    PulseOffice.UI.Controls.Formatting.IFormatPanelOpener? Format = null,
    IObjectMerging? Merging = null);

public sealed class FolioShapeCommands(IActiveFolioContext context, FolioShapeServices services) : FolioCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Style("folio.object.area", "fill"),
        Style("folio.object.line", "line"),
        Style("folio.object.textAttributes", "text"),
        Style("folio.object.connectorAttributes", "line", connectors: true),
        Editing("folio.object.fontwork") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Content(editor) is FontworkObject or ShapeObject { Text.Length: > 0 },
            Execute = (_, ct) => FontworkAsync(ct),
        },
        Align("folio.object.alignTop", 0),
        Align("folio.object.alignMiddle", 0.5),
        Align("folio.object.alignBottom", 1),
        Action(Editing("folio.object.group") with
        {
            Surface = CommandSurface.Advanced,
            DefaultGesture = "Ctrl+Shift+G",
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && services.Grouping.CanGroup(editor.Document, editor.SelectedObjectIds) && SamePage(editor) is not null,
        }, editor => Group(editor)),
        Action(Editing("folio.object.ungroup") with
        {
            Surface = CommandSurface.Advanced,
            DefaultGesture = "Ctrl+Alt+Shift+G",
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Content(editor) is ShapeGroupObject,
        }, editor => Ungroup(editor)),
        Action(Editing("folio.object.enterGroup") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Content(editor) is ShapeGroupObject,
        }, editor => _entered = Ungroup(editor)),
        Action(Editing("folio.object.leaveGroup") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && _entered.Count > 1 && _entered.All(id => editor.Document.Objects.Find(id) is not null),
        }, editor =>
        {
            editor.SelectObject(_entered[0]);
            foreach (var id in _entered.Skip(1)) editor.ToggleObject(id);
            _entered = [];
            Group(editor);
        }),
        Editing("folio.object.contour") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && services.Objects.Selected(editor) is { Anchor: not AsCharacterAnchor },
            Execute = (_, ct) => ContourAsync(ct),
        },
        Merge("folio.object.merge.union", ShapeMerge.Union),
        Merge("folio.object.merge.combine", ShapeMerge.Combine),
        Merge("folio.object.merge.fragment", ShapeMerge.Fragment),
        Merge("folio.object.merge.intersect", ShapeMerge.Intersect),
        Merge("folio.object.merge.subtract", ShapeMerge.Subtract),
        Editing("folio.insert.signatureLine") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => SignatureAsync(ct) },
    ];

    private EmbeddedObject? Content(FolioEditor editor) =>
        services.Objects.Selected(editor) is { Content: EmbeddedContent { Value: var value } } ? value : null;

    private CommandDefinition Style(string id, string section, bool connectors = false) =>
        Editing(id) with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Content(editor) is { } content
                && services.Styling.Editable(content) is not null && (!connectors || content is ConnectorObject),
            Execute = (_, _) =>
        {
            services.Format?.Open(section);
            return Task.CompletedTask;
        },
        };

    private IReadOnlyList<string> _entered = [];

    private async Task ContourAsync(CancellationToken ct)
    {
        if (Editor is not { } editor || services.Objects.Selected(editor) is not { } item) return;
        var points = item.Contour?.Points.Select(point => new Avalonia.Point(point.X, point.Y)).ToList() ?? [];
        var picture = Content(editor) is PulseOffice.Drawing.Assets.RasterImageObject image ? services.Pixels.Decode(image.Data.ToArray()) : null;
        var edited = await services.Dialogs.ShowAsync<List<Avalonia.Point>>(
            new PulseOffice.UI.Controls.Objects.ContourEditorView(points, picture, services.Texts),
            new DialogOptions { TitleKey = "command.folio.object.contour.title", PreferredWidth = 520 }, ct).ConfigureAwait(true);
        if (edited is null || Editor is not { } current) return;
        var contour = new ObjectContour([.. edited.Select(point => new ContourPoint(Math.Round(point.X, 4), Math.Round(point.Y, 4)))]);
        services.Objects.Change(current, target =>
        {
            target.Contour = contour;
            target.WrapContour = true;
        });
    }

    private (int Page, List<PlacedBox> Boxes)? SamePage(FolioEditor editor)
    {
        var boxes = new List<PlacedBox>();
        var page = -1;
        foreach (var id in editor.SelectedObjectIds)
        {
            if (services.Hits.Find(editor.Layout, id, out var index, editor.ObjectPage) is not { } box || page >= 0 && index != page) return null;
            page = index;
            boxes.Add(new PlacedBox(id, box.Bounds.X, box.Bounds.Y, box.Bounds.Width, box.Bounds.Height));
        }
        return page < 0 ? null : (page, boxes);
    }

    private CommandDefinition Merge(string id, ShapeMerge operation) =>
        Action(Editing(id) with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && services.Merging is { } merging && !editor.Gate.ContentLocked()
                && merging.CanMerge(editor.Document, editor.SelectedObjectIds) && SamePage(editor) is not null,
        }, editor =>
        {
            if (services.Merging is not { } merging || SamePage(editor) is not { } placed) return;
            var first = editor.SelectedObjectIds[0];
            var boxes = placed.Boxes.OrderBy(box => box.ObjectId == first ? 0 : 1).ToList();
            IReadOnlyList<string> ids = [];
            editor.Change(() => ids = merging.Merge(editor.Document, editor.History, boxes, placed.Page, operation));
            if (ids.Count == 0) return;
            editor.SelectObject(ids[0]);
            foreach (var other in ids.Skip(1)) editor.ToggleObject(other);
        });

    private void Group(FolioEditor editor)
    {
        if (SamePage(editor) is not { } placed) return;
        string? id = null;
        editor.Change(() => id = services.Grouping.Group(editor.Document, editor.History, placed.Boxes, placed.Page));
        if (id is not null) editor.SelectObject(id);
    }

    private IReadOnlyList<string> Ungroup(FolioEditor editor)
    {
        if (editor.SelectedObjectId is not { } id || services.Hits.Find(editor.Layout, id, out var page, editor.ObjectPage) is not { } box) return [];
        IReadOnlyList<string> ids = [];
        editor.Change(() => ids = services.Grouping.Ungroup(editor.Document, editor.History, id, new PlacedBox(id, box.Bounds.X, box.Bounds.Y, box.Bounds.Width, box.Bounds.Height), page));
        if (ids.Count > 0)
        {
            editor.SelectObject(ids[0]);
            foreach (var other in ids.Skip(1)) editor.ToggleObject(other);
        }
        return ids;
    }

    private CommandDefinition Align(string id, double fraction) =>
        Action(Editing(id) with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && services.Objects.Selected(editor) is { Anchor: not AsCharacterAnchor },
        }, editor => AlignVertically(editor, fraction));

    private void AlignVertically(FolioEditor editor, double fraction)
    {
        if (services.Objects.Selected(editor) is not { } item || services.Hits.Find(editor.Layout, item.Id, out var index, editor.ObjectPage) is null || index >= editor.Layout.Pages.Count) return;
        var page = editor.Layout.Pages[index];
        var paragraph = item.Anchor is ParagraphAnchor { ParagraphId: var anchored } ? anchored : item.Anchor is CharacterAnchor { ParagraphId: var character } ? character : null;
        var lines = paragraph is null ? [] : page.Lines.Where(line => line.ParagraphId == paragraph).ToList();
        var height = item.Placement.Vertical switch
        {
            VerticalRelation.Page => page.Height,
            VerticalRelation.PageArea => page.Content.Height,
            VerticalRelation.Margin => page.Content.Y,
            VerticalRelation.BottomMargin => Math.Max(0, page.Height - page.Content.Y - page.Content.Height),
            VerticalRelation.InsideMargin or VerticalRelation.OutsideMargin => (item.Placement.Vertical == VerticalRelation.InsideMargin) == (index % 2 == 1)
                ? Math.Max(0, page.Height - page.Content.Y - page.Content.Height) : page.Content.Y,
            _ => lines.Count > 0 ? lines.Max(line => line.Top + line.Line.Height) - lines.Min(line => line.Top) : page.Content.Height,
        };
        var y = (height - item.Size.Height.ToPoints()) * fraction;
        services.Objects.Change(editor, target => target.Placement = target.Placement with { Y = Twip.FromPoints(y), VerticalAlign = ObjectAlignment.None });
    }

    private async Task FontworkAsync(CancellationToken ct)
    {
        if (Editor is not { } editor || Content(editor) is not { } content || AsFontwork(content) is not { } current) return;
        if (await services.Fontwork.ChooseWarpAsync("command.folio.object.fontwork.title", current, ct).ConfigureAwait(true) is not { } warp || Editor is not { } target) return;
        services.Objects.Replace(target, value => AsFontwork(value) is { } fontwork ? fontwork with { Warp = warp } : value);
    }

    private FontworkObject? AsFontwork(PulseOffice.Document.Embedding.EmbeddedObject value) => value switch
    {
        FontworkObject fontwork => fontwork,
        ShapeObject shape => new FontworkObject
        {
            Id = shape.Id,
            Name = shape.Name,
            NaturalSize = shape.NaturalSize,
            Text = shape.Text ?? string.Empty,
            Style = shape.Style with { Fill = shape.Style.Fill.IsVisible ? shape.Style.Fill : ShapeFill.Default },
        },
        _ => null,
    };

    private async Task SignatureAsync(CancellationToken ct)
    {
        if (await services.Signatures.AskAsync("command.folio.insert.signatureLine.title", ct).ConfigureAwait(true) is not { } line || Editor is not { } editor) return;
        services.Objects.Insert(editor, new ObjectInsertion(line with { Id = editor.Document.NextId("o") },
            PulseOffice.Document.Forms.SignatureLineObject.StandardSize, ObjectAnchorKind.AsCharacter, WrapMode.None));
    }
}
