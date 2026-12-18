using PulseOffice.Document.Forms;
using PulseOffice.Localization;
using PulseOffice.Scripting;
using PulseOffice.Scripting.Editor;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class BoundMacroFailureTests
{
    private readonly NotificationHistory _history = new(TimeProvider.System);
    private readonly Workbook _workbook = Workbook.CreateDefault();

    private BoundMacroNotices Notices() =>
        new(new StatusBarService(TimeProvider.System, new NotificationCenter(TimeProvider.System), _history), new TextCatalog(UiLanguage.English));

    [Fact]
    public async Task A_failing_sheet_event_macro_is_shown_with_its_error()
    {
        _workbook.Macros.Store(new DocumentMacro("OnChange", MacroLanguage.JavaScript, "boom()"));
        _workbook.Sheets[0].Events.Bind(SheetEventKind.ContentChanged, "OnChange");

        await new SheetEventRunner(new FakeGlobals(), new Failing(), Notices())
            .RaiseAsync(_workbook, _workbook.Sheets[0], SheetEventKind.ContentChanged, null, TestContext.Current.CancellationToken);

        var shown = Assert.Single(_history.Entries).Notification;
        Assert.Equal(NotificationSeverity.Warning, shown.Severity);
        Assert.Contains("OnChange", shown.Message, StringComparison.Ordinal);
        Assert.Contains("boom is not defined", shown.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_sheet_event_bound_to_a_missing_macro_is_shown_and_not_run()
    {
        _workbook.Sheets[0].Events.Bind(SheetEventKind.Activated, "Gone");
        var runner = new Failing();

        await new SheetEventRunner(new FakeGlobals(), runner, Notices())
            .RaiseAsync(_workbook, _workbook.Sheets[0], SheetEventKind.Activated, null, TestContext.Current.CancellationToken);

        Assert.Equal(0, runner.Runs);
        Assert.Contains("Gone", Assert.Single(_history.Entries).Notification.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_successful_run_shows_nothing()
    {
        Notices().Report("Fine", new ScriptResult(true, null, [], TimeSpan.Zero));

        Assert.Empty(_history.Entries);
    }

    private sealed class FakeGlobals : Scripting.IScriptGlobals
    {
        public Scripting.SheetFacade Sheet => null!;

        public PulseOffice.Foundation.Modules.ModuleKind Module => PulseOffice.Foundation.Modules.ModuleKind.Sheets;

        public IReadOnlyDictionary<string, object> Globals { get; } = new Dictionary<string, object> { ["files"] = new object() };
    }

    private sealed class Failing : IDocumentMacroRunner
    {
        public int Runs { get; private set; }

        public Task<ScriptResult?> RunAsync(DocumentMacroCall call, CancellationToken ct = default)
        {
            Runs++;
            var error = new ScriptDiagnostic(ScriptDiagnosticSeverity.Error, "boom is not defined", default, default);
            return Task.FromResult<ScriptResult?>(new ScriptResult(false, null, [error], TimeSpan.Zero));
        }
    }
}
