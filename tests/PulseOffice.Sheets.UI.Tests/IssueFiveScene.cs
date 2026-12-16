using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.UI.Controls.Popovers;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.Tests;

internal sealed class IssueFiveScene
{
    private static readonly Engine.Recalculation.ICalculationEngineFactory Engines =
        new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();

    public IssueFiveScene(CellRange selection)
    {
        Selection = selection;
        Workbook = Workbook.CreateDefault();
        Context.Attach(new SheetTarget
        {
            Workbook = Workbook,
            SheetIndex = 0,
            History = History,
            Engine = Engines.Create(Workbook),
            Selection = () => Selection,
            WriteSelection = range => Selection = range,
            ReadViewOption = _ => false,
            WriteViewOption = (_, _) => { },
            Refresh = () => { },
            FreezePanes = (_, _) => { },
            SplitPanes = (_, _) => { },
            ReadPanesSplit = () => false,
            ApplyRowFilter = (_, _) => { },
            ReadZoom = () => 1,
            WriteZoom = _ => { },
            ReadSelectedObject = () => null,
            ReadSelectedObjects = () => [],
            WriteSelectedObjects = _ => { },
            SelectSheet = _ => { },
            WriteSelectedObject = _ => { },
        });
    }

    public static PulseOffice.Localization.TextCatalog Texts { get; } = new(PulseOffice.Localization.UiLanguage.English);

    public CellRange Selection { get; set; }

    public Workbook Workbook { get; }

    public Worksheet Sheet => Workbook.Sheets[0];

    public UndoStack History { get; } = new();

    public ActiveSheetContext Context { get; } = new();
}

internal sealed class AnsweringPopovers(Dictionary<string, object>? answer) : IPopoverService
{
    public Control? Shown { get; private set; }

    public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
    {
        Shown = content;
        return Task.FromResult(answer is TResult typed ? typed : default);
    }
}
