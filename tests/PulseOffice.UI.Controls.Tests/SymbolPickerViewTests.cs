using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class SymbolPickerViewTests
{
    [Fact]
    public Task SearchFindsACodePointAndAChosenSymbolBecomesRecent() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var recents = new SymbolRecents();
        var picker = new SymbolPickerView(new TextCatalog(), recents);
        object? chosen = null;
        picker.Completed += (_, glyph) => chosen = glyph;

        picker.Search("U+2192");
        Assert.Equal(["→"], picker.Shown);

        picker.Choose("→");
        Assert.Equal(new SymbolChoice("→", null), chosen);
        Assert.Equal(["→"], recents.All);

        picker.Search(string.Empty);
        Assert.True(picker.Shown.Count > 10);
    }, CancellationToken.None);
}
