using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Book = PulseOffice.Sheets.Workbook;
using ModelCell = PulseOffice.Sheets.Cell;
using OutlineGroup = PulseOffice.Sheets.OutlineGroup;
using Sheet = PulseOffice.Sheets.Worksheet;
using XlsxCell = DocumentFormat.OpenXml.Spreadsheet.Cell;
using XlsxCellValue = DocumentFormat.OpenXml.Spreadsheet.CellValue;
using CellValue = PulseOffice.Sheets.Values.CellValue;

namespace PulseOffice.Formats.OpenXml;

internal abstract class WorksheetSection
{
    public abstract void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context);

    protected void Append(WorksheetPart part, OpenXmlElement? element)
    {
        if (element is not null) part.Worksheet!.AppendChild(element);
    }
}

internal sealed class SheetPropertiesSection : WorksheetSection
{
    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context)
    {
        var properties = new SheetProperties();
        if (sheet.TabColorHex?.TrimStart('#') is { Length: 6 } colour && colour.All(char.IsAsciiHexDigit))
            properties.Append(new TabColor { Rgb = "FF" + colour.ToUpperInvariant() });
        if (sheet.OutlineSummary != OutlineSummary.Default)
            properties.Append(new OutlineProperties
            {
                SummaryBelow = sheet.OutlineSummary.Below ? null : false,
                SummaryRight = sheet.OutlineSummary.Right ? null : false,
            });
        if (context.Workbook.PageStyles.For(sheet).Setup.FitsToPages)
            properties.Append(new PageSetupProperties { FitToPage = true });
        if (properties.HasChildren) Append(part, properties);
    }
}

internal sealed class SheetViewSection : WorksheetSection
{
    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context)
    {
        var zoomed = Math.Abs(sheet.Zoom - 1) > 0.001;
        var workbook = context.Workbook;
        var active = workbook.Sheets.Count > 0 && ReferenceEquals(workbook.Sheets[workbook.ActiveSheetIndex()], sheet);
        var cursor = sheet.Cursor;
        if (!active && cursor.IsOrigin && !sheet.RightToLeft && !sheet.Frozen.IsFrozen && !zoomed && sheet.ShowGridLines && !sheet.ShowFormulas && sheet.ShowHeaders) return;
        var view = new SheetView
        {
            TabSelected = active ? true : null,
            WorkbookViewId = 0,
            RightToLeft = sheet.RightToLeft ? true : null,
            ShowGridLines = sheet.ShowGridLines ? null : false,
            ShowFormulas = sheet.ShowFormulas ? true : null,
            ShowRowColHeaders = sheet.ShowHeaders ? null : false,
            ZoomScale = zoomed ? (uint)Math.Round(sheet.Zoom * 100) : null,
        };
        PaneValues? activePane = null;
        if (sheet.Frozen.IsFrozen)
        {
            var (rows, columns) = (sheet.Frozen.Rows, sheet.Frozen.Columns);
            activePane = rows > 0 && columns > 0 ? PaneValues.BottomRight : rows > 0 ? PaneValues.BottomLeft : PaneValues.TopRight;
            view.Append(new Pane
            {
                HorizontalSplit = columns > 0 ? columns : null,
                VerticalSplit = rows > 0 ? rows : null,
                TopLeftCell = new CellAddress(Math.Max(rows, cursor.TopLeft.Row), Math.Max(columns, cursor.TopLeft.Column)).ToA1(),
                ActivePane = activePane.Value,
                State = PaneStateValues.Frozen,
            });
        }
        else if (cursor.TopLeft != CellAddress.First)
            view.TopLeftCell = cursor.TopLeft.ToA1();
        if (cursor.Others.Count > 0 || cursor.Active != CellAddress.First || !cursor.Selection.IsSingleCell || cursor.Selection.Start != cursor.Active)
            view.Append(new Selection
            {
                Pane = activePane is { } pane ? new EnumValue<PaneValues>(pane) : null,
                ActiveCell = cursor.Active.ToA1(),
                ActiveCellId = cursor.Others.Count > 0 ? (uint)cursor.Others.Count : null,
                SequenceOfReferences = new ListValue<StringValue> { InnerText = string.Join(' ', cursor.Areas) },
            });
        Append(part, new SheetViews(view));
    }
}

internal sealed class SheetFormatSection : WorksheetSection
{
    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context) =>
        Append(part, new SheetFormatProperties
        {
            DefaultRowHeight = Math.Round(sheet.Layout.DefaultRowHeight.ToPoints(), 2),
            CustomHeight = sheet.Layout.DefaultRowHeightManual ? true : null,
            ZeroHeight = new XlsxHiddenRowTail().Start(sheet) is null ? null : true,
            DefaultColumnWidth = context.Columns.ToCharacters(sheet.Layout.DefaultColumnWidth),
            OutlineLevelRow = context.Outlines.Deepest(sheet.RowGroups),
            OutlineLevelColumn = context.Outlines.Deepest(sheet.ColumnGroups),
        });
}

internal sealed class ColumnsSection : WorksheetSection
{
    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context)
    {
        var widths = sheet.Layout.ColumnWidths;
        var collapsed = context.Outlines.CollapsedSummaries(sheet.ColumnGroups, sheet.OutlineSummary.Right).ToHashSet();
        var indexes = widths.Keys
            .Concat(sheet.ColumnGroups.SelectMany(group => Enumerable.Range(group.First, group.Count)))
            .Concat(sheet.Layout.ColumnStyles.Keys)
            .Concat(collapsed)
            .Distinct().Order().ToList();
        if (indexes.Count == 0) return;

        var columns = new Columns();
        Column? previous = null;
        var previousIndex = -2;
        foreach (var index in indexes)
        {
            var column = new Column { Min = (uint)(index + 1), Max = (uint)(index + 1) };
            if (widths.TryGetValue(index, out var width) && width.Value > 0)
            {
                column.Width = context.Columns.ToCharacters(width);
                column.CustomWidth = true;
            }
            if (context.Outlines.Of(sheet.ColumnGroups, index) is { } outline)
            {
                column.OutlineLevel = outline.Level;
                if (outline.Hidden) column.Hidden = true;
            }
            if (collapsed.Contains(index)) column.Collapsed = true;
            if (widths.TryGetValue(index, out var hidden) && hidden.Value == 0) column.Hidden = true;
            if (sheet.Layout.ColumnStyle(index) is { } styleId)
            {
                column.Style = context.Styles.StyleIndexOf(styleId, context.Workbook);
                column.Width ??= context.Columns.ToCharacters(sheet.Layout.DefaultColumnWidth);
            }

            if (previous is not null && previousIndex == index - 1 && SameAs(previous, column))
                previous.Max = (uint)(index + 1);
            else
            {
                columns.AppendChild(column);
                previous = column;
            }
            previousIndex = index;
        }
        Append(part, columns);
    }

    private bool SameAs(Column left, Column right) =>
        left.Width?.Value == right.Width?.Value && left.CustomWidth?.Value == right.CustomWidth?.Value
        && left.Hidden?.Value == right.Hidden?.Value && left.OutlineLevel?.Value == right.OutlineLevel?.Value
        && left.Style?.Value == right.Style?.Value && left.Collapsed?.Value == right.Collapsed?.Value;
}

internal sealed class SheetDataSection(XlsxDataTableWriter dataTables, IOpenXmlCharacterGuard characters) : WorksheetSection
{
    private readonly XlsxHiddenRowTail _tail = new();
    private readonly IOpenXmlCharacterGuard _characters = characters;

    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context) => Append(part, new SheetData());

    public void Stream(WorksheetPart part, Sheet sheet, XlsxWriteContext context)
    {
        if (part.UnloadRootElement() is not DocumentFormat.OpenXml.Spreadsheet.Worksheet worksheet) return;

        _characters.Clean(worksheet);
        using var writer = OpenXmlWriter.Create(part);
        writer.WriteStartDocument();
        writer.WriteStartElement(worksheet, worksheet.GetAttributes(), worksheet.NamespaceDeclarations);
        foreach (var child in worksheet.ChildElements)
        {
            if (child is not SheetData)
            {
                writer.WriteElement(child);
                continue;
            }

            writer.WriteStartElement(new SheetData());
            foreach (var row in Rows(sheet, context))
            {
                _characters.Clean(row);
                writer.WriteElement(row);
            }
            writer.WriteEndElement();
        }
        writer.WriteEndElement();
    }

    private IEnumerable<Row> Rows(Sheet sheet, XlsxWriteContext context)
    {
        var cells = new CellRowIndex(sheet.CellAddresses);
        var tables = dataTables.Plan(sheet);
        var sheetIndex = context.Workbook.IndexOf(sheet);
        var tail = _tail.Start(sheet);
        var collapsed = context.Outlines.CollapsedSummaries(sheet.RowGroups, sheet.OutlineSummary.Below).ToHashSet();
        var rows = cells.Rows
            .Concat(_tail.WrittenHeightRows(sheet, tail))
            .Concat(sheet.Layout.AutomaticRowHeights.Keys)
            .Concat(sheet.Layout.OptimalRows)
            .Concat(sheet.Layout.RowStyles.Keys)
            .Concat(BlockRows(sheet.Layout.StyleBlocks))
            .Concat(sheet.RowGroups.SelectMany(group => Enumerable.Range(group.First, group.Count)))
            .Concat(collapsed)
            .Distinct()
            .Order();

        foreach (var index in rows)
        {
            var row = new Row { RowIndex = (uint)(index + 1) };
            if (context.Outlines.Of(sheet.RowGroups, index) is { } outline)
            {
                row.OutlineLevel = outline.Level;
                if (outline.Hidden) row.Hidden = true;
            }
            if (collapsed.Contains(index)) row.Collapsed = true;

            if (sheet.Layout.RowHeights.TryGetValue(index, out var height))
            {
                if (height.Value <= 0)
                {
                    row.Hidden = true;
                    if (sheet.Layout.HiddenRowSize(index) is { } kept)
                    {
                        row.CustomHeight = true;
                        row.Height = kept.ToPoints();
                    }
                    else if (sheet.Layout.AutomaticRowHeights.TryGetValue(index, out var hiddenAutomatic))
                        row.Height = hiddenAutomatic.ToPoints();
                }
                else
                {
                    row.CustomHeight = true;
                    row.Height = height.ToPoints();
                }
            }
            else if (sheet.Layout.AutomaticRowHeights.TryGetValue(index, out var automatic))
                row.Height = automatic.ToPoints();
            else if (sheet.Layout.OptimalRows.Contains(index))
                row.Height = sheet.Layout.DefaultRowHeight.ToPoints();
            else if (sheet.Layout.DefaultRowHeightManual)
            {
                row.CustomHeight = true;
                row.Height = sheet.Layout.DefaultRowHeight.ToPoints();
            }

            if (sheet.Layout.RowStyle(index) is { } rowStyle)
            {
                row.StyleIndex = context.Styles.StyleIndexOf(rowStyle, context.Workbook);
                row.CustomFormat = true;
            }

            var crossings = sheet.Layout.StyleBlocks.IsEmpty ? [] : sheet.Layout.StyleBlocks.RowRuns(index);
            foreach (var column in Columns(cells.Columns(index) ?? [], crossings))
            {
                var address = new CellAddress(index, column);
                if (sheet.TryGetCell(address, out var cell))
                    row.AppendChild(Cell(address, sheetIndex, cell with { StyleId = sheet.StyleIdAt(address) }, context, tables));
                else
                    row.AppendChild(new XlsxCell { CellReference = address.ToA1(), StyleIndex = context.Styles.StyleIndexOf(sheet.StyleIdAt(address), context.Workbook) });
            }
            yield return row;
        }
    }

    private IEnumerable<int> BlockRows(StyleBlocks blocks) =>
        blocks.All.SelectMany(block => Enumerable.Range(block.FirstRow, block.LastRow - block.FirstRow + 1));

    private IEnumerable<int> Columns(IReadOnlyList<int> stored, IReadOnlyList<IndexRun<int>> crossings)
    {
        if (crossings.Count == 0) return stored;

        return stored.Concat(crossings.SelectMany(run => Enumerable.Range(run.First, run.Last - run.First + 1))).Distinct().Order();
    }

    private XlsxCell Cell(CellAddress address, int sheetIndex, ModelCell source, XlsxWriteContext context, XlsxDataTablePlan tables)
    {
        var workbook = context.Workbook;
        var style = workbook.Styles.Get(source.StyleId);
        var inferred = source.HasFormula && style.NumberFormatId == 0 ? source.InferredFormatId : 0;
        if (inferred != 0) style = style with { NumberFormatId = inferred };
        var formatCode = style.NumberFormatId >= PulseOffice.Sheets.Formatting.NumberFormatCatalog.FirstCustomId
            ? workbook.NumberFormats.Get(style.NumberFormatId).Code
            : null;

        var cell = new XlsxCell { CellReference = address.ToA1(), StyleIndex = context.Styles.Map(source.StyleId, style, formatCode, source.StyleName, inferred) };
        if (source.HasFormula && tables.Covers(address, out var table))
        {
            if (table is not null) cell.CellFormula = table;
        }
        else if (context.UnreadableFormulas.Holds(source))
        {
            context.UnreadableFormulas.Write(cell, source.Formula!);
            return cell;
        }
        else if (source.HasFormula)
        {
            cell.CellFormula = new CellFormula(new XlsxFormulaSyntax().ToOpenXml(context.Formula(source.Formula!, sheetIndex, address)));
            if (source.IsArrayAnchor && source.ArrayFormulaRange is { } array)
            {
                cell.CellFormula.FormulaType = CellFormulaValues.Array;
                cell.CellFormula.Reference = $"{array.Start.ToA1()}:{array.End.ToA1()}";
            }
            else if (!source.ImplicitIntersection && (source.SpillRange is not null || source.UsesArrays))
            {
                var spill = source.SpillRange ?? CellRange.Single(address);
                cell.CellFormula.FormulaType = CellFormulaValues.Array;
                cell.CellFormula.Reference = $"{spill.Start.ToA1()}:{spill.End.ToA1()}";
                cell.CellMetaIndex = XlsxDynamicArrays.CellMetadataIndex;
                context.UsesDynamicArrays = true;
            }
        }
        else if (source.Value.Kind == ValueKind.Error && !source.IsPartOfArrayFormula && context.Cells.IsFormulaLiteral(source.Value.Error))
            cell.CellFormula = new CellFormula(source.Value.ErrorText);
        context.Cells.WriteValue(cell, context.ExcelValue(source.Value, source.HasFormula, style.NumberFormatId), context.Strings);
        return cell;
    }
}

internal sealed class ElementSection(Func<Sheet, XlsxWriteContext, OpenXmlElement?> build) : WorksheetSection
{
    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context) => Append(part, build(sheet, context));
}

internal sealed class ElementsSection(Func<Sheet, XlsxWriteContext, IEnumerable<OpenXmlElement>> build) : WorksheetSection
{
    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context)
    {
        foreach (var element in build(sheet, context)) Append(part, element);
    }
}

internal sealed class PartSection(Action<WorksheetPart, Sheet, XlsxWriteContext> write) : WorksheetSection
{
    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context) => write(part, sheet, context);
}

internal sealed class MergesSection : WorksheetSection
{
    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context)
    {
        if (sheet.Merges.Count == 0) return;
        Append(part, new MergeCells(sheet.Merges.All.Select(region => new MergeCell { Reference = region.ToString() })) { Count = (uint)sheet.Merges.Count });
    }
}

internal sealed class HyperlinksSection : WorksheetSection
{
    private readonly XlsxLinkSyntax _links = new();

    public override void Write(WorksheetPart part, Sheet sheet, XlsxWriteContext context)
    {
        var linked = sheet.NonEmptyCells().Where(pair => pair.Value.Hyperlink is { Length: > 0 }).ToList();
        if (linked.Count == 0) return;

        var hyperlinks = new Hyperlinks();
        foreach (var (address, cell) in linked)
        {
            var link = cell.Hyperlink!;
            if (_links.IsInternal(link))
                hyperlinks.AppendChild(new Hyperlink { Reference = address.ToA1(), Location = _links.ToLocation(link), Display = Shown(cell, link), Tooltip = cell.HyperlinkTip });
            else if (_links.External(link) is { } uri)
                hyperlinks.AppendChild(new Hyperlink { Reference = address.ToA1(), Id = part.AddHyperlinkRelationship(uri, true).Id, Display = Shown(cell, link), Tooltip = cell.HyperlinkTip });
        }
        Append(part, hyperlinks);
    }

    private string Shown(Sheets.Cell cell, string link) =>
        cell.Value.Kind == Sheets.Values.ValueKind.Text && cell.Value.AsText() is { Length: > 0 } text ? text : link;
}
