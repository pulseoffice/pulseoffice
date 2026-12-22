using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round354PrintScopeTests
{
    [Fact]
    public void Printing_starts_on_the_active_sheet()
    {
        var operations = new LedgerDocumentOperations(new ActiveSheetContext(), null!, null!, null!, null!, null!, null!, null!,
            new PulseOffice.Localization.TextCatalog(PulseOffice.Localization.UiLanguage.English));

        var profile = operations.Print(null!);

        Assert.Equal(1, profile.InitialLayout);
        Assert.Equal("Active sheet", profile.Layouts[profile.InitialLayout]);
    }
}
