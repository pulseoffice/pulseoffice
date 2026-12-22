using Avalonia.Controls;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Document.Commands;
using PulseOffice.Platform;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round354XmlSourceWizardTests
{
    private static readonly PulseOffice.Testing.UiThreadSession Session = PulseOffice.Testing.UiThreadSession.StartNew(typeof(LedgerHeadlessApp));

    private static readonly PulseOffice.Localization.ITextCatalog Texts =
        new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);

    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private sealed class ScriptedDialogs(params object?[] answers) : IDialogService
    {
        private readonly Queue<object?> _answers = new(answers);

        public int Shown { get; private set; }

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            Shown++;
            return Task.FromResult((TResult?)(_answers.Count > 0 ? _answers.Dequeue() : null));
        }

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result) { }
    }

    private sealed class Sources : Dialogs.ISheetReferenceSources
    {
        public PulseOffice.UI.Controls.IReferenceSource For(Dialogs.ReferenceShape shape) => Fake<PulseOffice.UI.Controls.IReferenceSource>();

        public PulseOffice.UI.Controls.References.IReferencePicker Picker(Dialogs.ReferenceShape shape) => Fake<PulseOffice.UI.Controls.References.IReferencePicker>();

        public PulseOffice.UI.Controls.IReferenceSource ForExpression() => Fake<PulseOffice.UI.Controls.IReferenceSource>();
    }

    [Fact]
    public Task A_refused_destination_brings_the_wizard_back_with_the_choices_kept() => Session.Dispatch(async () =>
    {
        var workbook = Workbook.CreateDefault();
        var context = new ActiveSheetContext();
        var engines = new ServiceCollection().AddSheetsEngine().BuildServiceProvider().GetRequiredService<Engine.Recalculation.ICalculationEngineFactory>();
        var selection = CellRange.Single(CellAddress.First);
        context.Attach(new SheetTarget
        {
            Workbook = workbook, SheetIndex = 0, History = new UndoStack(), Engine = engines.Create(workbook),
            Selection = () => selection, WriteSelection = range => selection = range,
            ReadViewOption = _ => false, WriteViewOption = (_, _) => { }, Refresh = () => { },
            FreezePanes = (_, _) => { }, SplitPanes = (_, _) => { }, ReadPanesSplit = () => false,
            ApplyRowFilter = (_, _) => { }, ReadZoom = () => 1, WriteZoom = _ => { },
            ReadSelectedObject = () => null, ReadSelectedObjects = () => [], WriteSelectedObjects = _ => { },
            SelectSheet = _ => { }, WriteSelectedObject = _ => { },
        });
        var dialogs = new ScriptedDialogs(new Dictionary<string, object> { ["file"] = "data.xml", ["destination"] = "nowhere" });
        var commands = new LedgerTailCommands(context, dialogs, Fake<IStatusBarService>(), Texts,
            new Engine.Operations.WorkbookCheckpoints(new Engine.Operations.SheetSnapshots()), Fake<ExternalData.IExternalDataService>(),
            Fake<Engine.Operations.IExternalDataWriter>(), Fake<PulseOffice.Shell.IDocumentWorkspace>(), Fake<IFileDialogService>(),
            Fake<ExternalData.IExternalLinkSchedule>(), Fake<PulseOffice.Data.UI.ITabularSnapshots>(), Fake<PulseOffice.Data.UI.IDataTableRenderer>(),
            new Sources(), Fake<Dialogs.ISheetReferenceReader>(), null!, new Engine.Operations.DefinedNameRules());

        await commands.GetCommands().Single(command => command.Id.Value == "ledger.data.xmlSource").Execute(null!, TestContext.Current.CancellationToken);

        Assert.Equal(2, dialogs.Shown);
    }, TestContext.Current.CancellationToken);
}
