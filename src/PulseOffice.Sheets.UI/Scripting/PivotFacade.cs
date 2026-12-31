using PulseOffice.Scripting.Editor.Facades;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Pivot;

namespace PulseOffice.Sheets.UI.Scripting;

public sealed class PivotFacade(
    ISheetScriptDispatcher dispatcher,
    IActiveSheetContext context,
    IPivotCoordinator coordinator,
    PulseOffice.Localization.ITextCatalog texts,
    PulseOffice.Sheets.Engine.Operations.IWorkbookCheckpoints checkpoints,
    IScriptReferences references,
    IScriptProtection protection,
    PulseOffice.Scripting.IScriptModelDescription description,
    IPivotSources sources,
    IPivotFormulas formulas,
    IPivotLevels? levels = null,
    IPivotKeyColumns? keys = null) : ScriptFacade(dispatcher)
{
    private PivotLabels Labels => new LedgerPivotLabels(texts).Create();

    private readonly IPivotLevels _levels = levels ?? new PivotLevels();
    private readonly IPivotKeyColumns _keys = keys ?? new PivotKeyColumns(new PivotGrouping());

    public string[] Names => Read(() =>
        context.Workbook is { } workbook
            ? [.. workbook.Pivots.Select(pivot => pivot.Name)]
            : Array.Empty<string>());

    public int Count => Read(() => context.Workbook?.Pivots.Count ?? 0);

    public string Create(
        string name,
        string sourceRange,
        string destination,
        string[] rowFields,
        string[] columnFields,
        string[] valueFields,
        string aggregation = "Sum") => Write(() => Checkpointed("Pivot", () =>
    {
        var source = references.Range(sourceRange);
        var at = references.Address(destination);
        if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("The pivot table name is empty.", nameof(name));
        protection.Unprotected("creating a pivot table");
        if (context.Workbook is not { } workbook) return string.Empty;
        if (workbook.Pivots.Any(pivot => string.Equals(pivot.Name, name, StringComparison.CurrentCultureIgnoreCase)))
            throw new ArgumentException($"There is already a pivot table named '{name}'.", nameof(name));

        var sheet = workbook.Sheets[context.SheetIndex];

        var headers = Headers(sheet, source);

        if (!Enum.TryParse<PivotAggregation>(aggregation, ignoreCase: true, out var how) || !Enum.IsDefined(how))
            throw new ArgumentException($"Unknown aggregation '{aggregation}'.", nameof(aggregation));

        var unknown = (rowFields ?? []).Concat(columnFields ?? []).Concat(valueFields ?? [])
            .Where(field => !headers.Any(header => string.Equals(header.Header, field, StringComparison.CurrentCultureIgnoreCase)))
            .ToList();
        if (unknown.Count > 0)
            throw new ArgumentException(
                $"The source has no column {string.Join(", ", unknown.Select(field => $"'{field}'"))}: its headers are {string.Join(", ", headers.Select(header => header.Header))}.");
        if (valueFields is not { Length: > 0 })
            throw new ArgumentException("A pivot table needs at least one value field.", nameof(valueFields));

        var fields = new List<PivotField>();

        foreach (var (header, index) in headers)
        {
            var area = Area(header, rowFields, columnFields, valueFields);

            if (area == PivotArea.Unused) continue;

            fields.Add(new PivotField
            {
                SourceName = header,
                SourceColumnIndex = index,
                Area = area,
                Aggregation = how,
            });
        }


        var definition = new PivotDefinition
        {
            Id = Guid.NewGuid().ToString("N"),
            Name = name,
            SourceSheet = sheet.Name,
            SourceRange = source,
            Destination = at,
            DestinationSheet = sheet.Name,
            Fields = fields,
        };

        var applied = coordinator.Apply(workbook, definition, Labels);

        if (!applied.Succeeded) throw new InvalidOperationException($"The pivot table could not be placed at {at}: {string.Join(" ", applied.Diagnostics.Select(diagnostic => diagnostic.Message))}");

        context.RequestRefresh();

        return definition.Id;
    }, id => id.Length > 0));

    public int Refresh() => Write(() => Checkpointed("Pivot", () =>
    {
        if (context.Workbook is not { } workbook) return 0;
        protection.Unprotected("refreshing pivot tables");

        var refreshed = coordinator.RefreshAll(workbook, Labels);

        context.RequestRefresh();

        return refreshed.Succeeded ? refreshed.Value : 0;
    }, count => count > 0));

    public bool Remove(string name) => Write(() => Checkpointed("Pivot", () =>
    {
        if (context.Workbook is not { } workbook) return false;

        if (workbook.Pivots.FirstOrDefault(pivot =>
                string.Equals(pivot.Name, name, StringComparison.CurrentCultureIgnoreCase)
                || pivot.Id == name) is not { } found)
            return false;
        protection.Unprotected("removing a pivot table");

        coordinator.Remove(workbook, found.Id);
        workbook.Pivots.Remove(found);

        context.RequestRefresh();

        return true;
    }, done => done));

    private T Checkpointed<T>(string label, Func<T> change, Func<T, bool> applied)
    {
        if (context.Workbook is not { } workbook || context.Engine is not { } engine) return change();

        var before = checkpoints.Capture(workbook);
        var result = change();
        if (!applied(result)) return result;

        var after = checkpoints.Capture(workbook);
        context.History?.Push(new PulseOffice.Document.Commands.DelegateAction(
            label,
            redo: () => { checkpoints.Restore(engine, workbook, after); context.RequestRefresh(); },
            undo: () => { checkpoints.Restore(engine, workbook, before); context.RequestRefresh(); }));

        return result;
    }

    private IReadOnlyList<(string Header, int Index)> Headers(Worksheet sheet, CellRange source)
    {
        var headers = new List<(string, int)>();

        for (var column = source.Start.Column; column <= source.End.Column; column++)
        {
            var text = sheet[new CellAddress(source.Start.Row, column)].Value.ToString() ?? string.Empty;

            headers.Add((text, column - source.Start.Column));
        }

        return headers;
    }

    private PivotArea Area(string header, string[]? rows, string[]? columns, string[]? values)
    {
        if (Contains(rows, header)) return PivotArea.Row;
        if (Contains(columns, header)) return PivotArea.Column;
        if (Contains(values, header)) return PivotArea.Value;

        return PivotArea.Unused;
    }

    private bool Contains(string[]? names, string header) =>
        names is not null && names.Any(name =>
            string.Equals(name, header, StringComparison.CurrentCultureIgnoreCase));

    public string Describe(string name) => Read(() =>
        context.Workbook?.Pivots.FirstOrDefault(pivot => string.Equals(pivot.Name, name, StringComparison.OrdinalIgnoreCase)) is { } found
            ? description.Json(found)
            : throw new ArgumentException($"There is no pivot table '{name}'.", nameof(name)));
    public bool SetFieldArea(string name, string field, string area, int position = 0) => Edit(name, "PivotFieldArea", (_, model) =>
    {
        var target = Parse<PivotArea>(area, nameof(area));
        if (position < 0) throw new ArgumentOutOfRangeException(nameof(position), position, "Give a position from 1, or 0 for the end.");
        if (NamesValues(model, field))
        {
            if (target is not (PivotArea.Row or PivotArea.Column)) throw new ArgumentException("The values of a pivot table stand on the rows or on the columns.", nameof(area));
            model.PlaceShown(PivotLayoutModel.ValuesEntry, target, position == 0 ? int.MaxValue : position - 1);
            return;
        }
        var column = Column(model, field);
        if (model.IsCalculated(column) && target is not (PivotArea.Value or PivotArea.Unused))
            throw new ArgumentException($"The calculated field '{field}' can only be a value field or be removed (Unused).", nameof(area));
        model.Place(column, target, position == 0 ? int.MaxValue : position - 1);
    });

    public bool SetValueFunction(string name, string field, string aggregation) => Edit(name, "PivotValueFunction", (_, model) =>
    {
        var column = ValueColumn(model, field);
        model.Aggregate(column, Parse<PivotAggregation>(aggregation, nameof(aggregation)));
    });

    public bool SetShowValuesAs(string name, string field, string mode, string baseField = "") => Edit(name, "PivotShowValuesAs", (_, model) =>
    {
        var column = ValueColumn(model, field);
        var display = Parse<ValueDisplayMode>(mode, nameof(mode));
        var basis = string.IsNullOrWhiteSpace(baseField) ? null : model.NameOf(Column(model, baseField));
        if (basis is null && NeedsBase(display))
            throw new ArgumentException($"'{display}' compares with a base field: give baseField.", nameof(baseField));
        model.Configure(column, current => current with { DisplayMode = display, BaseField = NeedsBase(display) ? basis : null });
    });

    public bool AddCalculatedField(string name, string field, string formula) => Edit(name, "PivotCalculatedField", (definition, model) =>
    {
        var label = (field ?? string.Empty).Trim();
        if (label.Length == 0 || definition.Fields.Any(existing => string.Equals(existing.Label, label, StringComparison.CurrentCultureIgnoreCase))
            || model.NameTaken(label, -1))
            throw new ArgumentException($"The field name '{field}' is empty or already used by this pivot table.", nameof(field));
        var text = (formula ?? string.Empty).Trim();
        var compiled = formulas.Compile(text, model.Columns);
        if (!compiled.IsValid || compiled.Columns.Count == 0)
            throw new ArgumentException($"'{formula}' is not a formula over the source fields {string.Join(", ", model.Columns)}.", nameof(formula));
        return definition with
        {
            Fields =
            [
                .. definition.Fields,
                new PivotField
                {
                    SourceName = label,
                    SourceColumnIndex = -1,
                    Formula = text.StartsWith('=') ? text : "=" + text,
                    Area = PivotArea.Value,
                    AreaOrder = definition.In(PivotArea.Value).Select(value => value.AreaOrder).DefaultIfEmpty(-1).Max() + 1,
                },
            ],
        };
    });

    public bool SetLayout(string name, string layout, bool repeatLabels) => Edit(name, "PivotLayout", (_, model) =>
        model.Options = model.Options with { Layout = Parse<PivotLayout>(layout, nameof(layout)), RepeatLabels = repeatLabels });

    public bool SetGrandTotals(string name, bool rows, bool columns) => Edit(name, "PivotGrandTotals", (_, model) =>
        model.Options = model.Options with { GrandTotalRows = rows, GrandTotalColumns = columns });

    public bool SetSubtotals(string name, string field, bool on) => Edit(name, "PivotSubtotals", (_, model) =>
        model.Configure(AxisColumn(model, field), current => current with { ShowSubtotals = on }));

    public bool SortField(string name, string field, bool descending, string byValueField = "") => Edit(name, "PivotSort", (_, model) =>
    {
        var column = AxisColumn(model, field);
        int? measure = string.IsNullOrWhiteSpace(byValueField) ? null : ValuePosition(model, byValueField);
        model.Configure(column, current => current with { SortDescending = descending, SortByValue = measure });
    });

    public bool FilterField(string name, string field, string[] hiddenItems) => Edit(name, "PivotFilter", (_, model) =>
    {
        var column = AxisColumn(model, field, allowFilter: true);
        model.Configure(column, current => current with { ExcludedValues = [.. (hiddenItems ?? []).Distinct(StringComparer.Ordinal)] });
    });

    public bool SetTopFilter(string name, string field, int count, string valueField, bool fromBottom) => Edit(name, "PivotTopFilter", (_, model) =>
    {
        var column = AxisColumn(model, field);
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count), count, "Give a count from 1, or 0 to show every item.");
        PivotTopFilter? top = count == 0 ? null : new PivotTopFilter(count, ValuePosition(model, valueField), fromBottom);
        model.Configure(column, current => current with { TopFilter = top });
    });

    public bool GroupItems(string name, string field, string[] items) => Edit(name, "PivotGroup", (definition, _) =>
    {
        var level = AxisField(definition, field);
        return _levels.Group(definition, level, ItemKeys(definition, level, items), texts["pivot.groupPrefix"])
            ?? throw new ArgumentException($"The items of '{field}' cannot be grouped by hand: it is grouped by dates or number ranges.", nameof(field));
    });

    public bool UngroupItems(string name, string field, string[] items) => Edit(name, "PivotUngroup", (definition, _) =>
    {
        var level = AxisField(definition, field);
        return _levels.Ungroup(definition, level, level.DateGrouping == DateGrouping.None ? ItemKeys(definition, level, items) : [])
            ?? throw new ArgumentException($"'{field}' has none of these groups.", nameof(items));
    });

    public bool GroupDates(string name, string field, string[] dateLevels) => Edit(name, "PivotGroupDates", (definition, _) =>
        _levels.GroupDates(definition, AxisField(definition, field), [.. (dateLevels ?? []).Select(level => Parse<DateGrouping>(level, nameof(dateLevels)))], level => texts["pivot.group." + level.ToString().ToLowerInvariant()])
        ?? throw new ArgumentException($"'{field}' is grouped by hand or by number ranges: ungroup it first.", nameof(field)));

    public bool SetItemsExpanded(string name, string field, string[] items, bool on) => Edit(name, "PivotDetail", (definition, _) =>
    {
        var level = AxisField(definition, field);
        return _levels.ShowDetail(definition, level, ItemKeys(definition, level, items), on) ?? definition;
    });

    private PivotField AxisField(PivotDefinition definition, string field)
    {
        var axes = definition.In(PivotArea.Row).Concat(definition.In(PivotArea.Column)).ToList();
        return axes.FirstOrDefault(known => string.Equals(known.Label, field, StringComparison.CurrentCultureIgnoreCase))
            ?? axes.FirstOrDefault(known => string.Equals(known.SourceName, field, StringComparison.CurrentCultureIgnoreCase))
            ?? throw new ArgumentException($"'{field}' is not a row or column field of this pivot table: they are {string.Join(", ", axes.Select(known => known.Label))}.", nameof(field));
    }

    private List<string> ItemKeys(PivotDefinition definition, PivotField field, string[] items)
    {
        var known = sources.Open(context.Workbook!, definition) is { } source ? _keys.Of(source, field).Distinct(StringComparer.Ordinal).ToList() : [];
        return [.. (items ?? []).Select(item => known.FirstOrDefault(key => PivotValues.NameOf(key) == item)
            ?? throw new ArgumentException($"'{field.Label}' has no item '{item}': its items are {string.Join(", ", known.Take(50).Select(PivotValues.NameOf))}.", nameof(items)))];
    }

    public bool RefreshPivot(string name) => Write(() => Checkpointed("Pivot", () =>
    {
        if (context.Workbook is not { } workbook) return false;
        var current = Existing(workbook, name);
        Editable(workbook, current, "refreshing a pivot table");
        var applied = coordinator.Apply(workbook, current, Labels);
        if (!applied.Succeeded) throw new InvalidOperationException($"The pivot table '{current.Name}' could not be refreshed: {string.Join(" ", applied.Diagnostics.Select(diagnostic => diagnostic.Message))}");
        context.RequestRefresh();
        return true;
    }, done => done));

    private bool Edit(string name, string label, Action<PivotDefinition, PivotLayoutModel> change) =>
        Edit(name, label, (definition, model) =>
        {
            change(definition, model);
            return model.Options.ApplyTo(definition with { Fields = model.Fields() });
        });

    private bool Edit(string name, string label, Func<PivotDefinition, PivotLayoutModel, PivotDefinition> change) => Write(() => Checkpointed(label, () =>
    {
        if (context.Workbook is not { } workbook) return false;
        var current = Existing(workbook, name);
        Editable(workbook, current, "editing a pivot table");
        var source = sources.Open(workbook, current)
            ?? throw new InvalidOperationException($"The source of the pivot table '{current.Name}' cannot be read.");

        var updated = change(current, new PivotLayoutModel(source.Headers, current));
        if (updated.Fields.SequenceEqual(current.Fields) && updated with { Fields = current.Fields } == current) return false;
        if (!updated.IsValid) throw new ArgumentException("A pivot table needs at least one value field.", nameof(name));

        var applied = coordinator.Apply(workbook, updated, Labels);
        if (!applied.Succeeded) throw new InvalidOperationException($"The pivot table '{current.Name}' could not be placed: {string.Join(" ", applied.Diagnostics.Select(diagnostic => diagnostic.Message))}");

        context.RequestRefresh();
        return true;
    }, done => done));

    private PivotDefinition Existing(Workbook workbook, string name) =>
        workbook.Pivots.FirstOrDefault(pivot => string.Equals(pivot.Name, name, StringComparison.CurrentCultureIgnoreCase) || pivot.Id == name)
        ?? throw new ArgumentException(
            $"There is no pivot table '{name}': the pivot tables are {string.Join(", ", workbook.Pivots.Select(pivot => pivot.Name))}.", nameof(name));

    private void Editable(Workbook workbook, PivotDefinition definition, string action)
    {
        if (workbook.FindSheet(definition.DestinationSheet)?.Protection.IsEnabled == true)
            throw new InvalidOperationException($"The sheet '{definition.DestinationSheet}' is protected: {action} is not allowed. Unprotect the sheet first.");
    }

    private const string ValuesName = "Values";

    private bool NamesValues(PivotLayoutModel model, string field) =>
        model.HasValuesEntry && !model.NameTaken(field, -1)
        && (string.Equals(field, ValuesName, StringComparison.OrdinalIgnoreCase) || string.Equals(field, texts["pivot.valuesCaption"], StringComparison.CurrentCultureIgnoreCase));

    private int Column(PivotLayoutModel model, string field)
    {
        var names = new List<string>();
        foreach (var level in model.Levels)
            if (string.Equals(model.NameOf(level), field, StringComparison.CurrentCultureIgnoreCase)) return level;
        for (var column = 0; column < model.Columns.Count || model.IsCalculated(column); column++)
        {
            if (string.Equals(model.NameOf(column), field, StringComparison.CurrentCultureIgnoreCase)) return column;
            names.Add(model.NameOf(column));
        }
        if (model.HasValuesEntry) names.Add(ValuesName);
        throw new ArgumentException($"The pivot table has no field '{field}': its fields are {string.Join(", ", names)}.", nameof(field));
    }

    private int ValueColumn(PivotLayoutModel model, string field)
    {
        var column = Column(model, field);
        return model.AreaOf(column) == PivotArea.Value
            ? column
            : throw new ArgumentException($"'{field}' is not a value field of this pivot table: place it with SetFieldArea first.", nameof(field));
    }

    private int AxisColumn(PivotLayoutModel model, string field, bool allowFilter = false)
    {
        var column = Column(model, field);
        return model.AreaOf(column) is PivotArea.Row or PivotArea.Column || (allowFilter && model.AreaOf(column) == PivotArea.Filter)
            ? column
            : throw new ArgumentException($"'{field}' is not a {(allowFilter ? "row, column or filter" : "row or column")} field of this pivot table.", nameof(field));
    }

    private int ValuePosition(PivotLayoutModel model, string field) =>
        model.In(PivotArea.Value).ToList().IndexOf(ValueColumn(model, field));

    private bool NeedsBase(ValueDisplayMode mode) => mode is ValueDisplayMode.DifferenceFrom or ValueDisplayMode.PercentDifferenceFrom
        or ValueDisplayMode.RunningTotal or ValueDisplayMode.PercentRunningTotal or ValueDisplayMode.PercentOfParent;

    private T Parse<T>(string text, string parameter) where T : struct, Enum =>
        Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value)
            ? value
            : throw new ArgumentException($"'{text}' is not valid: use one of {string.Join(", ", Enum.GetNames<T>())}.", parameter);
}
