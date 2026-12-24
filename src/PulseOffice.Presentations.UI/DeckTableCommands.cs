using PulseOffice.Foundation.Colors;
using PulseOffice.Document.Tables;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;

namespace PulseOffice.Presentations.UI;

public sealed class DeckTableCommands(
    IActiveDeckContext context,
    PulseOffice.UI.Controls.Services.IDialogService dialogs,
    IEnumerable<ITableSizing> sizings,
    ITextCatalog texts,
    ITableStructure structure,
    ITableSorter sorter,
    PulseOffice.UI.Controls.Tables.ITableStyleGallery gallery,
    IDeckTableLooks looks,
    PulseOffice.UI.Controls.Borders.IBorderDialog borderDialog,
    IDeckTableBorders borders,
    PulseOffice.UI.Controls.Sorting.ISortLevelsDialog sortLevels,
    IDeckTableStyleOptions styleOptions,
    PulseOffice.UI.Controls.Tables.ITableLookOptionsDialog lookOptions,
    ITableCellMerging merging,
    PulseOffice.UI.Controls.Formatting.IFormatPanelOpener? format = null,
    PulseOffice.UI.Controls.Tables.ITableStyleChoices? styleChoices = null,
    IRibbonPaletteBuilder? palettes = null) : DeckCommandSet(context)
{
    private PulseOffice.UI.Controls.Panels.LivePreviewSession? _styleHover;
    private string _lastBorder = "all";
    private RibbonBorderPen _borderPen = new("thin", ArgbColor.Black.ToHashedHex());

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Table("deck.table.addRow", AddRow),
        Table("deck.table.insertRowAbove", InsertRowAbove),
        Table("deck.table.removeRow", RemoveRow, CanRemoveRows) with { Irreversible = true },
        Table("deck.table.addColumn", AddColumn),
        Table("deck.table.insertColumnLeft", InsertColumnLeft),
        Table("deck.table.removeColumn", RemoveColumn, CanRemoveColumns) with { Irreversible = true },
        Select("deck.table.selectRow", (table, range) => range with { FirstColumn = 0, LastColumn = table.Snapshot.Columns.Count - 1 }),
        Select("deck.table.selectColumn", (table, range) => range with { FirstRow = 0, LastRow = table.Snapshot.Rows.Count - 1 }),
        Table("deck.table.sortAscending", table => Sort(table, false), table => table.Merges.Count == 0 && table.Snapshot.Rows.Count > 1),
        Table("deck.table.sortDescending", table => Sort(table, true), table => table.Merges.Count == 0 && table.Snapshot.Rows.Count > 1),
        SortCommand(),
        StyleCommand(),
        StyleOptionsCommand(),
        BordersCommand(),
        CellLayoutCommand(),
        Table("deck.table.merge", table => CellsOf() is { } range ? merging.Merge(table, range) : table,
            _ => CellsOf() is { } range && merging.CanMerge(range)),
        Table("deck.table.split", table => CellsOf() is { } range ? table with { Merges = merging.Split(table.Merges, range.Top, range.Left) } : table,
            table => CellsOf() is { } range && merging.OwnerAt(table.Merges, range.Top, range.Left) is not null),
        VerticalAlign("deck.table.valignTop", CellVerticalAlign.Top),
        VerticalAlign("deck.table.valignCenter", CellVerticalAlign.Center),
        VerticalAlign("deck.table.valignBottom", CellVerticalAlign.Bottom),
        EditCommand(),
        DeleteCommand(),
        .. sizings.Select(Sizing),
    ];

    private CommandDefinition Sizing(ITableSizing sizing) =>
        Prototype($"deck.table.{sizing.Key}") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject },
            UnavailableReasonKeyWhen = _ => (Context.Target?.Selected() is ObjectElement { Content: DataTableObject }) ? null : "palette.unavailable.needsTable",
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } slide
                    && t.Selected() is ObjectElement { Content: DataTableObject table } element)
                    t.Actions.ReplaceElement(slide, Resized(element, table, sizing), "deck.action.editTable");
                return Task.CompletedTask;
            },
        };

    private ObjectElement Resized(ObjectElement element, DataTableObject table, ITableSizing sizing)
    {
        var sized = table with { Layout = sizing.Apply(table, element.Bounds.Width.Value / 20.0) };
        if (sized.Layout.RowHeights.SequenceEqual(table.Layout.RowHeights)) return element with { Content = sized };

        var height = new PulseOffice.Foundation.Units.Twip((int)Math.Round(TableMetrics.TotalHeight(sized) * 20));
        return element with { Content = sized, Bounds = element.Bounds with { Height = height } };
    }

    private DataTableObject Sort(DataTableObject table, bool descending)
    {
        var column = Columns(table)?.First ?? 0;
        return column >= table.Snapshot.Columns.Count ? table : Sort(table, [(column, descending, 0)]);
    }

    private readonly string[] _sortKinds = ["folio.table.sort.type.automatic", "folio.table.sort.type.text", "folio.table.sort.type.number", "folio.table.sort.type.date"];

    private DataTableObject Sort(DataTableObject table, IReadOnlyList<(int Column, bool Descending, int KeyType)> levels)
    {
        var snapshot = table.Snapshot;
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var cells = snapshot.Rows.Select(row => (IReadOnlyList<string>)[.. row.Select(value => Convert.ToString(value, culture) ?? string.Empty)]).ToList();
        var keys = levels
            .Where(level => level.Column < snapshot.Columns.Count)
            .Select(level => new TableSortKey(level.Column, level.Descending, KindOf(snapshot.Columns[level.Column].Kind, level.KeyType, cells, level.Column, culture)))
            .ToList();
        var order = sorter.Order(cells, keys, culture);
        var position = order.Select((source, target) => (source, target)).ToDictionary(pair => pair.source, pair => pair.target);
        return table with
        {
            Snapshot = snapshot with { Rows = [.. order.Select(index => snapshot.Rows[index])] },
            CellFormats = [.. table.CellFormats.Select(format => format.Row >= 0 && format.Row < order.Count ? format with { Row = position[format.Row] } : format)],
        };
    }

    private TableSortKind KindOf(DataValueKind declared, int choice, IReadOnlyList<IReadOnlyList<string>> cells, int column, System.Globalization.CultureInfo culture) =>
        choice == 0 && declared == DataValueKind.Number ? TableSortKind.Numeric
        : choice == 0 && declared == DataValueKind.Date ? TableSortKind.Date
        : sorter.Resolve(choice, cells.Select(row => column < row.Count ? row[column] : string.Empty), culture);

    private CommandDefinition SortCommand() =>
        Prototype("deck.table.sort") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject table } && table.Merges.Count == 0 && table.Snapshot.Rows.Count > 1,
            Execute = async (_, ct) =>
            {
                if (Context.Target is not { } t || t.Selected() is not ObjectElement { Content: DataTableObject current }) return;
                var headers = current.Snapshot.Columns.Select(column => column.Name).ToList();
                var choice = await sortLevels.AskAsync(new PulseOffice.UI.Controls.Sorting.SortLevelsRequest("command.deck.table.sort.title", headers, headers)
                {
                    OffersHeaderChoice = false,
                    OffersCase = false,
                    Initial = [new PulseOffice.UI.Controls.Sorting.SortLevel(Columns(current)?.First ?? 0)],
                    KeyTypes = [.. _sortKinds.Select(key => texts[key])],
                }, ct).ConfigureAwait(true);
                if (choice is null || t.CurrentSlide() is not { } slide || t.Selected() is not ObjectElement { Content: DataTableObject } element) return;
                t.Actions.EditTable(slide, element.Id, table => Sort(table, [.. choice.Levels.Select(level => (level.Column, level.Descending, level.KeyType))]));
            },
        };

    private string? CurrentStyle() =>
        styleChoices is not null && Context.Target?.Selected() is ObjectElement { Content: DataTableObject table }
            ? styleChoices.Choices().FirstOrDefault(choice => styleChoices.Find(choice.Key) is { } look && looks.Shows(table, look))?.Key
            : null;

    private CommandDefinition StyleCommand() =>
        Prototype("deck.table.style") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject },
            UnavailableReasonKeyWhen = _ => (Context.Target?.Selected() is ObjectElement { Content: DataTableObject }) ? null : "palette.unavailable.needsTable",
            RibbonControl = styleChoices?.Gallery(CurrentStyle, "deck.table.style", PreviewStyle),
            Execute = async (ctx, ct) =>
            {
                PreviewStyle(null);
                if (Context.Target is not { } t || t.Selected() is not ObjectElement { Content: DataTableObject current }) return;
                if (styleChoices?.Find(ctx.Argument) is { } look)
                {
                    if (t.CurrentSlide() is { } at && t.Selected() is ObjectElement { Content: DataTableObject } chosen)
                        t.Actions.EditTable(at, chosen.Id, table => looks.Apply(table, look, table.Style.HeaderRow, table.Style.ToBanding()));
                    return;
                }
                if (await gallery.AskAsync("command.deck.table.style.title", null, current.Style.HeaderRow, current.Style.ToBanding(), ct).ConfigureAwait(true) is not { } choice) return;
                if (t.CurrentSlide() is not { } slide || t.Selected() is not ObjectElement { Content: DataTableObject } element) return;
                t.Actions.EditTable(slide, element.Id, table => looks.Apply(table, choice.Look, choice.HeaderRow, choice.Banding));
            },
        };

    private CommandDefinition StyleOptionsCommand() =>
        Prototype("deck.table.styleOptions") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject },
            UnavailableReasonKeyWhen = _ => (Context.Target?.Selected() is ObjectElement { Content: DataTableObject }) ? null : "palette.unavailable.needsTable",
            Execute = async (_, ct) =>
            {
                if (Context.Target is not { } t || t.Selected() is not ObjectElement { Content: DataTableObject current }) return;
                var now = styleOptions.Of(current);
                var chosen = await lookOptions.AskAsync("command.deck.table.styleOptions.title", now.HeaderRow, now.Banding, ct).ConfigureAwait(true);
                if (chosen is null || chosen == now) return;
                if (t.CurrentSlide() is not { } slide || t.Selected() is not ObjectElement { Content: DataTableObject } element) return;
                t.Actions.EditTable(slide, element.Id, table => styleOptions.Apply(table, chosen));
            },
        };

    private CommandDefinition BordersCommand() =>
        Prototype("deck.table.borders") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject },
            UnavailableReasonKeyWhen = _ => (Context.Target?.Selected() is ObjectElement { Content: DataTableObject }) ? null : "palette.unavailable.needsTable",
            RibbonControl = new BorderGallerySpec(
                [.. borders.Presets.Select(preset => new RibbonChoice(preset, texts[$"command.ledger.border.{preset}.title"]) { IconKey = $"border.{preset}" })],
                [.. borders.Lines.Select(line => new RibbonChoice(line, texts[$"border.{line}"]))],
                BorderPalette,
                () => _borderPen,
                () => _lastBorder),
            Execute = async (ctx, ct) =>
            {
                if (Context.Target is not { } t || t.Selected() is not ObjectElement { Content: DataTableObject current }) return;
                if (ctx.Argument is RibbonBorder chosen)
                {
                    ApplyPreset(chosen);
                    return;
                }
                var target = borders.Target(current, CellsOf());
                var before = borders.FrameOf(current, target);
                if (await borderDialog.AskAsync("command.deck.table.borders.title", borders.Scope(target), before, ct).ConfigureAwait(true) is not { } after || after == before) return;
                if (t.CurrentSlide() is not { } slide || t.Selected() is not ObjectElement { Content: DataTableObject } element) return;
                t.Actions.EditTable(slide, element.Id, table => borders.Apply(table, borders.Target(table, CellsOf()), before, after));
            },
        };

    public void PreviewStyle(string? key)
    {
        if (_styleHover is not null && !_styleHover.Showing) _styleHover = null;
        _styleHover?.Revert();
        _styleHover = null;
        if (key is null || styleChoices?.Find(key) is not { } look || Context.Target is not { } t || t.Actions.IsReadOnly
            || t.CurrentSlide() is not { } slide || t.Selected() is not ObjectElement { Content: DataTableObject } element) return;
        _styleHover = new PulseOffice.UI.Controls.Panels.LivePreviewSession(t.Actions.History, texts["deck.action.editTable"]);
        _styleHover.Show(() => t.Actions.EditTable(slide, element.Id, table => looks.Apply(table, look, table.Style.HeaderRow, table.Style.ToBanding())));
    }

    public void ApplyPreset(RibbonBorder chosen)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        _lastBorder = chosen.Preset;
        _borderPen = new RibbonBorderPen(chosen.Line, chosen.ColorHex);
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide || t.Selected() is not ObjectElement { Content: DataTableObject } element) return;
        t.Actions.EditTable(slide, element.Id, table =>
        {
            var target = borders.Target(table, CellsOf());
            var before = borders.FrameOf(table, target);
            var after = borders.Preset(before, target, chosen.Preset, chosen.Line, chosen.ColorHex);
            return after == before ? table : borders.Apply(table, target, before, after);
        });
    }

    private RibbonPalette BorderPalette()
    {
        if (palettes is null) return RibbonPalette.Empty;
        var scheme = Context.Target is { } t && t.CurrentSlide() is { } slide ? t.Deck.ThemeOf(slide).Colors : new ColorScheme();
        return palettes.Build(
        [
            Hex(scheme.Background), Hex(scheme.Text), Hex(scheme.Background2), Hex(scheme.Text2),
            Hex(scheme.Accent1), Hex(scheme.Accent2), Hex(scheme.Accent3),
            Hex(scheme.Accent4), Hex(scheme.Accent5), Hex(scheme.Accent6),
        ]);
    }

    private string Hex(uint argb) => new ArgbColor(argb).ToHashedHex();

    private CommandDefinition VerticalAlign(string id, CellVerticalAlign align) =>
        Table(id, table => table with
        {
            CellFormats = merging.WithVerticalAlign(table.CellFormats,
                CellsOf() ?? new TableCellRange(0, 0, table.Snapshot.Rows.Count - 1, table.Snapshot.Columns.Count - 1), align),
        });

    private CommandDefinition CellLayoutCommand() =>
        Prototype("deck.table.cellLayout") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject },
            UnavailableReasonKeyWhen = _ => (Context.Target?.Selected() is ObjectElement { Content: DataTableObject }) ? null : "palette.unavailable.needsTable",
            Execute = (_, _) =>
            {
                format?.Open(PulseOffice.UI.Controls.Formatting.TableFormatSections.SizeKey);
                return Task.CompletedTask;
            },
        };

    private CommandDefinition DeleteCommand() =>
        Prototype("deck.table.delete") with
        {
            Irreversible = true,
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject },
            UnavailableReasonKeyWhen = _ => (Context.Target?.Selected() is ObjectElement { Content: DataTableObject }) ? null : "palette.unavailable.needsTable",
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } slide
                    && t.Selected() is ObjectElement { Content: DataTableObject } element)
                    t.Actions.DeleteObject(slide, element);
                return Task.CompletedTask;
            },
        };

    private CommandDefinition EditCommand() =>
        Prototype("deck.table.edit") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject },
            UnavailableReasonKeyWhen = _ => (Context.Target?.Selected() is ObjectElement { Content: DataTableObject }) ? null : "palette.unavailable.needsTable",
            Execute = (_, ct) => EditAsync(ct),
        };

    private async Task EditAsync(CancellationToken ct)
    {
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide) return;
        if (t.Selected() is not ObjectElement { Content: DataTableObject table } element) return;
        if (t.EditTableCell()) return;

        var edited = await dialogs.ShowAsync<PulseOffice.Data.UI.TableEdit>(
            new PulseOffice.Data.UI.TableEditorView(table, texts),
            new PulseOffice.UI.Controls.Services.DialogOptions { TitleKey = "command.deck.table.edit.title", PreferredWidth = 700 },
            ct).ConfigureAwait(true);

        if (edited is null || !Holds(t, slide, element)) return;

        t.Actions.ReplaceTable(slide, element.Id, edited.Snapshot, edited.Merges, edited.CellFormats);
    }

    private TableCellRange? CellsOf() =>
        Context.Target is { } t && t.Options.TableCells is { } cells
        && t.Selected() is ObjectElement { Content: DataTableObject } element
        && element.Id == cells.ElementId
            ? cells.Range
            : null;

    private (int First, int Last)? Rows(DataTableObject table) => CellsOf()?.DataRows(table.Snapshot.Rows.Count);

    private (int First, int Last)? Columns(DataTableObject table) => CellsOf()?.Columns(table.Snapshot.Columns.Count);

    private DataTableObject AddRow(DataTableObject table) =>
        structure.InsertRow(table, Rows(table) is { } rows ? rows.Last + 1 : table.Snapshot.Rows.Count);

    private DataTableObject InsertRowAbove(DataTableObject table) =>
        structure.InsertRow(table, Rows(table) is { } rows ? rows.First : 0);

    private DataTableObject InsertColumnLeft(DataTableObject table) =>
        structure.InsertColumn(table, Columns(table) is { } columns ? columns.First : 0,
            new DataColumn(string.Empty, DataValueKind.Text));

    private bool CanRemoveRows(DataTableObject table)
    {
        var count = table.Snapshot.Rows.Count;
        var (first, last) = Rows(table) ?? (count - 1, count - 1);
        return count > 1 && last - first + 1 < count;
    }

    private bool CanRemoveColumns(DataTableObject table)
    {
        var count = table.Snapshot.Columns.Count;
        var (first, last) = Columns(table) ?? (count - 1, count - 1);
        return count > 1 && last - first + 1 < count;
    }

    private DataTableObject RemoveRow(DataTableObject table)
    {
        var snapshot = table.Snapshot;
        if (snapshot.Rows.Count <= 1) return table;
        var (first, last) = Rows(table) ?? (snapshot.Rows.Count - 1, snapshot.Rows.Count - 1);
        return last - first + 1 >= snapshot.Rows.Count ? table : structure.DeleteRows(table, first, last);
    }

    private DataTableObject AddColumn(DataTableObject table)
    {
        var snapshot = table.Snapshot;
        var at = Columns(table) is { } columns ? columns.Last + 1 : snapshot.Columns.Count;
        return structure.InsertColumn(table, at,
            new DataColumn(string.Empty, DataValueKind.Text));
    }

    private DataTableObject RemoveColumn(DataTableObject table)
    {
        var snapshot = table.Snapshot;
        if (snapshot.Columns.Count <= 1) return table;
        var (first, last) = Columns(table) ?? (snapshot.Columns.Count - 1, snapshot.Columns.Count - 1);
        return last - first + 1 >= snapshot.Columns.Count ? table : structure.DeleteColumns(table, first, last);
    }

    private CommandDefinition Select(string id, Func<DataTableObject, TableCellRange, TableCellRange> extend) =>
        Prototype(id) with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject },
            UnavailableReasonKeyWhen = _ => (Context.Target?.Selected() is ObjectElement { Content: DataTableObject }) ? null : "palette.unavailable.needsTable",
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.Selected() is ObjectElement { Content: DataTableObject table } element)
                {
                    var range = t.Options.TableCells is { } cells && cells.ElementId == element.Id ? cells.Range : new TableCellRange(0, 0, 0, 0);
                    t.Options.SetTableCells((element.Id, extend(table, range)));
                }
                return Task.CompletedTask;
            },
        };

    private void KeepCellsInside(DeckTarget target, Slide slide, string elementId)
    {
        if (target.Options.TableCells is not { } cells || cells.ElementId != elementId) return;
        if (slide.Find(elementId) is not ObjectElement { Content: DataTableObject table }) return;
        var clamped = cells.Range.ClampedTo(table.Snapshot.Rows.Count, table.Snapshot.Columns.Count);
        target.Options.SetTableCells(clamped is { } range ? (elementId, range) : null);
    }

    private CommandDefinition Table(string id, Func<DataTableObject, DataTableObject> change, Func<DataTableObject, bool>? applicable = null) =>
        Prototype(id) with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.Selected() is ObjectElement { Content: DataTableObject table }
                && (applicable?.Invoke(table) ?? true),
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } slide
                    && t.Selected() is ObjectElement { Content: DataTableObject } element)
                {
                    t.Actions.EditTable(slide, element.Id, change);
                    KeepCellsInside(t, slide, element.Id);
                }
                return Task.CompletedTask;
            },
        };
}
