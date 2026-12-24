using System.Globalization;
using System.Text.Json;
using PulseOffice.Document.Slicers;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.UI.Slicers;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class SlicerFacade(ISheetScriptDispatcher dispatcher, IActiveSheetContext context, ILedgerSlicerActions actions, IScriptReferences references) : ScriptFacade(dispatcher)
{
    private const int MaximumColumns = 20;

    public string[] Names => Read(() => All().Select(NameOf).ToArray());

    public string Describe(string name) => Read(() =>
    {
        var content = (DataFilterObject)Existing(name).Content;
        return JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["name"] = name,
            ["kind"] = content is TimelineObject ? "timeline" : "slicer",
            ["field"] = content.Target.FieldName,
            ["table"] = content.Target.TableName,
            ["pivots"] = context.Workbook!.Pivots.Where(pivot => content.Target.PivotIds.Contains(pivot.Id)).Select(pivot => pivot.Name).ToList(),
            ["caption"] = content.Caption,
            ["style"] = content.StyleName,
            ["filtering"] = content.IsFiltering,
            ["columns"] = (content as SlicerObject)?.Columns,
            ["items"] = (content as SlicerObject)?.Items.Select(item => new { name = item.Label, selected = item.Selected, hasData = item.HasData }).ToList(),
            ["level"] = (content as TimelineObject)?.Level.ToString(),
            ["first"] = Text((content as TimelineObject)?.SelectedFirst),
            ["last"] = Text((content as TimelineObject)?.SelectedLast),
        });
    });

    public string Add(string source, string field, string anchor) => Write(() => Insert(source, field, anchor, timeline: false));

    public string AddTimeline(string source, string field, string anchor) => Write(() => Insert(source, field, anchor, timeline: true));

    public bool Select(string name, string[] items) => Write(() =>
    {
        var placed = Existing(name);
        if (placed.Content is not SlicerObject slicer) throw new ArgumentException($"'{name}' is a timeline: use SelectPeriod.", nameof(name));
        var wanted = (items ?? []).Select(item => slicer.Items.FirstOrDefault(known => known.Label == item)
            ?? slicer.Items.FirstOrDefault(known => string.Equals(known.Label, item, StringComparison.CurrentCultureIgnoreCase) || PivotValues.NameOf(known.Key) == item)
            ?? throw new ArgumentException($"The slicer '{name}' has no item '{item}': its items are {string.Join(", ", slicer.Items.Select(known => known.Label))}.", nameof(items)))
            .Select(item => item.Key).ToList();
        return Done(actions.Choose(placed.Id, wanted));
    });

    public bool SelectPeriod(string name, string first, string last) => Write(() =>
    {
        var placed = Existing(name);
        if (placed.Content is not TimelineObject) throw new ArgumentException($"'{name}' is not a timeline: use Select.", nameof(name));
        var (from, to) = (Date(first, nameof(first)), Date(last, nameof(last)));
        if (to < from) throw new ArgumentException("The last day comes before the first.", nameof(last));
        return Done(actions.ChoosePeriod(placed.Id, from, to));
    });

    public bool Clear(string name) => Write(() =>
    {
        var placed = Existing(name);
        return Done(placed.Content is TimelineObject ? actions.ChoosePeriod(placed.Id, null, null) : actions.Choose(placed.Id, null));
    });

    public bool Connect(string name, string[] pivots) => Write(() =>
    {
        var placed = Existing(name);
        if (((DataFilterObject)placed.Content).Target.TableName is not null) throw new ArgumentException($"The slicer '{name}' filters a table, not pivot tables.", nameof(name));
        var ids = (pivots ?? []).Select(pivot => context.Workbook!.Pivots.FirstOrDefault(known => string.Equals(known.Name, pivot, StringComparison.CurrentCultureIgnoreCase))?.Id
            ?? throw new ArgumentException($"There is no pivot table '{pivot}'.", nameof(pivots))).ToList();
        return Done(actions.Connect(placed.Id, ids));
    });

    public bool SetCaption(string name, string caption) => Change(name, content => content with { Caption = caption ?? string.Empty, ShowCaption = !string.IsNullOrEmpty(caption) });

    public bool SetStyle(string name, string style) => Change(name, content => content with
    {
        StyleName = string.IsNullOrWhiteSpace(style) ? throw new ArgumentException("The style name is empty.", nameof(style)) : style,
    });

    public bool SetColumns(string name, int columns) => Change(name, content => content is not SlicerObject slicer
        ? throw new ArgumentException($"'{name}' is a timeline: it has no columns.", nameof(name))
        : columns is < 1 or > MaximumColumns ? throw new ArgumentOutOfRangeException(nameof(columns), columns, $"Give a number of columns from 1 to {MaximumColumns}.")
        : slicer with { Columns = columns, FirstLine = 0 });

    public bool SetLevel(string name, string level) => Change(name, content => content is not TimelineObject timeline
        ? throw new ArgumentException($"'{name}' is not a timeline.", nameof(name))
        : timeline with
        {
            Level = Enum.TryParse<TimelineLevel>(level, ignoreCase: true, out var chosen) && Enum.IsDefined(chosen)
                ? chosen : throw new ArgumentException($"'{level}' is not a level: use {string.Join(", ", Enum.GetNames<TimelineLevel>())}.", nameof(level)),
        });

    private string Insert(string source, string field, string anchor, bool timeline)
    {
        var at = references.Address(anchor);
        var found = actions.SourceNamed(source) ?? throw new ArgumentException($"There is no pivot table or table '{source}'.", nameof(source));
        var chosen = found.Fields.FirstOrDefault(known => string.Equals(known.Label, field, StringComparison.CurrentCultureIgnoreCase))
            ?? throw new ArgumentException($"'{source}' has no field '{field}': its fields are {string.Join(", ", found.Fields.Select(known => known.Label))}.", nameof(field));
        if (timeline && !chosen.HasDates) throw new ArgumentException($"The field '{field}' of '{source}' does not hold dates of a pivot table: a timeline needs one.", nameof(field));
        if (actions.Insert(found, [chosen], timeline, at) is { } problem) throw new InvalidOperationException(problem);
        return NameOf(context.Workbook!.Sheets[context.SheetIndex].Objects[^1]);
    }

    private bool Change(string name, Func<DataFilterObject, DataFilterObject> change) => Write(() => Done(actions.Change(Existing(name).Id, change)));

    private bool Done(string? problem) => problem is null ? true : throw new InvalidOperationException(problem);

    private IEnumerable<PlacedObject> All() => context.Workbook?.Sheets.SelectMany(sheet => sheet.Objects).Where(placed => placed.Content is DataFilterObject) ?? [];

    private string NameOf(PlacedObject placed) => placed.Content.Name is { Length: > 0 } name ? name : placed.Id;

    private PlacedObject Existing(string name) =>
        All().FirstOrDefault(placed => string.Equals(NameOf(placed), name, StringComparison.CurrentCultureIgnoreCase) || placed.Id == name)
        ?? throw new ArgumentException($"There is no slicer or timeline '{name}': there are {string.Join(", ", All().Select(NameOf))}.", nameof(name));

    private DateOnly Date(string text, string parameter) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date : throw new ArgumentException($"'{text}' is not a date: write it as 2024-12-31.", parameter);

    private string? Text(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
