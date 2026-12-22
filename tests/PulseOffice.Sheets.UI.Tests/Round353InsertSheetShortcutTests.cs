using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round353InsertSheetShortcutTests
{
    private static T Fake<T>() where T : class => System.Reflection.DispatchProxy.Create<T, LedgerCommandsAuditTests.Inert>();

    [Fact]
    public void Shift_F11_inserts_a_sheet()
    {
        var texts = new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English);
        var commands = new LedgerSheetCommands(new ActiveSheetContext(), Fake<IDialogService>(), Fake<IStatusBarService>(), texts,
            new Engine.Operations.SheetDuplicator(), Fake<Engine.Operations.ISheetRenaming>(),
            new Engine.Operations.ChartSheetReferences(), new WorksheetTabPolicy(),
            new DataDialogs.LedgerDialogKit(texts, Fake<PulseOffice.UI.Icons.IIconCatalog>(), new PulseOffice.UI.Controls.Dialogs.HelpTextSplitter()),
            Fake<IRibbonPaletteBuilder>());

        Assert.Equal("Shift+F11", commands.GetCommands().Single(command => command.Id.Value == "ledger.worksheet.insert").DefaultGesture);
    }
}
