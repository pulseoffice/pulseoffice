using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round410PortalReadOnlyLabelTests
{
    [Theory]
    [InlineData("en", "system")]
    [InlineData("it", "sistema")]
    [InlineData("de", "system")]
    [InlineData("es", "sistema")]
    [InlineData("fr", "système")]
    public void Our_read_only_box_says_the_system_box_beside_it_is_not_honoured(UiLanguage language, string system)
    {
        var label = new TextCatalog(language)["dialog.open.readOnlyChoice"];

        Assert.Contains("PulseOffice", label, StringComparison.Ordinal);
        Assert.Contains(system, label, StringComparison.OrdinalIgnoreCase);
    }
}
