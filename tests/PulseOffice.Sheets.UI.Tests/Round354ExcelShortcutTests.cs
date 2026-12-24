using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Exchange;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round354ExcelShortcutTests
{
    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    private static readonly PulseOffice.Localization.TextCatalog Texts = new(PulseOffice.Localization.UiLanguage.English);

    [Fact]
    public void Excel_dialog_shortcuts_are_bound()
    {
        var paste = new LedgerPasteCommands(Fake<ISheetClipboardService>(), Fake<PulseOffice.Exchange.IObjectExchange>(), Fake<IExchangePasteChooser>(),
            Fake<IDialogService>(), new DataDialogs.LedgerDialogKit(Texts, Fake<PulseOffice.UI.Icons.IIconCatalog>(), new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter()),
            Fake<DataDialogs.IPasteSketcher>()).GetCommands();
        var functions = new LedgerFunctionCommands(new ActiveSheetContext(), Fake<Engine.Evaluation.Functions.IFunctionRegistry>(), Fake<IDialogService>(), Texts,
            Fake<IFormulaLocalization>(), Fake<IFunctionCategoryLooks>(), Fake<PulseOffice.UI.Icons.IIconCatalog>(), Fake<Engine.Operations.ISheetAutoSum>(), Fake<IStatusBarService>()).GetCommands();
        var tools = new LedgerSheetToolsCommands(new ActiveSheetContext(), new Engine.Operations.SheetOutline(), new Engine.Operations.SheetSnapshots(),
            Fake<PulseOffice.UI.Controls.Popovers.IPopoverService>(), Fake<IStatusBarService>(), Texts).GetDialogCommands();

        Assert.Contains("Ctrl+Alt+V", paste.Single(command => command.Id.Value == "ledger.clipboard.pasteSpecial").SecondaryGestures);
        Assert.Contains("Shift+F3", functions.Single(command => command.Id.Value == "ledger.formula.wizard").SecondaryGestures);
        Assert.Equal("Ctrl+G", tools.Single(command => command.Id.Value == "ledger.edit.goToReference").DefaultGesture);
    }
}
