using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.Values;
using CellValue = PulseOffice.Sheets.Values.CellValue;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using Workbook = PulseOffice.Sheets.Workbook;
using Worksheet = PulseOffice.Sheets.Worksheet;

namespace PulseOffice.Formats.OpenXml;

public sealed class XlsxPivotMapper
{
    private readonly OccupiedCells _occupied = new();
    private readonly OoxmlTextEscape _escape = new();
    private readonly XlsxPivotExternalSources _external = new();
    private readonly XlsxPivotAxisReader _axes = new();
    private readonly XlsxPivotLevelNotes _notes = new();
    private readonly XlsxPivotGroupWriter _groupWriter = new();
    private readonly XlsxPivotItemsWriter _items = new();
    private readonly XlsxPivotFilters _filters = new();
    private readonly XlsxPivotNumberFormats _formats = new();
    private readonly XlsxPivotCalculatedFields _calculated = new();
    private readonly XlsxPivotValueFunctions _functions = new();
    private PulseOffice.Sheets.CalculationSettings _calendar = PulseOffice.Sheets.CalculationSettings.Default;
    private const int DataLayoutField = -2;
    private const string CachedDateFormat = "yyyy-mm-dd";


    private const string DataFieldExtensionUri = "{E15A36E0-9728-4e99-A89B-3F7291B0FE68}";

    public bool Describes(PivotField field)
    {
        ArgumentNullException.ThrowIfNull(field);

        if (field.IsCalculated && field.Area is not (PivotArea.Value or PivotArea.Unused)) return false;
        if (field.Area == PivotArea.Value)
            return _functions.Aggregations.ContainsKey(field.Aggregation)
                && (field.DisplayMode == ValueDisplayMode.Normal || _functions.DisplayModes.ContainsKey(field.DisplayMode) || _functions.ExtendedModes.ContainsKey(field.DisplayMode));
        return !field.IsGrouped;
    }

    public bool Describes(PivotField field, IEnumerable<CellValue> sourceValues)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(sourceValues);
        if (field.Area is PivotArea.Value || field.IsCalculated || Describes(field)) return Describes(field);
        return _groupWriter.CanWrite(field, sourceValues);
    }

    public XlsxWrittenPivots Write(WorkbookPart workbookPart, Workbook workbook, IReadOnlyDictionary<Worksheet, WorksheetPart> parts, XlsxStyleMapper? styles = null, Func<string, bool>? writesTable = null)
    {
        ArgumentNullException.ThrowIfNull(workbookPart);
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(parts);
        _calendar = workbook.Calculation;

        var written = new XlsxWrittenPivots();
        var caches = new PivotCaches();
        var cacheId = 1u;
        var formats = new PivotFormatTarget(workbook.NumberFormats, styles);
        var slicedFields = new XlsxPivotSlicedFields(workbook);

        var writable = workbook.Pivots.Where(pivot => (pivot.IsExternal || workbook.FindSheet(pivot.SourceSheet) is not null)
            && workbook.FindSheet(pivot.DestinationSheet) is { } destination && parts.ContainsKey(destination)).ToList();
        foreach (var bucket in new XlsxPivotCachePlan(_groupWriter, slicedFields).Buckets(workbook, writable))
        {
            var pivot = bucket[0];
            var source = pivot.IsExternal ? null : workbook.FindSheet(pivot.SourceSheet);
            var columns = source is null ? CachedColumns(pivot) : Columns(workbook, source, pivot);
            var shown = bucket.SelectMany(slicedFields.ShownIn).ToList();
            foreach (var field in shown)
                if (IndexOf(field, columns) is var at and >= 0) columns[at].IsAxis = true;
            var groups = _groupWriter.Plan(shown, columns.Count, field => IndexOf(field, columns), index => columns[index].Values, _calendar);
            var cachePart = workbookPart.AddNewPart<PivotTableCacheDefinitionPart>();
            var saved = columns.Count > 0 && columns[0].Values.Count > 0;
            var recordsPart = saved ? cachePart.AddNewPart<PivotTableCacheRecordsPart>() : null;
            if (recordsPart is not null)
            {
                recordsPart.PivotCacheRecords = Records(columns);
                recordsPart.PivotCacheRecords.Save();
            }

            cachePart.PivotCacheDefinition = new PivotCacheDefinition(
                source is null
                    ? _external.Source(pivot, cachePart, workbookPart)
                    : new CacheSource(pivot.SourceTable is { } table && writesTable?.Invoke(table) == true
                        ? new WorksheetSource { Name = table }
                        : new WorksheetSource
                        {
                            Reference = pivot.SourceRange.ToString(),
                            Sheet = pivot.SourceSheet,
                        }) { Type = SourceValues.Worksheet },
                new CacheFields(columns.Select((column, index) => CacheField(column, groups, index, formats)).Concat(groups.DerivedFields()).Concat(_calculated.CacheFields(pivot)))
                { Count = (uint)(columns.Count + groups.DerivedCount + _calculated.Of(pivot).Count) })
            {
                Id = recordsPart is null ? null : cachePart.GetIdOfPart(recordsPart),
                SaveData = recordsPart is null ? false : null,
                RefreshOnLoad = bucket.Any(member => member.AutoRefreshOnOpen) ? true : null,
                RecordCount = (uint)(columns.Count > 0 ? columns[0].Values.Count : 0),
                CreatedVersion = 6,
                RefreshedVersion = 6,
                MinRefreshableVersion = 3,
            };
            if (bucket.Any(slicedFields.IsSliced))
                cachePart.PivotCacheDefinition.AppendChild(new PivotCacheDefinitionExtensionList(new PivotCacheDefinitionExtension(
                    new DocumentFormat.OpenXml.Office2010.Excel.PivotCacheDefinition { PivotCacheId = cacheId })
                { Uri = CacheIdentityExtension }));

            foreach (var member in bucket)
            {
                var tablePart = parts[workbook.FindSheet(member.DestinationSheet)!].AddNewPart<PivotTablePart>();
                tablePart.AddPart(cachePart);
                tablePart.PivotTableDefinition = Definition(member, slicedFields.ShownIn(member), columns, groups, cacheId, formats, BuiltTable(workbook, member));
                tablePart.PivotTableDefinition.Save();
                if (LacksItems(tablePart.PivotTableDefinition)) cachePart.PivotCacheDefinition.RefreshOnLoad = true;
                written.Add(member, new XlsxWrittenPivot(cacheId, columns, groups, field => IndexOf(field, columns)));
            }
            cachePart.PivotCacheDefinition.Save();

            caches.AppendChild(new PivotCache { CacheId = cacheId, Id = workbookPart.GetIdOfPart(cachePart) });
            cacheId++;
        }

        if (!caches.HasChildren) return written;

        var book = workbookPart.Workbook!;
        OpenXmlElement anchor = (OpenXmlElement?)book.GetFirstChild<CalculationProperties>()
            ?? (OpenXmlElement?)book.GetFirstChild<DefinedNames>()
            ?? book.GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.Sheets>()!;
        book.InsertAfter(caches, anchor);
        return written;
    }

    private bool LacksItems(PivotTableDefinition definition) =>
        (definition.RowFields is not null && definition.RowItems is null)
        || (definition.ColumnFields is not null && definition.ColumnItems is null);

    private const string CacheIdentityExtension = "{725AE2AE-9491-48be-B2B4-4EB974FC3084}";

    private List<XlsxPivotCacheColumn> Columns(Workbook workbook, Worksheet source, PivotDefinition pivot)
    {
        var range = _occupied.Clip(pivot.SourceRange, source);
        var columns = new List<XlsxPivotCacheColumn>();

        for (var column = range.Start.Column; column <= range.End.Column; column++)
        {
            var index = column - range.Start.Column;
            var name = source.GetValue(new CellAddress(range.Start.Row, column)).ToString();
            if (name.Length == 0) name = "Column" + (index + 1).ToString(CultureInfo.InvariantCulture);
            var values = new List<CellValue>();
            for (var row = range.Start.Row + 1; row <= range.End.Row; row++)
                values.Add(source.GetValue(new CellAddress(row, column)));
            columns.Add(new XlsxPivotCacheColumn(name, values) { DateFormat = _formats.DateFormatOf(workbook, source, range, column) });
        }

        return columns;
    }

    private List<XlsxPivotCacheColumn> CachedColumns(PivotDefinition pivot)
    {
        var cache = pivot.ExternalSource!.Cache;
        List<XlsxPivotCacheColumn> columns;
        if (cache.Headers.Count > 0)
            columns = [.. cache.Headers.Select((header, index) => new XlsxPivotCacheColumn(
                header.Length > 0 ? header : "Column" + (index + 1).ToString(CultureInfo.InvariantCulture),
                [.. cache.Records.Select(record => index < record.Count ? record[index] : CellValue.Empty)])
            {
                DateFormat = cache.DateColumns.Contains(index) ? CachedDateFormat : null,
            })];
        else
            columns = [.. pivot.Fields.Where(field => !field.IsCalculated)
                .GroupBy(field => field.SourceName, StringComparer.Ordinal)
                .Select(group => new XlsxPivotCacheColumn(group.Key, []))];

        return columns;
    }

    private CacheField CacheField(XlsxPivotCacheColumn column, XlsxPivotGroups groups, int index, PivotFormatTarget formats)
    {
        var field = CacheField(column, groups.HasDates(index) || column.HoldsDates);
        if (column.HoldsDates && _formats.FileFormatId(column.DateFormat!, formats) is { } format) field.NumberFormatId = format;
        if (groups.GroupOf(index) is { } group) field.AppendChild(group);
        return field;
    }

    private CacheField CacheField(XlsxPivotCacheColumn column, bool dates)
    {
        var numbers = column.Values.Where(value => value.Kind == ValueKind.Number).Select(value => value.AsNumber()).ToList();
        var hasText = column.Values.Any(value => value.Kind is ValueKind.Text or ValueKind.Boolean or ValueKind.Error);
        var hasBlank = column.Values.Any(value => value.IsEmpty);
        var shared = new SharedItems
        {
            ContainsSemiMixedTypes = hasText || numbers.Count == 0 ? null : false,
            ContainsString = hasText ? null : false,
            ContainsNumber = numbers.Count > 0 ? true : null,
            ContainsBlank = hasBlank ? true : null,
            ContainsMixedTypes = hasText && numbers.Count > 0 ? true : null,
            ContainsInteger = numbers.Count > 0 && numbers.All(number => number == Math.Floor(number)) ? true : null,
            MinValue = numbers.Count > 0 ? numbers.Min() : null,
            MaxValue = numbers.Count > 0 ? numbers.Max() : null,
        };

        if (dates)
        {
            shared.ContainsSemiMixedTypes = hasBlank ? null : false;
            shared.ContainsNonDate = false;
            shared.ContainsDate = true;
            shared.ContainsString = false;
            shared.ContainsNumber = null;
            shared.ContainsInteger = null;
            shared.MinValue = null;
            shared.MaxValue = null;
            shared.MinDate = _calendar.DateOf(numbers.Min());
            shared.MaxDate = _calendar.DateOf(numbers.Max());
        }

        if (column.IsAxis)
        {
            foreach (var value in column.Items)
                shared.AppendChild(dates && value.Kind == ValueKind.Number ? new DateTimeItem { Val = _calendar.DateOf(value.AsNumber()) } : Item(value));
            shared.Count = (uint)column.Items.Count;
        }

        return new CacheField(shared) { Name = _escape.Encode(column.Name), NumberFormatId = 0 };
    }

    private OpenXmlElement Item(CellValue value) => value.Kind switch
    {
        ValueKind.Empty => new MissingItem(),
        ValueKind.Number => new NumberItem { Val = value.AsNumber() },
        ValueKind.Boolean => new BooleanItem { Val = value.AsBoolean() },
        ValueKind.Error => new ErrorItem { Val = value.ErrorText },
        _ => new StringItem { Val = _escape.Encode(value.AsText()) },
    };

    private PivotCacheRecords Records(List<XlsxPivotCacheColumn> columns)
    {
        var records = new PivotCacheRecords();
        var count = columns.Count > 0 ? columns[0].Values.Count : 0;

        for (var row = 0; row < count; row++)
        {
            var record = new PivotCacheRecord();
            foreach (var column in columns)
                record.AppendChild(column.IsAxis
                    ? new FieldItem { Val = (uint)column.IndexOf(column.Values[row]) }
                    : column.HoldsDates && column.Values[row].Kind == ValueKind.Number ? new DateTimeItem { Val = _calendar.DateOf(column.Values[row].AsNumber()) }
                    : Item(column.Values[row]));
            records.AppendChild(record);
        }

        records.Count = (uint)count;
        return records;
    }

    private PivotTable? BuiltTable(Workbook workbook, PivotDefinition pivot)
    {
        if (!pivot.IsValid || new PivotSources().Open(workbook, pivot) is not { } source) return null;
        var engine = new PivotEngine(new PivotAggregator(), new PivotGrouping(_calendar.DateOf),
            new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));
        var table = engine.Build(pivot, source);
        return table.IsEmpty ? null : table;
    }

    private Func<int, string, int?> ItemIndexer(List<XlsxPivotCacheColumn> columns, XlsxPivotGroups groups, List<int> axis) =>
        (level, key) =>
        {
            if (level >= axis.Count || axis[level] < 0) return null;
            var found = PositionOf(columns, groups, axis[level], key);
            return found >= 0 ? found : null;
        };

    private int PositionOf(List<XlsxPivotCacheColumn> columns, XlsxPivotGroups groups, int index, string key) =>
        groups.LevelOf(index) is not null ? groups.PositionOf(index, key) : index < columns.Count ? columns[index].IndexOfKey(key) : -1;

    private PivotTableDefinition Definition(PivotDefinition pivot, IReadOnlyList<PivotField> shown, List<XlsxPivotCacheColumn> columns, XlsxPivotGroups groups, uint cacheId, PivotFormatTarget formats, PivotTable? table)
    {
        var compact = pivot.Layout == PivotLayout.Compact;
        var outline = pivot.Layout != PivotLayout.Tabular;
        var placed = pivot.Fields.Where(field => !field.IsCalculated).ToList();
        var output = pivot.OutputRange ?? new CellRange(pivot.Destination, pivot.Destination);
        var location = new CellRange(new CellAddress(Math.Min(output.Start.Row + pivot.PageRowCount, output.End.Row), output.Start.Column), output.End);

        var definition = new PivotTableDefinition
        {
            Name = pivot.Name,
            CacheId = cacheId,
            ApplyNumberFormats = false,
            ApplyBorderFormats = false,
            ApplyFontFormats = false,
            ApplyPatternFormats = false,
            ApplyAlignmentFormats = false,
            ApplyWidthHeightFormats = true,
            DataCaption = pivot.ShownValuesCaption is { Length: > 0 } valuesCaption ? valuesCaption : "Values",
            UpdatedVersion = 6,
            MinRefreshableVersion = 3,
            CreatedVersion = 6,
            UseAutoFormatting = true,
            ItemPrintTitles = true,
            Indent = 0u,
            Compact = compact ? null : false,
            CompactData = compact ? null : false,
            Outline = outline ? true : null,
            OutlineData = outline ? true : null,
            RowGrandTotals = pivot.ShowGrandTotalColumns ? null : false,
            ColumnGrandTotals = pivot.ShowGrandTotalRows ? null : false,
            MissingCaption = pivot.EmptyCellText,
            ShowMissing = pivot.EmptyCellText is null ? null : true,
            MultipleFieldFilters = false,
            DataOnRows = pivot.ValuesOnRows ? true : null,
            DataPosition = pivot.HasOwnValuesLevel && pivot.ValuesPositionIn(pivot.ValuesOnRows ? PivotArea.Row : PivotArea.Column) is var at
                && at < pivot.In(pivot.ValuesOnRows ? PivotArea.Row : PivotArea.Column).Count() ? (uint)at : null,
        };

        definition.AppendChild(new Location
        {
            Reference = location.ToString(),
            FirstHeaderRow = 1u,
            FirstDataRow = (uint)(pivot.In(PivotArea.Column).Count() + 1 + (pivot.HasOwnValuesLevel && !pivot.ValuesOnRows ? 1 : 0)),
            FirstDataColumn = (uint)(compact ? 1 : Math.Max(Axis(pivot, groups, PivotArea.Row).Count + (pivot.ValuesOnRows ? 1 : 0), 1)),
            RowPageCount = pivot.PageRowCount > 0 ? (uint)(pivot.PageRowCount - 1) : null,
            ColumnsPerPage = pivot.PageRowCount > 0 ? 1u : null,
        });

        var fields = new PivotFields { Count = (uint)(columns.Count + groups.DerivedCount + _calculated.Of(pivot).Count) };
        for (var index = 0; index < columns.Count + groups.DerivedCount; index++)
            fields.AppendChild(PivotFieldOf(pivot, shown, columns, groups, index, compact, outline));
        foreach (var field in _calculated.PivotFields(pivot, compact, outline)) fields.AppendChild(field);
        definition.AppendChild(fields);

        var rows = Axis(pivot, groups, PivotArea.Row);
        var columnAxis = Axis(pivot, groups, PivotArea.Column);
        var values = pivot.In(PivotArea.Value).ToList();
        var valuesOnRows = pivot.ValuesOnRows;
        if (rows.Count != pivot.In(PivotArea.Row).Count() || columnAxis.Count != pivot.In(PivotArea.Column).Count()) table = null;
        if (values.Count > 1)
        {
            var area = valuesOnRows ? PivotArea.Row : PivotArea.Column;
            var axis = valuesOnRows ? rows : columnAxis;
            var before = pivot.In(area).Where(field => !field.IsCalculated).Take(pivot.ValuesPositionIn(area)).Sum(field => groups.Expand(field).Count());
            axis.Insert(Math.Min(before, axis.Count), DataLayoutField);
        }

        if (rows.Count > 0)
            definition.AppendChild(new RowFields(rows.Select(index => new Field { Index = index })) { Count = (uint)rows.Count });
        if (table is not null && _items.RowItems(table, pivot.In(PivotArea.Row).ToList(), ItemIndexer(columns, groups, Axis(pivot, groups, PivotArea.Row)), pivot.SubtotalsAtTop, pivot.Layout == PivotLayout.Tabular) is { } rowItems)
            definition.AppendChild(rowItems);
        if (columnAxis.Count > 0)
            definition.AppendChild(new ColumnFields(columnAxis.Select(index => new Field { Index = index })) { Count = (uint)columnAxis.Count });
        if (table is not null && _items.ColumnItems(table, pivot.In(PivotArea.Column).ToList(), values.Count, ItemIndexer(columns, groups, Axis(pivot, groups, PivotArea.Column))) is { } columnItems)
            definition.AppendChild(columnItems);

        var pages = Axis(pivot, groups, PivotArea.Filter);
        if (pages.Count > 0)
            definition.AppendChild(new PageFields(pages.Select(index => new PageField { Field = index, Hierarchy = -1 })) { Count = (uint)pages.Count });

        if (values.Count > 0)
            definition.AppendChild(new DataFields(values.Select(field => DataFieldOf(field, columns, groups, pivot, formats))) { Count = (uint)values.Count });

        definition.AppendChild(new PivotTableStyle
        {
            Name = "PivotStyleLight16",
            ShowRowHeaders = true,
            ShowColumnHeaders = true,
            ShowRowStripes = false,
            ShowColumnStripes = false,
            ShowLastColumn = true,
        });

        if (_filters.Write(pivot, field => IndexOf(field, columns), groups, name => columns.FindIndex(column => column.Name == name), _calendar) is { } itemFilters) definition.AppendChild(itemFilters);
        if (_notes.Write(pivot, groups) is { } notes) definition.AppendChild(notes);

        return definition;
    }

    private DocumentFormat.OpenXml.Spreadsheet.PivotField PivotFieldOf(PivotDefinition pivot, IReadOnlyList<PivotField> shown, List<XlsxPivotCacheColumn> columns, XlsxPivotGroups groups, int index, bool compact, bool outline)
    {
        var sourceIndex = groups.ColumnOf(index);
        var derived = groups.IsDerived(index);
        var axisField = shown.Where(field => groups.Expand(field).Contains(index)).OrderBy(field => field.Area == PivotArea.Unused).FirstOrDefault();
        var isData = !derived && pivot.Fields.Any(field => !field.IsCalculated && field.Area == PivotArea.Value && IndexOf(field, columns) == index);

        var element = new DocumentFormat.OpenXml.Spreadsheet.PivotField
        {
            ShowAll = axisField?.ShowItemsWithNoData == true ? null : false,
            Compact = compact ? null : false,
            Outline = outline ? null : false,
            DataField = isData ? true : null,
        };

        if (axisField is null) return element;
        var column = columns[sourceIndex];
        var merged = groups.Expand(axisField).Count > 1;
        var keys = groups.LevelOf(index)?.Keys ?? [.. column.Items.Select(value => (string?)KeyOf(value))];
        var excluded = merged ? [] : axisField.ExcludedValues.ToHashSet(StringComparer.Ordinal);
        var collapsed = merged ? [] : axisField.CollapsedItems.ToHashSet(StringComparer.Ordinal);
        var items = new Items(keys.Select((key, at) => new Item
        {
            Index = (uint)at,
            Hidden = key is not null && excluded.Contains(key) ? true : null,
            HideDetails = key is not null && collapsed.Contains(key) ? false : null,
        }));

        if (axisField.Area == PivotArea.Unused)
        {
            items.Count = (uint)items.ChildElements.Count;
            element.AppendChild(items);
            return element;
        }

        if (index < columns.Count && !groups.HasDates(index) && column.HoldsDates && _formats.FileFormatId(column.DateFormat!, new PivotFormatTarget(new(), null)) is { } format)
            element.NumberFormatId = format;
        element.Axis = axisField.Area switch
        {
            PivotArea.Row => PivotTableAxisValues.AxisRow,
            PivotArea.Column => PivotTableAxisValues.AxisColumn,
            _ => PivotTableAxisValues.AxisPage,
        };
        if (!derived && axisField.DisplayName is { Length: > 0 } label) element.Name = label;
        if (axisField.SortDescending) element.SortType = FieldSortValues.Descending;
        else element.SortType = FieldSortValues.Ascending;
        if (!axisField.ShowSubtotals) element.DefaultSubtotal = false;
        if (pivot.InsertBlankRows && axisField.Area == PivotArea.Row) element.InsertBlankRow = true;
        if (axisField.Area == PivotArea.Filter && axisField.ExcludedValues.Count > 0) element.MultipleItemSelectionAllowed = true;

        if (axisField.ShowSubtotals) items.AppendChild(new Item { ItemType = ItemValues.Default });
        items.Count = (uint)items.ChildElements.Count;
        element.AppendChild(items);

        if (!derived && axisField.SortByValue is { } byValue && _filters.WrittenDataIndex(pivot, byValue) is { } dataIndex)
            element.AppendChild(new AutoSortScope(new DocumentFormat.OpenXml.Spreadsheet.PivotArea(
                new PivotAreaReferences(new PivotAreaReference(new FieldItem { Val = dataIndex })
                { Field = DataReferenceField, Count = 1u, Selected = false })
                { Count = 1u })
            { DataOnly = false, Outline = false, FieldPosition = 0u }));

        if (pivot.RepeatItemLabels && axisField.Area == PivotArea.Row)
            element.AppendChild(new PivotFieldExtensionList(new PivotFieldExtension(
                new DocumentFormat.OpenXml.Office2010.Excel.PivotField { FillDownLabels = true })
            { Uri = FillDownExtension }));

        return element;
    }

    private string? DisplayNameOf(string? caption, PivotAggregation aggregation, string name, bool calculated)
    {
        if (caption is null) return null;
        var trimmed = caption.TrimEnd();
        return trimmed == _functions.DefaultCaption(aggregation, name) || trimmed == "Sum of " + name || trimmed == "Count of " + name
            || (calculated && trimmed == name) ? null : caption;
    }

    private string DataFieldName(PivotField field, PivotDefinition pivot, List<XlsxPivotCacheColumn> columns)
    {
        var caption = field.DisplayName is { Length: > 0 } label ? label
            : pivot.ShownCaptionOf(field) is { Length: > 0 } shown ? shown
            : field.IsCalculated ? field.Label
            : _functions.DefaultCaption(field);
        var taken = columns.Any(column => string.Equals(column.Name, caption, StringComparison.OrdinalIgnoreCase))
            || pivot.Fields.Any(other => other.IsCalculated && string.Equals(other.SourceName, caption, StringComparison.OrdinalIgnoreCase));
        return taken ? caption + " " : caption;
    }

    private DataField DataFieldOf(PivotField field, List<XlsxPivotCacheColumn> columns, XlsxPivotGroups groups, PivotDefinition pivot, PivotFormatTarget formats)
    {
        var index = field.IsCalculated ? _calculated.IndexOf(pivot, field, columns.Count + groups.DerivedCount) : IndexOf(field, columns);
        var data = new DataField
        {
            Name = DataFieldName(field, pivot, columns),
            Field = (uint)Math.Max(index, 0),
            Subtotal = _functions.Aggregations.TryGetValue(field.Aggregation, out var function) ? function : DataConsolidateFunctionValues.Sum,
            BaseField = 0,
            BaseItem = 0u,
        };

        if (field.NumberFormat is { Length: > 0 } code && _formats.FileFormatId(code, formats) is { } formatId)
            data.NumberFormatId = formatId;

        var standard = _functions.DisplayModes.TryGetValue(field.DisplayMode, out var mode);
        var extended = _functions.ExtendedModes.TryGetValue(field.DisplayMode, out var showAs);
        if (field.DisplayMode != ValueDisplayMode.Normal && (standard || extended))
        {
            if (standard) data.ShowDataAs = mode;
            var baseField = BaseFieldOf(field, pivot);
            var baseIndex = baseField is null ? -1 : groups.Expand(baseField).DefaultIfEmpty(-1).Last();
            if (baseIndex >= 0) data.BaseField = baseIndex;
            if (field.DisplayMode is ValueDisplayMode.DifferenceFrom or ValueDisplayMode.PercentDifferenceFrom)
                data.BaseItem = BaseItemIndex(field.BaseItem, key => baseIndex < 0 ? -1 : PositionOf(columns, groups, baseIndex, key));
            if (extended)
                data.AppendChild(new DataFieldExtensionList(new DataFieldExtension(
                    new DocumentFormat.OpenXml.Office2010.Excel.DataField { PivotShowAs = showAs })
                { Uri = DataFieldExtensionUri }));
        }

        return data;
    }

    private const uint DataReferenceField = 4294967294u;

    private const uint PreviousBaseItem = 1048828u;
    private const uint NextBaseItem = 1048829u;

    private uint BaseItemIndex(PivotBaseItem item, Func<string, int> positionOf)
    {
        if (item.Kind == PivotBaseItemKind.Next) return NextBaseItem;
        if (item.Kind != PivotBaseItemKind.Named) return PreviousBaseItem;
        var position = item.Key is { } key ? positionOf(key) : -1;
        return position < 0 ? PreviousBaseItem : (uint)position;
    }

    private PivotBaseItem BaseItemOf(DataField data, List<CacheField> cacheFields, List<DocumentFormat.OpenXml.Spreadsheet.PivotField> pivotFields)
    {
        if (data.ShowDataAs?.Value is not { } shown || (shown != ShowDataAsValues.Difference && shown != ShowDataAsValues.PercentageDifference))
            return PivotBaseItem.Previous;
        var item = data.BaseItem?.Value ?? PreviousBaseItem;
        if (item == NextBaseItem) return PivotBaseItem.Next;
        if (item == PreviousBaseItem || data.BaseField?.Value is not { } field || field < 0 || field >= cacheFields.Count) return PivotBaseItem.Previous;
        return _axes.KeyAt(cacheFields, pivotFields, field, item) is { } key ? PivotBaseItem.Named(key) : PivotBaseItem.Previous;
    }

    private string? BaseNameOf(DataField data, List<CacheField> cacheFields)
    {
        if ((data.ShowDataAs?.Value is null || data.ShowDataAs.Value == ShowDataAsValues.Normal) && _functions.ExtendedModeOf(data) is null) return null;
        if (data.BaseField?.Value is not { } index || index < 0 || index >= cacheFields.Count) return null;
        return _escape.Decode(cacheFields[index].Name?.Value ?? string.Empty);
    }

    private PivotField? BaseFieldOf(PivotField field, PivotDefinition pivot)
    {
        var axes = pivot.In(PivotArea.Row).Concat(pivot.In(PivotArea.Column)).ToList();
        return axes.FirstOrDefault(axis => string.Equals(axis.Label, field.BaseField, StringComparison.Ordinal))
            ?? axes.FirstOrDefault(axis => string.Equals(axis.SourceName, field.BaseField, StringComparison.Ordinal))
            ?? axes.FirstOrDefault();
    }

    private uint? SortedByData(DocumentFormat.OpenXml.Spreadsheet.PivotField? field) =>
        field?.GetFirstChild<AutoSortScope>()?.Descendants<PivotAreaReference>()
            .Where(reference => reference.Field?.Value == DataReferenceField)
            .Select(reference => reference.Elements<FieldItem>().FirstOrDefault()?.Val?.Value)
            .FirstOrDefault();

    private const string FillDownExtension = "{2946ED86-A175-432a-8AC1-64E0C546D7DE}";

    private bool FillsDown(DocumentFormat.OpenXml.Spreadsheet.PivotField? field) =>
        field?.GetFirstChild<PivotFieldExtensionList>()?.Elements<PivotFieldExtension>()
            .SelectMany(extension => extension.Elements<DocumentFormat.OpenXml.Office2010.Excel.PivotField>())
            .Any(extended => extended.FillDownLabels?.Value == true) == true;

    private List<int> Axis(PivotDefinition pivot, XlsxPivotGroups groups, PivotArea area) =>
        [.. pivot.In(area).Where(field => !field.IsCalculated).SelectMany(groups.Expand)];

    private int IndexOf(PivotField field, List<XlsxPivotCacheColumn> columns)
    {
        var named = columns.FindIndex(column => string.Equals(column.Name, field.SourceName, StringComparison.Ordinal));
        if (named >= 0) return named;
        return field.SourceColumnIndex >= 0 && field.SourceColumnIndex < columns.Count ? field.SourceColumnIndex : -1;
    }

    private string KeyOf(CellValue value) => PivotValues.KeyOf(value);

    public int Read(WorkbookPart workbookPart, Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(workbookPart);
        ArgumentNullException.ThrowIfNull(workbook);
        _calendar = workbook.Calculation;

        var sheets = workbookPart.Workbook?.Sheets?.Elements<DocumentFormat.OpenXml.Spreadsheet.Sheet>().ToList() ?? [];
        var sources = new XlsxPivotSourceResolver(workbookPart);
        var formatCodes = _formats.FormatCodes(workbookPart);
        var external = 0;

        foreach (var sheet in sheets)
        {
            if (sheet.Id?.Value is not { } id || sheet.Name?.Value is not { } sheetName) continue;
            if (!workbookPart.TryGetPartById(id, out var found) || found is not WorksheetPart part) continue;
            if (workbook.FindSheet(sheetName) is null) continue;

            foreach (var tablePart in part.PivotTableParts)
            {
                var cachePart = tablePart.PivotTableCacheDefinitionPart;
                if (cachePart?.PivotCacheDefinition?.CacheSource is { } cacheSource && sources.IsExternal(cacheSource))
                {
                    if (_external.Read(cachePart, workbookPart, _calendar) is not { } read) external++;
                    else if (ReadOne(tablePart, formatCodes, sheetName, (read.Sheet, read.Range), read.Source) is { } outside) workbook.Pivots.Add(outside);
                }
                else if (cachePart?.PivotCacheDefinition?.CacheSource?.WorksheetSource is { } local
                    && sources.Resolve(local, sheetName) is { } resolved
                    && ReadOne(tablePart, formatCodes, sheetName, (resolved.Sheet, resolved.Range), null) is { } pivot) workbook.Pivots.Add(pivot with { SourceTable = resolved.Table });
            }
        }
        return external;
    }

    private PivotDefinition? ReadOne(PivotTablePart tablePart, IReadOnlyDictionary<uint, string> formatCodes, string destinationSheet, (string Sheet, CellRange Range) source, PivotExternalSource? external)
    {
        var definition = tablePart.PivotTableDefinition;
        var cache = tablePart.PivotTableCacheDefinitionPart?.PivotCacheDefinition;
        if (definition is null || cache is null) return null;
        var (sourceSheet, sourceRange) = source;
        if (definition.Location?.Reference?.Value is not { } locationText || !CellRange.TryParseA1(locationText, out var location)) return null;

        var cacheFields = cache.CacheFields?.Elements<CacheField>().ToList() ?? [];
        var pivotFields = definition.PivotFields?.Elements<DocumentFormat.OpenXml.Spreadsheet.PivotField>().ToList() ?? [];
        var axes = _axes.Read(definition, cacheFields, pivotFields, _calendar);
        var fields = axes.Fields;
        var repeat = fields.Any(field => field.Area == PivotArea.Row) && definition.RowFields?.Elements<Field>().Any(field => field.Index?.Value is >= 0 and var row && row < pivotFields.Count && FillsDown(pivotFields[row])) == true;

        var order = 0;
        foreach (var data in definition.DataFields?.Elements<DataField>() ?? [])
        {
            var field = data.Field?.Value ?? 0;
            if (field >= (uint)cacheFields.Count) continue;
            var index = (int)field;
            var name = _escape.Decode(cacheFields[index].Name?.Value ?? string.Empty);
            var function = data.Subtotal?.Value ?? DataConsolidateFunctionValues.Sum;
            var mode = data.ShowDataAs?.Value;
            var caption = data.Name?.Value;
            var aggregation = _functions.Aggregations.FirstOrDefault(pair => pair.Value == function, new(PivotAggregation.Sum, function)).Key;
            var formula = _calculated.FormulaOf(cacheFields[index]);
            fields.Add(new PivotField
            {
                SourceName = name,
                SourceColumnIndex = formula is null ? index : -1,
                Formula = formula,
                Area = PivotArea.Value,
                AreaOrder = order++,
                Aggregation = aggregation,
                DisplayMode = _functions.ExtendedModeOf(data) ?? (mode is { } shown ? _functions.DisplayModes.FirstOrDefault(pair => pair.Value == shown, new(ValueDisplayMode.Normal, shown)).Key : ValueDisplayMode.Normal),
                BaseField = BaseNameOf(data, cacheFields),
                BaseItem = BaseItemOf(data, cacheFields, pivotFields),
                NumberFormat = _formats.FormatCodeOf(data.NumberFormatId?.Value, formatCodes),
                DisplayName = DisplayNameOf(caption, aggregation, name, formula is not null),
            });
        }

        _calculated.AddUnused(fields, cacheFields);

        foreach (var (index, at) in axes.Positions)
            if (index < pivotFields.Count && fields[at].Area is PivotArea.Row or PivotArea.Column
                && SortedByData(pivotFields[index]) is { } sortData && _filters.ModelValueIndex(fields, sortData) is { } sortIndex)
                fields[at] = fields[at] with { SortByValue = sortIndex };
        foreach (var filter in definition.GetFirstChild<PivotFilters>()?.Elements<PivotFilter>() ?? [])
        {
            if (filter.Type?.Value != PivotFilterValues.Count || filter.Field?.Value is not { } filtered) continue;
            var top10 = filter.Descendants<Top10>().FirstOrDefault();
            if (top10?.Val?.Value is not { } count || count <= 0) continue;
            var measure = _filters.ModelValueIndex(fields, filter.MeasureField?.Value ?? 0u);
            if (measure is null || !axes.Positions.TryGetValue((int)filtered, out var target) || fields[target].Area is not (PivotArea.Row or PivotArea.Column)) continue;
            fields[target] = fields[target] with { TopFilter = new PivotTopFilter((int)count, measure.Value, top10.Top?.Value == false) };
        }
        _filters.Read(definition, fields, axes.Positions);
        if (fields.Count == 0) return null;

        var compact = definition.Compact?.Value != false;
        var outline = definition.Outline?.Value == true;
        var (valuesAxis, valuesPosition) = ValuesPlacement(definition, fields);

        return new PivotDefinition
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = definition.Name?.Value ?? "Pivot",
            SourceSheet = sourceSheet,
            SourceRange = sourceRange,
            ExternalSource = external,
            DestinationSheet = destinationSheet,
            Destination = PageOrigin(location, fields),
            OutputRange = new CellRange(PageOrigin(location, fields), location.End),
            InsertBlankRows = definition.RowFields?.Elements<Field>().Any(field => field.Index?.Value is >= 0 and var at && at < pivotFields.Count && pivotFields[at].InsertBlankRow?.Value == true) == true,
            Fields = external is null ? fields : [.. fields.Select(field => Rebound(field, external.Cache.Headers))],
            DateRanges = _filters.DateRanges(definition, cacheFields.ConvertAll(field => _escape.Decode(field.Name?.Value ?? string.Empty)), _calendar),
            Layout = compact ? PivotLayout.Compact : outline ? PivotLayout.Outline : PivotLayout.Tabular,
            ShowGrandTotalColumns = definition.RowGrandTotals?.Value != false,
            ShowGrandTotalRows = definition.ColumnGrandTotals?.Value != false,
            EmptyCellText = definition.ShowMissing?.Value != false ? definition.MissingCaption?.Value : null,
            AutoRefreshOnOpen = cache.RefreshOnLoad?.Value == true,
            RepeatItemLabels = repeat,
            ValuesAxis = valuesAxis,
            ValuesPosition = valuesPosition,
        };
    }

    private (PivotValuesAxis Axis, int? Position) ValuesPlacement(PivotTableDefinition definition, List<PivotField> fields)
    {
        foreach (var (entries, axis, area) in new[]
        {
            (definition.RowFields?.Elements<Field>(), PivotValuesAxis.Row, PivotArea.Row),
            (definition.ColumnFields?.Elements<Field>(), PivotValuesAxis.Column, PivotArea.Column),
        })
        {
            var indices = entries?.Select(field => field.Index?.Value ?? -1).ToList() ?? [];
            var at = indices.IndexOf(DataLayoutField);
            if (at < 0) continue;
            var before = indices.Take(at).Count(index => index >= 0);
            var placed = fields.Count(field => field.Area == area);
            return (axis, before >= indices.Count(index => index >= 0) ? null : Math.Min(before, placed));
        }
        return (PivotValuesAxis.Column, null);
    }

    private CellAddress PageOrigin(CellRange location, List<PivotField> fields)
    {
        var pages = fields.Count(field => field.Area == PivotArea.Filter);
        return pages == 0 ? location.Start : new CellAddress(Math.Max(0, location.Start.Row - pages - 1), location.Start.Column);
    }

    private PivotField Rebound(PivotField field, IReadOnlyList<string> headers)
    {
        if (field.IsCalculated) return field;
        for (var index = 0; index < headers.Count; index++)
            if (string.Equals(headers[index], field.SourceName, StringComparison.Ordinal)) return field with { SourceColumnIndex = index };
        return field;
    }
}

internal sealed record PivotFormatTarget(PulseOffice.Sheets.Formatting.NumberFormatCatalog Catalog, XlsxStyleMapper? Styles);
