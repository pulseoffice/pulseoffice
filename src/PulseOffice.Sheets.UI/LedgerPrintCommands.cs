using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Foundation.Pages;
using System.Globalization;
using PulseOffice.Formats.Pdf;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Printing;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Printing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerPrintCommands(
    IActiveSheetContext context,
    IPaperCatalog papers,
    ISheetPrintDocumentBuilder builder,
    IDialogService dialogs,
    IStatusBarService status,
    PageLayout.SheetPageSetupServices pageServices,
    Dialogs.ISheetReferenceSources sources,
    Dialogs.ISheetReferenceReader reader,
    PulseOffice.Shell.IDocumentWorkspace workspace,
    ITextCatalog texts,
    PageLayout.IPrintTitleReferences? titles = null) : LedgerCommandSet(context)
{
    private readonly PageLayout.IPrintTitleReferences _titles = titles ?? new PageLayout.PrintTitleReferences();

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.print.pageSetup") with
        {
            MenuPath = "format/page",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => PageSetupAsync(ct),
        },
    ];

    public IPrintableDocument? BuildDocument(string documentName) => builder.Build(documentName);

    private async Task PageSetupAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        var current = workbook.PageStyles.For(sheet).Setup;

        var input = new PageLayout.SheetPageSetupInput(
            current, papers.All,
            string.Join("; ", sheet.PrintRanges.Select(range => range.ToString())),
            _titles.Text(sheet.PrintTitleRows, StructureAxis.Rows), _titles.Text(sheet.PrintTitleColumns, StructureAxis.Columns),
            sheet.Name, workspace.Active?.Title ?? sheet.Name,
            sources.For(Dialogs.ReferenceShape.RangeList),
            TitleSource(workbook, StructureAxis.Rows), TitleSource(workbook, StructureAxis.Columns));
        var view = new PageLayout.SheetPageSetupView(input, pageServices, texts);

        var result = await dialogs.ShowAsync<PageLayout.SheetPageSetupResult>(
            view.Build(),
            new DialogOptions { TitleKey = "dialog.pageSetup.title", PreferredWidth = 760 }, ct)
            .ConfigureAwait(true);

        if (result is null) return;

        IReadOnlyList<CellRange> areas = [];
        if (result.PrintArea.Length > 0)
        {
            if (reader.Read(workbook, result.PrintArea, Context.SheetIndex, Dialogs.ReferenceShape.RangeList) is not { } references
                || references.Any(reference => reference.SheetIndex != Context.SheetIndex))
            {
                status.Report(texts["status.analysis.badReference"], NotificationSeverity.Error);
                return;
            }
            areas = [.. references.Select(reference => reference.Range)];
        }

        var setup = result.Setup;
        if (setup.ContentArea.Width.Value <= 0 || setup.ContentArea.Height.Value <= 0)
        {
            status.Report(texts["status.page.marginsTooLarge"], NotificationSeverity.Error);
            return;
        }
        var areasBefore = sheet.PrintRanges.ToList();
        var rowsBefore = sheet.PrintTitleRows;
        var columnsBefore = sheet.PrintTitleColumns;
        if (Band(workbook, result.RepeatRows, StructureAxis.Rows) is not { } rowsAfter
            || Band(workbook, result.RepeatColumns, StructureAxis.Columns) is not { } columnsAfter)
        {
            status.Report(texts["status.analysis.badReference"], NotificationSeverity.Error);
            return;
        }
        var sheetChanged = !areasBefore.SequenceEqual(areas) || rowsBefore != rowsAfter || columnsBefore != columnsAfter;
        if (setup == current && !sheetChanged) return;

        var previousName = sheet.PageStyleName;
        var name = workbook.PageStyles.OwnNameFor(sheet, workbook.Sheets);
        var previousStyle = workbook.PageStyles.Find(name);

        void Areas(IEnumerable<CellRange> ranges, PrintTitleBand rows, PrintTitleBand columns)
        {
            sheet.PrintRanges.Clear();
            sheet.PrintRanges.AddRange(ranges);
            sheet.PrintTitleRows = rows;
            sheet.PrintTitleColumns = columns;
        }

        void Redo()
        {
            if (setup != current)
            {
                workbook.PageStyles.Define(name, setup);
                sheet.PageStyleName = name;
            }
            Areas(areas, rowsAfter, columnsAfter);
        }

        void Undo()
        {
            if (setup != current)
            {
                if (previousStyle is not null) workbook.PageStyles.Define(previousStyle.Name, previousStyle.Setup, previousStyle.IsBuiltIn);
                else workbook.PageStyles.Remove(name);
                sheet.PageStyleName = previousName;
            }
            Areas(areasBefore, rowsBefore, columnsBefore);
        }

        Redo();

        Context.History?.Push(new PulseOffice.Document.Commands.DelegateAction(
            texts["dialog.pageSetup.title"], redo: Redo, undo: Undo));

        status.Report(texts.Format("status.page.saved", sheet.Name));
    }

    private PrintTitleBand? Band(Workbook workbook, string text, StructureAxis axis) =>
        _titles.Read(text, axis)
        ?? (reader.ReadLocal(workbook, text, Context.SheetIndex, Dialogs.ReferenceShape.Range) is { } range ? _titles.Of(range, axis) : null);

    private PulseOffice.UI.Controls.IReferenceSource TitleSource(Workbook workbook, StructureAxis axis) =>
        new PrintTitleSource(text => Band(workbook, text, axis) is not null, sources.Picker(Dialogs.ReferenceShape.Range));

    private sealed class PrintTitleSource(Func<string, bool> valid, PulseOffice.UI.Controls.References.IReferencePicker picker)
        : PulseOffice.UI.Controls.IReferenceSource
    {
        public bool IsValid(string text) => valid(text);

        public PulseOffice.UI.Controls.References.IReferencePicker? Picker { get; } = picker;
    }
}
