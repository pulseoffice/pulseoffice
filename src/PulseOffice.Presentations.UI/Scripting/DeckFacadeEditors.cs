using PulseOffice.Document.Embedding;

namespace PulseOffice.Presentations.UI.Scripting;

public sealed partial class DeckFacade
{
    public bool RenameMaster(string master, string name) => Edit(masters.RenameMaster(master, name));

    public bool RenameLayout(string master, string layout, string name) => Edit(masters.RenameLayout(master, layout, name));

    public string DuplicateLayout(string master, string layout, string name) => Edit(masters.DuplicateLayout(master, layout, name));

    public bool DeleteLayout(string master, string layout) => Edit(masters.DeleteLayout(master, layout));

    public int DeleteUnusedLayouts() => Edit(masters.DeleteUnusedLayouts());

    public bool DeleteMaster(string master) => Edit(masters.DeleteMaster(master));

    public int DeleteUnusedMasters() => Edit(masters.DeleteUnusedMasters());

    public bool ApplyLayout(double number, string master, string layout)
    {
        var apply = masters.ApplyLayout(master, layout);
        return Edit(target => apply(target, Existing(number)));
    }

    public bool SetPlaceholderText(string master, string layout, string role, string text) => Edit(masters.SetPlaceholderText(master, layout, role, text));

    public bool SetPlaceholderFormat(string master, string layout, string role, bool bold, bool italic, double sizePt, string hex, string align) =>
        Edit(masters.SetPlaceholderFormat(master, layout, role, bold, italic, sizePt, hex, align));

    public bool SetMasterBackground(string master, string hex) => Edit(masters.SetMasterBackground(master, hex));

    public bool SetLayoutBackground(string master, string layout, string role) => Edit(masters.SetLayoutBackground(master, layout, role));

    public bool SetTableCell(double number, double shape, double row, double column, string text) => EditTable(number, shape, tables.SetTableCell(row, column, text));

    public bool InsertTableRows(double number, double shape, double row, double count) => EditTable(number, shape, tables.InsertTableRows(row, count));

    public bool DeleteTableRows(double number, double shape, double row, double count) => EditTable(number, shape, tables.DeleteTableRows(row, count));

    public bool InsertTableColumns(double number, double shape, double column, double count) => EditTable(number, shape, tables.InsertTableColumns(column, count));

    public bool DeleteTableColumns(double number, double shape, double column, double count) => EditTable(number, shape, tables.DeleteTableColumns(column, count));

    public bool MergeTableCells(double number, double shape, double row, double column, double lastRow, double lastColumn) =>
        EditTable(number, shape, tables.MergeTableCells(row, column, lastRow, lastColumn));

    public bool SplitTableCell(double number, double shape, double row, double column) => EditTable(number, shape, tables.SplitTableCell(row, column));

    public bool SetTableCellRuns(double number, double shape, double row, double column, string runs) => EditTable(number, shape, tables.SetTableCellRuns(row, column, runs));

    public bool SetTableCellFill(double number, double shape, double row, double column, double lastRow, double lastColumn, string hex) =>
        EditTable(number, shape, tables.SetTableCellFill(row, column, lastRow, lastColumn, hex));

    public bool SetTableCellBorders(double number, double shape, double row, double column, double lastRow, double lastColumn, string hex, double widthPt) =>
        EditTable(number, shape, tables.SetTableCellBorders(row, column, lastRow, lastColumn, hex, widthPt));

    public bool SetTableCellMargins(double number, double shape, double row, double column, double lastRow, double lastColumn, double leftPt, double rightPt, double topPt, double bottomPt) =>
        EditTable(number, shape, tables.SetTableCellMargins(row, column, lastRow, lastColumn, leftPt, rightPt, topPt, bottomPt));

    public bool SetTableCellDirection(double number, double shape, double row, double column, double lastRow, double lastColumn, string direction) =>
        EditTable(number, shape, tables.SetTableCellDirection(row, column, lastRow, lastColumn, direction));

    public bool SetTableStyle(double number, double shape, string style) => EditTable(number, shape, tables.SetTableStyle(style));

    public bool SetTableBanding(double number, double shape, bool headerRow, bool bandedRows, bool bandedColumns, bool firstColumn, bool lastColumn, bool totalRow) =>
        EditTable(number, shape, tables.SetTableBanding(headerRow, bandedRows, bandedColumns, firstColumn, lastColumn, totalRow));

    public int InsertImage(double number, string path) => Inserted(number, insertions.InsertImage(path));

    public int InsertMedia(double number, string path)
    {
        var media = insertions.Media(path);
        var deck = Read(() => Open().Deck);
        MediaLook? look = null;
        Complete(async () => look = await insertions.LookAsync(deck, media).ConfigureAwait(true));
        return Inserted(number, insertions.InsertMedia(media, look));
    }

    public int InsertChart(double number, string path, string kind) => Inserted(number, insertions.InsertChart(path, kind));

    public int InsertTable(double number, double rows, double columns) => Inserted(number, insertions.InsertTable(rows, columns));

    public int AddTextBox(double number, string text, double leftCm, double topCm, double widthCm, double heightCm) =>
        Inserted(number, insertions.AddTextBox(text, leftCm, topCm, widthCm, heightCm));

    public int AddShape(double number, string kind, double leftCm, double topCm, double widthCm, double heightCm) =>
        Inserted(number, insertions.AddShape(kind, leftCm, topCm, widthCm, heightCm));

    private bool Edit(Action<DeckTarget> edit)
    {
        Change(() => edit(Writable()));
        return true;
    }

    private T Edit<T>(Func<DeckTarget, T> edit)
    {
        var result = default(T)!;
        Change(() => result = edit(Writable()));
        return result;
    }

    private bool EditTable(double number, double shape, Func<DataTableObject, DataTableObject> change)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            if (Shape(slide, shape) is not ObjectElement { Content: DataTableObject current } element)
                throw new ArgumentException($"Shape {Number(shape)} of slide {Number(number)} is not a table.", nameof(shape));
            var changed = change(current);
            target.Actions.EditTable(slide, element.Id, _ => changed);
        });
        return true;
    }

    private int Inserted(double number, Func<DeckTarget, Slide, SlideElement> insert)
    {
        var position = 0;
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var element = insert(target, slide);
            position = Ordered(slide).FindIndex(candidate => candidate.Id == element.Id) + 1;
        });
        return position;
    }
}
