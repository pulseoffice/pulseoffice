using System.Text.Json.Nodes;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Units;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class CellsFacade(
    ISheetScriptDispatcher dispatcher,
    IActiveSheetContext context,
    IScriptSheetEdits edits,
    IScriptReferences references,
    IScriptProtection protection,
    IScriptModelDescription description,
    ICellDisclosure disclosure) : ScriptFacade(dispatcher)
{
    private const int MaximumSpan = 1000;

    public string Sheet() => Read(() =>
    {
        if (context.Workbook is not { } workbook) return "null";
        var sheet = workbook.Sheets[context.SheetIndex];
        var node = new JsonObject
        {
            ["Name"] = sheet.Name,
            ["Position"] = context.SheetIndex + 1,
            ["IsHidden"] = sheet.IsHidden,
            ["TabColorHex"] = sheet.TabColorHex,
            ["RightToLeft"] = sheet.RightToLeft,
            ["UsedRange"] = sheet.UsedRange()?.ToString(),
            ["Zoom"] = context.Zoom,
            ["GridLines"] = context.ViewOption("gridLines"),
            ["ShowFormulas"] = context.ViewOption("formulas"),
            ["Headers"] = sheet.ShowHeaders,
            ["SheetTabs"] = workbook.ShowSheetTabs,
            ["PageBreakView"] = context.ViewOption("pageBreaks"),
            ["PanesSplit"] = context.PanesAreSplit,
            ["Frozen"] = description.Describe(sheet.Frozen),
            ["Protection"] = description.Describe(sheet.Protection),
            ["Merges"] = description.Describe(sheet.Merges.All),
            ["RowGroups"] = description.Describe(sheet.RowGroups),
            ["ColumnGroups"] = description.Describe(sheet.ColumnGroups),
            ["OutlineSummary"] = description.Describe(sheet.OutlineSummary),
            ["Scenarios"] = description.Describe(sheet.Scenarios),
            ["QueryBindings"] = description.Describe(sheet.QueryBindings.All),
            ["LabelRanges"] = description.Describe(sheet.Labels.All),
            ["Events"] = description.Describe(sheet.Events),
            ["PageStyleName"] = sheet.PageStyleName,
            ["ObjectCount"] = sheet.Objects.Count,
            ["CommentCount"] = sheet.Comments.Count,
            ["ConditionalFormatCount"] = sheet.ConditionalRules.Count,
            ["ValidationCount"] = sheet.Validations.Count,
            ["SparklineGroupCount"] = sheet.Sparklines.Count,
        };
        return node.ToJsonString();
    });

    public string Info(string reference) => Read(() =>
    {
        var address = references.Address(reference);
        if (context.Workbook is not { } workbook) return "null";
        var sheet = workbook.Sheets[context.SheetIndex];
        var cell = disclosure.Disclosed(sheet, address);
        var style = workbook.Styles.Get(sheet.StyleIdAt(address));
        var node = new JsonObject
        {
            ["Reference"] = address.ToA1(),
            ["Kind"] = cell.Value.Kind.ToString(),
            ["Value"] = description.Describe(cell.Value),
            ["Formula"] = cell.Formula,
            ["ArrayFormulaRange"] = cell.ArrayFormulaRange?.ToString(),
            ["SpillRange"] = cell.SpillRange?.ToString(),
            ["StyleName"] = cell.StyleName,
            ["NumberFormat"] = workbook.NumberFormats.Get(style.NumberFormatId).Code,
            ["Style"] = description.Describe(style),
            ["Hyperlink"] = cell.Hyperlink,
            ["HyperlinkTip"] = cell.HyperlinkTip,
            ["MergedRange"] = sheet.Merges.At(address)?.ToString(),
            ["Comment"] = sheet.Comments.TryGetValue(address, out var comment) ? description.Describe(comment) : null,
            ["Validation"] = description.Describe(sheet.Validations.Where(validation => Covers(validation, address)).ToList()),
        };
        return node.ToJsonString();
    });

    public string Rows(int first, int count) => Read(() => Lines(first, count, row: true));

    public string Columns(int first, int count) => Read(() => Lines(first, count, row: false));

    public string Sparklines() => Read(() =>
        context.Workbook is { } workbook ? description.Json(workbook.Sheets[context.SheetIndex].Sparklines.Groups) : "[]");

    public bool SetHyperlink(string reference, string url, string tip = "") => Write(() => edits.Record("SetHyperlink", () =>
    {
        var address = references.Address(reference);
        protection.Cells(CellRange.Single(address));
        if (context.Workbook is not { } workbook) return false;
        var sheet = workbook.Sheets[context.SheetIndex];
        var target = string.IsNullOrWhiteSpace(url) ? null : url.Trim();
        if (target is not null && target.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Script links are not allowed.", nameof(url));
        sheet[address] = sheet[address] with { Hyperlink = target, HyperlinkTip = target is null || string.IsNullOrEmpty(tip) ? null : tip };
        context.RequestRefresh();
        return true;
    }, done => done));

    public bool HideColumns(int column, int count = 1) => ColumnVisibility(column, count, hide: true);

    public bool ShowColumns(int column, int count = 1) => ColumnVisibility(column, count, hide: false);

    public bool GroupRows(int first, int last) => Group(first, last, rows: true);

    public bool GroupColumns(int first, int last) => Group(first, last, rows: false);

    public int Ungroup() => Write(() => edits.Record("Ungroup", () =>
    {
        protection.Format();
        if (context.Workbook is not { } workbook) return 0;
        var sheet = workbook.Sheets[context.SheetIndex];
        var removed = sheet.RowGroups.Count + sheet.ColumnGroups.Count;
        sheet.RowGroups.Clear();
        sheet.ColumnGroups.Clear();
        context.RequestRefresh();
        return removed;
    }, removed => removed > 0));

    public bool AddSparkline(string location, string source, string kind = "Line") => Write(() => edits.Record("AddSparkline", () =>
    {
        var cell = references.Address(location);
        var data = references.Range(source);
        protection.Cells(CellRange.Single(cell));
        if (!Enum.TryParse<SparklineKind>(kind, ignoreCase: true, out var chosen))
            throw new ArgumentException($"'{kind}' is not a sparkline kind: use {string.Join(", ", Enum.GetNames<SparklineKind>())}.", nameof(kind));
        if (context.Workbook is not { } workbook) return false;
        var sheet = workbook.Sheets[context.SheetIndex];
        sheet.Sparklines.RemoveAt([cell]);
        sheet.Sparklines.Add(new SparklineGroup { Id = Guid.NewGuid().ToString("N"), Sparklines = [new Sparkline(cell, data)], Kind = chosen });
        context.RequestRefresh();
        return true;
    }, done => done));

    public int RemoveSparklines(string reference) => Write(() => edits.Record("RemoveSparklines", () =>
    {
        var range = references.Range(reference);
        protection.Cells(range);
        if (context.Workbook is not { } workbook) return 0;
        var sheet = workbook.Sheets[context.SheetIndex];
        var before = sheet.Sparklines.Groups.Sum(group => group.Sparklines.Count);
        sheet.Sparklines.RemoveWithin(range);
        context.RequestRefresh();
        return before - sheet.Sparklines.Groups.Sum(group => group.Sparklines.Count);
    }, removed => removed > 0));

    private bool ColumnVisibility(int column, int count, bool hide) => Write(() => edits.Record(hide ? "HideColumns" : "ShowColumns", () =>
    {
        var (start, end) = Span(column, count, CellAddress.MaxColumns);
        protection.Format();
        if (context.Workbook is not { } workbook) return false;
        var layout = workbook.Sheets[context.SheetIndex].Layout;
        if (hide) layout.HideColumns(start, end);
        else layout.ShowColumns(start, end);
        context.RequestRefresh();
        return true;
    }, done => done));

    private bool Group(int first, int last, bool rows) => Write(() => edits.Record(rows ? "GroupRows" : "GroupColumns", () =>
    {
        var limit = rows ? CellAddress.MaxRows : CellAddress.MaxColumns;
        if (first < 1 || last < first || last > limit)
            throw new ArgumentOutOfRangeException(nameof(first), $"Give 1-based first and last {(rows ? "rows" : "columns")} with first <= last <= {limit}.");
        protection.Format();
        if (context.Workbook is not { } workbook) return false;
        var sheet = workbook.Sheets[context.SheetIndex];
        var groups = rows ? sheet.RowGroups : sheet.ColumnGroups;
        var level = groups.Count(group => group.First <= first - 1 && group.Last >= last - 1) + 1;
        groups.Add(new OutlineGroup { First = first - 1, Last = last - 1, Level = level });
        context.RequestRefresh();
        return true;
    }, done => done));

    private string Lines(int first, int count, bool row)
    {
        var (start, end) = Span(first, count, row ? CellAddress.MaxRows : CellAddress.MaxColumns);
        if (context.Workbook is not { } workbook) return "[]";
        var layout = workbook.Sheets[context.SheetIndex].Layout;
        var lines = new JsonArray();
        for (var index = start; index <= end; index++)
        {
            var size = row ? layout.RowHeight(index) : layout.ColumnWidth(index);
            lines.Add(new JsonObject
            {
                [row ? "Row" : "Column"] = index + 1,
                ["Millimetres"] = Math.Round(size.ToCentimeters() * 10, 2),
                ["Hidden"] = row ? layout.IsRowHidden(index) : layout.IsColumnHidden(index),
                ["Filtered"] = row && layout.IsRowFiltered(index),
                ["ManualHeight"] = row ? layout.IsRowHeightManual(index) : null,
            });
        }
        return lines.ToJsonString();
    }

    private (int Start, int End) Span(int first, int count, int limit)
    {
        if (first < 1 || first > limit) throw new ArgumentOutOfRangeException(nameof(first), first, $"Indexes go from 1 to {limit}.");
        if (count < 1 || count > MaximumSpan) throw new ArgumentOutOfRangeException(nameof(count), count, $"Give a count from 1 to {MaximumSpan}.");
        return (first - 1, Math.Min(limit, first - 1 + count) - 1);
    }

    private bool Covers(DataValidation validation, CellAddress address) => validation.Range.Contains(address);
}
