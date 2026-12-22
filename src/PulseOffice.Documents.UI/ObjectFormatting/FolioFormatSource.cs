using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Formatting;

namespace PulseOffice.Documents.UI.ObjectFormatting;

public sealed record FolioFormatServices(IFolioObjectEditing Objects, IFolioPlacementNames Names, IFormatEditRounds Rounds, IFolioObjectMover Mover,
    PulseOffice.UI.Controls.Charts.IInlineChartData? Charts = null)
{
    public Func<string, ObjectPlace?> Place { get; init; } = _ => null;

    public FolioTableEditing? Tables { get; init; }
}

public sealed class FolioFormatSource : IObservableFormatTargetSource
{
    private readonly IActiveFolioContext _context;
    private readonly FolioFormatServices _services;
    private FolioEditor? _editor;
    private object? _cell;

    public FolioFormatSource(IActiveFolioContext context, FolioFormatServices services)
    {
        _context = context;
        _services = services;
        context.Changed += (_, _) => Follow();
        Follow();
    }

    public event EventHandler? Changed;

    private void Follow()
    {
        var editor = _context.Target?.Editor;
        if (ReferenceEquals(editor, _editor)) return;
        if (_editor is not null) _editor.Changed -= OnEdited;
        _editor = editor;
        if (_editor is not null) _editor.Changed += OnEdited;
        _cell = Cell();
    }

    private void OnEdited(object? sender, EventArgs e)
    {
        var cell = Cell();
        if (Equals(cell, _cell)) return;
        _cell = cell;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private object? Cell() =>
        _services.Tables is not null && _editor?.SelectedObjectId is null && _editor?.TableAt() is { } at ? (at.Table.Id, at.At.Row, at.At.Column, at.Range) : null;

    public IFormatTarget? Current =>
        _context.Target is { Editor: { } editor } folio
            ? _services.Objects.Selected(editor) is { } item
                ? new FolioFormatTarget(editor, item.Id, _services with { Place = folio.PlaceOf })
                : _services.Tables is { } tables && editor.TableAt() is { } at
                    ? new FolioTableFormatTarget(editor, at, tables, _services.Rounds)
                    : null
            : null;
}

public sealed class FolioFormatTarget(FolioEditor editor, string id, FolioFormatServices services)
    : IFramedFormatTarget, ILabelledFormatTarget, IPlacedFormatTarget, IPlacedOnScreenFormatTarget, IChartFormatTarget
{
    private static readonly ObjectAnchorKind[] Anchors = [ObjectAnchorKind.Page, ObjectAnchorKind.Paragraph, ObjectAnchorKind.Character, ObjectAnchorKind.AsCharacter];
    private static readonly WrapMode[] Wraps = [WrapMode.None, WrapMode.Left, WrapMode.Right, WrapMode.Parallel, WrapMode.Through, WrapMode.Optimal];
    private static readonly HorizontalRelation[] Horizontal = [HorizontalRelation.Paragraph, HorizontalRelation.Column, HorizontalRelation.PageArea, HorizontalRelation.Page, HorizontalRelation.Margin, HorizontalRelation.EndMargin, HorizontalRelation.InsideMargin, HorizontalRelation.OutsideMargin, HorizontalRelation.Character];
    private static readonly VerticalRelation[] Vertical = [VerticalRelation.Paragraph, VerticalRelation.ParagraphArea, VerticalRelation.PageArea, VerticalRelation.Page, VerticalRelation.Margin, VerticalRelation.BottomMargin, VerticalRelation.InsideMargin, VerticalRelation.OutsideMargin, VerticalRelation.Line];
    private static readonly (ObjectAlignment Value, string Key)[] HorizontalAligns = [(ObjectAlignment.None, "offset"), (ObjectAlignment.Start, "left"), (ObjectAlignment.Center, "center"), (ObjectAlignment.End, "right"), (ObjectAlignment.Inside, "inside"), (ObjectAlignment.Outside, "outside")];
    private static readonly (ObjectAlignment Value, string Key)[] VerticalAligns = [(ObjectAlignment.None, "offset"), (ObjectAlignment.Start, "top"), (ObjectAlignment.Center, "middle"), (ObjectAlignment.End, "bottom"), (ObjectAlignment.Inside, "inside"), (ObjectAlignment.Outside, "outside")];

    public string Identity => $"folio:{id}";

    private AnchoredObject? Item => editor.SelectedObjectId == id ? services.Objects.Selected(editor) : null;

    public object State => Item is { } item ? new FolioObjectState(item.Content, item.Size, item.Placement, item.RotationDegrees, item.Wrap, item.Name, Wrapping!, Kind(item)) : id;

    public EmbeddedObject? Content => (Item?.Content as EmbeddedContent)?.Value;

    public PulseOffice.UI.Controls.Charts.ChartEditSource? ChartSource =>
        services.Charts is { } charts && Content is PulseOffice.Charts.ChartDefinition
            ? charts.Source(editor.Services.Cultures.For(editor.Document.Language))
            : null;

    public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change) =>
        InRound(field, () => services.Objects.Replace(editor, change));

    public ObjectFrame Frame => Item is { } item
        ? new ObjectFrame(item.Placement.X.ToCentimeters(), item.Placement.Y.ToCentimeters(), item.Size.Width.ToCentimeters(), item.Size.Height.ToCentimeters(),
            Content?.LocksAspectRatio == true, item.RotationDegrees)
        : new ObjectFrame(0, 0, 0, 0, false, 0);

    public ObjectFrameLimits Limits => new("folio.object.x", "folio.object.y", -500, 500, 500);

    public void ChangeFrame(string field, ObjectFrame frame) => InRound(field, () =>
    {
        services.Objects.Change(editor, target =>
        {
            target.Size = new DocumentSize(Twip.FromCentimeters(Math.Max(0.05, frame.Width)), Twip.FromCentimeters(Math.Max(0.05, frame.Height)));
            target.Placement = target.Placement with { X = Twip.FromCentimeters(frame.X), Y = Twip.FromCentimeters(frame.Y) };
            target.RotationDegrees = (((frame.Rotation ?? target.RotationDegrees) % 360) + 360) % 360;
        });
        if (Content is { } content && content.LocksAspectRatio != frame.LockAspect) services.Objects.Replace(editor, value => value.WithAspectLock(frame.LockAspect));
    });

    public ObjectPlace? Place => editor.SelectedObjectId == id ? services.Place(id) : null;

    public bool HasName => true;

    public ObjectLabels Labels => new(Item?.Name, Content?.Title, Content?.Description);

    public void ChangeLabels(string field, ObjectLabels labels) => InRound(field, () =>
    {
        services.Objects.Change(editor, target => target.Name = labels.Name);
        if (Content is not null) services.Objects.Replace(editor, value => value with { Title = labels.Title, Description = labels.Description });
    });

    public IReadOnlyList<FormatChoice> Placement => Item is { } item
        ?
        [
            new FormatChoice("anchor", "folio.object.anchor", [.. Anchors.Select(kind => $"command.folio.object.anchor.{AnchorKey(kind)}.title")],
                Math.Max(0, Array.IndexOf(Anchors, Kind(item)))),
            new FormatChoice("wrap", "folio.object.wrap", [.. Wraps.Select(mode => $"command.folio.object.wrap.{services.Names.Key(mode)}.title")],
                Math.Max(0, Array.IndexOf(Wraps, item.Wrap == WrapMode.TopAndBottom ? WrapMode.None : item.Wrap))),
            new FormatChoice("horizontalAlign", "folio.object.align.horizontal", [.. HorizontalAligns.Select(align => $"folio.object.align.{align.Key}")],
                Math.Max(0, Array.FindIndex(HorizontalAligns, align => align.Value == item.Placement.HorizontalAlign))),
            new FormatChoice("horizontal", "folio.object.horizontal", [.. Horizontal.Select(relation => $"folio.object.relation.{services.Names.Key(relation)}")],
                Math.Max(0, Array.IndexOf(Horizontal, item.Placement.Horizontal))),
            new FormatChoice("verticalAlign", "folio.object.align.vertical", [.. VerticalAligns.Select(align => $"folio.object.align.{align.Key}")],
                Math.Max(0, Array.FindIndex(VerticalAligns, align => align.Value == item.Placement.VerticalAlign))),
            new FormatChoice("vertical", "folio.object.vertical", [.. Vertical.Select(relation => $"folio.object.relation.{services.Names.Key(relation)}")],
                Math.Max(0, Array.IndexOf(Vertical, item.Placement.Vertical))),
        ]
        : [];

    public FolioWrapOptions? Wrapping => Item is { } item
        ? new FolioWrapOptions(item.Content is EmbeddedContent ? item.WrapContour : null, item.WrapFirstParagraph, item.InBackground, item.WrapSpacing)
        : null;

    public void ChangeContour(bool on) => InRound("contour", () => services.Objects.Contour(editor, on));

    public void ChangeWrapping(string field, Action<AnchoredObject> change) => InRound(field, () => services.Objects.Change(editor, change));

    public void ChoosePlacement(string key, int index)
    {
        if (key == "anchor")
        {
            if (index >= 0 && index < Anchors.Length && Item is { } item && Kind(item) != Anchors[index])
                InRound(key, () => services.Mover.Reanchor(editor, id, Anchors[index]));
            return;
        }
        Choose(key, index);
    }

    private static ObjectAnchorKind Kind(AnchoredObject item) => item.Anchor switch
    {
        PageAnchor => ObjectAnchorKind.Page,
        CharacterAnchor => ObjectAnchorKind.Character,
        AsCharacterAnchor => ObjectAnchorKind.AsCharacter,
        _ => ObjectAnchorKind.Paragraph,
    };

    private static string AnchorKey(ObjectAnchorKind kind) => kind switch
    {
        ObjectAnchorKind.Page => "page",
        ObjectAnchorKind.Character => "character",
        ObjectAnchorKind.AsCharacter => "asCharacter",
        _ => "paragraph",
    };

    private void Choose(string key, int index) => InRound(key, () => services.Objects.Change(editor, target =>
    {
        switch (key)
        {
            case "wrap" when index >= 0 && index < Wraps.Length: target.WrapText(Wraps[index]); break;
            case "horizontalAlign" when index >= 0 && index < HorizontalAligns.Length: target.Placement = target.Placement with { HorizontalAlign = HorizontalAligns[index].Value }; break;
            case "horizontal" when index >= 0 && index < Horizontal.Length: target.Placement = target.Placement with { Horizontal = Horizontal[index] }; break;
            case "verticalAlign" when index >= 0 && index < VerticalAligns.Length: target.Placement = target.Placement with { VerticalAlign = VerticalAligns[index].Value }; break;
            case "vertical" when index >= 0 && index < Vertical.Length: target.Placement = target.Placement with { Vertical = Vertical[index] }; break;
        }
    }));

    private void InRound(string field, Action change)
    {
        if (Item is null || editor.ReadOnly()) return;
        using (editor.History.BeginTransaction("object-properties", services.Rounds.Key(Identity, field))) change();
    }

    private sealed record FolioObjectState(AnchoredContent Content, DocumentSize Size, ObjectPlacement Placement, double Rotation, WrapMode Wrap, string? Name, FolioWrapOptions Wrapping, ObjectAnchorKind Anchor);
}
