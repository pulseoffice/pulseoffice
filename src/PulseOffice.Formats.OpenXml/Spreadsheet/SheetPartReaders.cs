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

internal sealed class XlsxReadContext(Book workbook, IReadOnlyList<string> strings, IReadOnlyList<int> styleMap, IReadOnlyList<string?> styleNames, Stylesheet? stylesheet, List<Diagnostic> diagnostics)
{
    public Book Workbook => workbook;
    public IReadOnlyList<string> Strings => strings;
    public IReadOnlyList<int> StyleMap => styleMap;
    public IReadOnlyList<string?> StyleNames => styleNames;
    public Stylesheet? Stylesheet => stylesheet;
    public List<Diagnostic> Diagnostics => diagnostics;
    public XlsxCellCodec Cells { get; } = new();
    public OutlineLevels Outlines { get; } = new();
    public XlsxColumnMetrics Columns { get; } = new XlsxColumnMetricsFactory().For(stylesheet);
    public ConstantFormulas Constants { get; } = new();
    public XlsxValidationListSheet ValidationLists { get; } = new();
    public XlsxTableCatalog Tables { get; } = new();
    public IReadOnlySet<uint> DynamicArrays { get; init; } = new HashSet<uint>();
}

internal interface IXlsxSheetPartReader
{
    void Read(WorksheetPart part, Sheet sheet, XlsxReadContext context);
}

internal sealed class SharedFormulaTable(PulseOffice.Sheets.Engine.Operations.FormulaTranslator translator)
{
    private readonly Dictionary<uint, (CellAddress Anchor, string Formula)> _masters = [];

    public string? Resolve(CellFormula? element, CellAddress address, string? own)
    {
        if (element?.FormulaType?.Value != CellFormulaValues.Shared || element.SharedIndex?.Value is not { } index) return own;
        if (own is not null)
        {
            _masters.TryAdd(index, (address, own));
            return own;
        }
        if (!_masters.TryGetValue(index, out var master)) return null;
        return translator.Translate(master.Formula, address.Row - master.Anchor.Row, address.Column - master.Anchor.Column) ?? master.Formula;
    }
}

internal sealed record XlsxDataTable(CellRange Range, bool TwoDimensional, bool RowInput, string First, string? Second);

internal sealed class XlsxDataTables(XlsxFormulaSyntax formulas)
{
    private readonly List<XlsxDataTable> _tables = [];
    private readonly OccupiedCells _occupied = new();

    public void Collect(CellFormula? element, CellAddress address)
    {
        if (element?.FormulaType?.Value != CellFormulaValues.DataTable) return;
        if (element.Reference?.Value is not { } reference || !CellRange.TryParseA1(reference, out var range) || range.Start != address) return;
        if (element.R1?.Value is not { Length: > 0 } first || range.Start.Row == 0 || range.Start.Column == 0) return;
        var twoDimensional = element.DataTable2D?.Value == true;
        if (twoDimensional && element.R2?.Value is not { Length: > 0 }) return;
        _tables.Add(new XlsxDataTable(range, twoDimensional, element.DataTableRow?.Value == true, Absolute(first), element.R2?.Value is { } second ? Absolute(second) : null));
    }

    public void Apply(Sheet target)
    {
        foreach (var table in _tables)
            foreach (var address in _occupied.Clip(table.Range, target).Cells())
                target[address] = target[address] with { Formula = formulas.ToInternal(Operation(table, address)) };
    }

    private string Operation(XlsxDataTable table, CellAddress cell)
    {
        var top = table.Range.Start.Row - 1;
        var left = table.Range.Start.Column - 1;
        var column = CellAddress.ColumnName(cell.Column);
        var leftColumn = CellAddress.ColumnName(left);
        var row = (cell.Row + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var topRow = (top + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (table.TwoDimensional)
            return $"MULTIPLE.OPERATIONS(${leftColumn}${topRow},{table.Second},${leftColumn}{row},{table.First},{column}${topRow})";
        return table.RowInput
            ? $"MULTIPLE.OPERATIONS(${leftColumn}{row},{table.First},{column}${topRow})"
            : $"MULTIPLE.OPERATIONS({column}${topRow},{table.First},${leftColumn}{row})";
    }

    private string Absolute(string reference) =>
        CellAddress.TryParseA1(reference.Replace("$", string.Empty, StringComparison.Ordinal), out var address) ? address.ToA1(true, true) : reference;
}

internal sealed class SheetCellsState(SharedFormulaTable shared)
{
    public XlsxDataTables DataTables { get; } = new(new XlsxFormulaSyntax());

    public Dictionary<int, byte> RowLevels { get; } = [];

    public HashSet<CellRange> Arrays { get; } = [];

    public HashSet<CellRange> Spills { get; } = [];

    public SharedFormulaTable Shared => shared;

    public int LastRow { get; set; } = -1;

    public List<int> ListedRows { get; } = [];
}

internal sealed class SheetDataReader(OoxmlAttributeSanitizer sanitizer) : IXlsxSheetPartReader
{
    private const double MaximumRowPoints = 409;
    private const double MaximumColumnCharacters = 255;
    private const byte MaximumOutlineLevel = 7;

    private readonly OccupiedCells _occupied = new();

    public void Read(WorksheetPart part, Sheet target, XlsxReadContext context)
    {
        var columnLevels = new Dictionary<int, byte>();
        var state = new SheetCellsState(new SharedFormulaTable(new PulseOffice.Sheets.Engine.Operations.FormulaTranslator()));
        var worksheet = new DocumentFormat.OpenXml.Spreadsheet.Worksheet();
        var laidOut = false;

        using (var reader = OpenXmlReader.Create(part))
        {
            if (!reader.Read() || reader.ElementType != typeof(DocumentFormat.OpenXml.Spreadsheet.Worksheet)) return;
            foreach (var declaration in reader.NamespaceDeclarations) worksheet.AddNamespaceDeclaration(declaration.Key, declaration.Value);
            worksheet.SetAttributes(reader.Attributes);

            if (reader.ReadFirstChild())
            {
                do
                {
                    if (!reader.IsStartElement) continue;
                    if (reader.ElementType != typeof(SheetData))
                    {
                        var child = reader.LoadCurrentElement();
                        if (child is null) continue;
                        sanitizer.SanitizeTree(child);
                        worksheet.AppendChild(child);
                        continue;
                    }

                    Layout(worksheet, target, columnLevels, context);
                    laidOut = true;
                    worksheet.AppendChild(new SheetData());
                    if (!reader.ReadFirstChild()) continue;
                    do
                    {
                        if (reader.IsStartElement && reader.ElementType == typeof(Row) && reader.LoadCurrentElement() is Row row)
                            ReadRow(row, target, state, context);
                    }
                    while (reader.ReadNextSibling());
                }
                while (reader.ReadNextSibling());
            }
        }

        if (!laidOut) Layout(worksheet, target, columnLevels, context);
        var light = new DocumentFormat.OpenXml.Spreadsheet.Worksheet(worksheet.OuterXml);
        sanitizer.SanitizeTree(light);
        part.Worksheet = light;

        state.DataTables.Apply(target);
        foreach (var array in state.Arrays.Where(array => !state.Spills.Contains(array)))
            foreach (var member in Occupied(array, target))
                target[member] = target[member] with { ArrayFormulaRange = array, IsArrayAnchor = member == array.Start, ImplicitIntersection = false };
        foreach (var spill in state.Spills)
            foreach (var member in Occupied(spill, target))
                target[member] = member == spill.Start
                    ? target[member] with { SpillRange = spill.CellCount > 1 ? spill : null, ImplicitIntersection = false, UsesArrays = true }
                    : target[member] with { IsSpilled = !target[member].HasFormula };

        if (worksheet.GetFirstChild<SheetFormatProperties>()?.ZeroHeight?.Value == true) new XlsxHiddenRowTail().HideUnlisted(target, state.ListedRows);
        context.Outlines.Rebuild(state.RowLevels, target.RowGroups, target.Layout.IsRowHidden);
        context.Outlines.Rebuild(columnLevels, target.ColumnGroups, target.Layout.IsColumnHidden);
    }

    private IEnumerable<CellAddress> Occupied(CellRange range, Sheet target) => _occupied.Clip(range, target).Cells();

    private void Layout(DocumentFormat.OpenXml.Spreadsheet.Worksheet worksheet, Sheet target, Dictionary<int, byte> columnLevels, XlsxReadContext context)
    {
        Defaults(worksheet, target, context);
        Columns(worksheet, target, columnLevels, context);
    }

    private readonly XlsxUnreadableFormulas _unreadable = new();

    private void ReadRow(Row row, Sheet target, SheetCellsState state, XlsxReadContext context)
    {
        var rowIndex = uint.TryParse(row.RowIndex?.InnerText, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var explicitRow) && explicitRow > 0 ? (int)Math.Min(explicitRow, (uint)CellAddress.MaxRows + 1) - 1 : state.LastRow + 1;
        if (rowIndex < 0 || rowIndex >= CellAddress.MaxRows) return;
        state.LastRow = rowIndex;
        state.ListedRows.Add(rowIndex);
        try
        {
            ReadCells(row, rowIndex, target, state, context);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException or InvalidOperationException)
        {
            sanitizer.SanitizeTree(row);
            ReadCells(row, rowIndex, target, state, context);
        }
    }

    private void ReadCells(Row row, int rowIndex, Sheet target, SheetCellsState state, XlsxReadContext context)
    {
        var arrays = state.Arrays;
        var spills = state.Spills;
        RowLayout(row, rowIndex, target, state.RowLevels, context);
        var column = -1;
        foreach (var cell in row.Elements<XlsxCell>())
        {
            CellAddress address;
            if (cell.CellReference?.Value is not { } reference)
                address = new CellAddress(rowIndex, column + 1);
            else if (!CellAddress.TryParseA1(reference, out address))
            {
                context.Diagnostics.Add(Diagnostic.Warning("XLSX041", $"Invalid reference: '{reference}'.").With(reference));
                continue;
            }
            if (!address.IsValid) continue;
            column = address.Column;

            var styleIndex = (int)(cell.StyleIndex?.Value ?? 0);
            var value = context.Cells.ReadValue(cell, context.Strings);
            if (Crossing(row, cell, value, styleIndex, address, target, context)) continue;
            var own = cell.CellFormula?.Text is { Length: > 0 } text ? new XlsxFormulaSyntax().ToInternal(text) : null;
            var formula = state.Shared.Resolve(cell.CellFormula, address, own) ?? _unreadable.Read(cell);
            state.DataTables.Collect(cell.CellFormula, address);
            target[address] = new ModelCell
            {
                Value = value,
                StyleId = styleIndex >= 0 && styleIndex < context.StyleMap.Count ? context.StyleMap[styleIndex] : 0,
                ExplicitStyle = true,
                StyleName = styleIndex >= 0 && styleIndex < context.StyleNames.Count ? context.StyleNames[styleIndex] : null,
                Formula = context.Constants.IsConstant(value, formula) ? null : formula,
                IsForeignFormula = own is not null && _unreadable.Misreads(own),
                ImplicitIntersection = formula is not null && !(cell.CellMetaIndex?.Value is { } dynamicIndex && context.DynamicArrays.Contains(dynamicIndex)),
            };
            if (cell.CellFormula?.FormulaType?.Value == CellFormulaValues.Array
                && cell.CellFormula.Reference?.Value is { } arrayReference
                && CellRange.TryParseA1(arrayReference, out var array)
                && array.Start == address
                && arrays.Add(array))
            {
                if (cell.CellMetaIndex?.Value is { } spillIndex && context.DynamicArrays.Contains(spillIndex)) spills.Add(array);
            }
        }
    }

    private bool Crossing(Row row, XlsxCell cell, CellValue value, int styleIndex, CellAddress address, Sheet target, XlsxReadContext context)
    {
        if (row.CustomFormat?.Value != true || row.StyleIndex is null || !value.IsEmpty || cell.CellFormula is not null
            || (styleIndex >= 0 && styleIndex < context.StyleNames.Count && context.StyleNames[styleIndex] is not null)
            || target.TryGetCell(address, out _))
            return false;

        var styleId = StyleOf(styleIndex, context);
        if (target.Layout.Styles.LineStyleAt(address) != styleId) target.Layout.SetStyleBlock(CellRange.Single(address), styleId);
        return true;
    }

    private void Defaults(DocumentFormat.OpenXml.Spreadsheet.Worksheet worksheet, Sheet target, XlsxReadContext context)
    {
        if (worksheet.GetFirstChild<SheetFormatProperties>() is not { } format)
        {
            target.Layout.DefaultColumnWidth = context.Columns.FromCharacters(8.43);
            return;
        }

        if (format.DefaultRowHeight?.Value is { } height && height > 0) target.Layout.DefaultRowHeight = Twip.FromPoints(Math.Min(height, MaximumRowPoints));
        target.Layout.DefaultRowHeightManual = format.CustomHeight?.Value == true;
        target.Layout.DefaultColumnWidth = format.DefaultColumnWidth?.Value is { } width && width > 0
            ? context.Columns.FromCharacters(Math.Min(width, MaximumColumnCharacters))
            : context.Columns.FromCharacters(Math.Min(format.BaseColumnWidth?.Value ?? 8, MaximumColumnCharacters) + 0.43);
    }

    private int StyleOf(int styleIndex, XlsxReadContext context) =>
        styleIndex >= 0 && styleIndex < context.StyleMap.Count ? context.StyleMap[styleIndex] : 0;

    private void Columns(DocumentFormat.OpenXml.Spreadsheet.Worksheet worksheet, Sheet target, Dictionary<int, byte> levels, XlsxReadContext context)
    {
        if (worksheet.GetFirstChild<Columns>() is not { } columns) return;

        var free = 0L;
        foreach (var column in columns.Elements<Column>().OrderBy(column => column.Min?.Value ?? 1))
        {
            var first = (int)Math.Max(free, (long)(column.Min?.Value ?? 1) - 1);
            var last = (int)Math.Min(column.Max?.Value ?? 1, (uint)CellAddress.MaxColumns) - 1;
            free = Math.Max(free, (long)last + 1);
            for (var index = first; index <= last && index >= 0; index++)
            {
                if (column.OutlineLevel?.Value is { } outline && outline > 0) levels[index] = Math.Min(outline, MaximumOutlineLevel);
                if (column.Style?.Value is { } styleIndex && index < CellAddress.MaxColumns)
                    target.Layout.SetColumnStyle(index, StyleOf((int)styleIndex, context));
                if (column.Hidden?.Value == true)
                {
                    target.Layout.SetColumnWidth(index, Twip.Zero);
                    continue;
                }
                if (column.Width?.Value is { } read && read > 0 && Math.Min(read, MaximumColumnCharacters) is var width
                    && (column.CustomWidth?.Value == true || Math.Abs(context.Columns.FromCharacters(width).Value - target.Layout.DefaultColumnWidth.Value) > 20))
                    target.Layout.SetColumnWidth(index, context.Columns.FromCharacters(width));
            }
        }
    }

    private void RowLayout(Row row, int index, Sheet target, Dictionary<int, byte> levels, XlsxReadContext context)
    {
        if (row.Height?.Value is { } read && read > 0 && Math.Min(read, MaximumRowPoints) is var height && row.CustomHeight?.Value == true)
        {
            if (!target.Layout.DefaultRowHeightManual || Twip.FromPoints(height) != target.Layout.DefaultRowHeight)
                target.Layout.SetRowHeight(index, Twip.FromPoints(height));
        }
        else if (row.Height?.Value is { } automatic && automatic > 0) target.Layout.SetAutomaticRowHeight(index, Twip.FromPoints(Math.Min(automatic, MaximumRowPoints)));
        if (row.Hidden?.Value == true) target.Layout.HideRow(index);

        if (row.OutlineLevel?.Value is { } level && level > 0) levels[index] = Math.Min(level, MaximumOutlineLevel);

        if (row.CustomFormat?.Value == true && row.StyleIndex?.Value is { } styleIndex)
            target.Layout.SetRowStyle(index, StyleOf((int)styleIndex, context));
    }
}

internal sealed class HyperlinksReader : IXlsxSheetPartReader
{
    private readonly XlsxLinkSyntax _links = new();
    private readonly HyperlinkTargets _targets = new();

    public void Read(WorksheetPart part, Sheet sheet, XlsxReadContext context)
    {
        if (part.Worksheet?.GetFirstChild<Hyperlinks>() is not { } hyperlinks) return;

        foreach (var hyperlink in hyperlinks.Elements<Hyperlink>())
        {
            if (hyperlink.Reference?.Value is not { } reference || !CellRange.TryParseA1(reference, out var area)) continue;

            var target = hyperlink.Id?.Value is { } id
                ? _targets.Of(part, id)
                : hyperlink.Location?.Value is { } location ? _links.FromLocation(location) : null;
            if (target is null) continue;

            IEnumerable<CellAddress> cells = area.CellCount <= MaximumLinkedCells ? area.Cells() : [area.Start];
            var tip = hyperlink.Tooltip?.Value is { Length: > 0 } tooltip ? tooltip : null;
            foreach (var address in cells) sheet[address] = sheet[address] with { Hyperlink = target, HyperlinkTip = tip };
        }
    }

    private const int MaximumLinkedCells = 10_000;
}

internal sealed class SheetPartReader(Action<WorksheetPart, Sheet, XlsxReadContext> read) : IXlsxSheetPartReader
{
    public void Read(WorksheetPart part, Sheet sheet, XlsxReadContext context) => read(part, sheet, context);
}
