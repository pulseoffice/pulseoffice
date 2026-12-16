using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;

namespace PulseOffice.Sheets.UI.ObjectFormatting;

public sealed class LedgerFormatSource(
    IActiveSheetContext context, IFormatEditRounds rounds, ITextCatalog texts, ShapeText.ILedgerShapeFitting fitting, ILedgerChartEditSources? charts = null)
    : IFormatTargetSource
{
    public IFormatTarget? Current =>
        context.Workbook is { } workbook && context.SheetIndex >= 0 && context.SheetIndex < workbook.Sheets.Count && context.SelectedObject is { } placed
            ? new LedgerFormatTarget(context, workbook.Sheets[context.SheetIndex], placed.Id, rounds, texts, fitting) { Charts = charts is null ? null : chart => charts.For(workbook, chart, context.SheetIndex) }
            : null;
}

public sealed class LedgerFormatTarget(
    IActiveSheetContext context, Worksheet sheet, string id, IFormatEditRounds rounds, ITextCatalog texts, ShapeText.ILedgerShapeFitting fitting)
    : IFramedFormatTarget, ILabelledFormatTarget, IPlacedFormatTarget, IProtectedFormatTarget, IPlacedOnScreenFormatTarget, IChartFormatTarget
{
    public Func<PulseOffice.Charts.ChartDefinition, PulseOffice.UI.Controls.Charts.ChartEditSource>? Charts { get; init; }

    public PulseOffice.UI.Controls.Charts.ChartEditSource? ChartSource =>
        Charts is { } charts && Content is PulseOffice.Charts.ChartDefinition chart ? charts(chart) : null;

    private static readonly ObjectAnchoring[] Anchorings = [ObjectAnchoring.MoveAndSize, ObjectAnchoring.Move, ObjectAnchoring.Fixed];

    public string Identity => $"ledger:{id}";

    private int Index => sheet.Objects.FindIndex(placed => placed.Id == id);

    private PlacedObject? Placed => Index is >= 0 and var index ? sheet.Objects[index] : null;

    public object State => (Placed ?? (object)id, Protected);

    public EmbeddedObject? Content => Placed?.Content;

    public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change)
    {
        if (Placed is { } placed) Replace(field, fitting.Fit(placed with { Content = change(placed.Content) }),
                placed.Content is PulseOffice.Charts.ChartDefinition ? "command.ledger.chart.edit.title" : "history.shape.edit");
    }

    public ObjectFrame Frame => Placed is { } placed
        ? new ObjectFrame(placed.OffsetX.ToCentimeters(), placed.OffsetY.ToCentimeters(), placed.Size.Width.ToCentimeters(), placed.Size.Height.ToCentimeters(), placed.Content.LocksAspectRatio, null)
        : new ObjectFrame(0, 0, 0, 0, false, null);

    public ObjectFrameLimits Limits => new("ledger.object.offsetX", "ledger.object.offsetY", 0, 500, 500);

    public void ChangeFrame(string field, ObjectFrame frame)
    {
        if (Placed is not { } placed) return;
        Replace(field, placed with
        {
            Content = placed.Content.WithAspectLock(frame.LockAspect),
            Size = new DocumentSize(Twip.FromCentimeters(Math.Max(0.05, frame.Width)), Twip.FromCentimeters(Math.Max(0.05, frame.Height))),
            OffsetX = Twip.FromCentimeters(frame.X),
            OffsetY = Twip.FromCentimeters(frame.Y),
        }, "command.ledger.object.positionSize.title");
    }

    public ObjectPlace? Place => Placed is { } placed ? context.PlaceOf(placed) : null;

    public bool Protected => sheet.Protection.BlocksObjects;

    public string ProtectedNoticeKey => "format.protectedObject.sheet";

    public bool HasName => false;

    public ObjectLabels Labels => new(null, Placed?.Content.Title, Placed?.Content.Description);

    public void ChangeLabels(string field, ObjectLabels labels)
    {
        if (Placed is { } placed)
            Replace(field, placed with { Content = placed.Content with { Title = labels.Title, Description = labels.Description } }, "command.ledger.image.altText.title", labelsOnly: true);
    }

    public IReadOnlyList<FormatChoice> Placement => Placed is { } placed
        ? [new FormatChoice("anchoring", "ledger.object.anchoring",
            [.. Anchorings.Select(mode => $"ledger.object.anchoring.{mode.ToString().ToLowerInvariant()}")], Math.Max(0, Array.IndexOf(Anchorings, placed.Anchoring)))]
        : [];

    public void ChoosePlacement(string key, int index)
    {
        if (key == "anchoring" && Placed is { } placed && index >= 0 && index < Anchorings.Length)
            Replace(key, placed with { Anchoring = Anchorings[index] }, "command.ledger.object.positionSize.title");
    }

    private void Replace(string field, PlacedObject updated, string labelKey, bool labelsOnly = false)
    {
        var index = Index;
        if (index < 0 || (Protected && !labelsOnly)) return;
        var previous = sheet.Objects[index];
        if (updated == previous) return;
        sheet.Objects[index] = updated;
        if (context.History is { } history)
        {
            using (history.BeginTransaction(texts[labelKey], rounds.Key(Identity, field)))
                history.Push(new DelegateAction(texts[labelKey],
                    redo: () => sheet.Objects[index] = updated,
                    undo: () => sheet.Objects[index] = previous));
        }
        if (context.SelectedObject?.Id == updated.Id) context.SelectObject(updated);
        context.RequestRefresh();
    }
}
