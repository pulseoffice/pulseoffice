using PulseOffice.Localization;
using PulseOffice.Sheets.UI.Conditional;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round358ConditionalGalleryNamesTests
{
    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void Every_data_bar_has_its_own_translated_name(UiLanguage language)
    {
        var texts = new TextCatalog(language);
        var gallery = new ConditionalGallery(
            new ConditionalRuleCatalog(), new ConditionalPainting(new PulseOffice.Drawing.ConditionalIcons.ConditionalIconCatalog(), new IconPainter()));

        var bars = gallery.Choices(texts).Where(choice => choice.Key.StartsWith("bar.", StringComparison.Ordinal)).Select(choice => choice.Title).ToList();

        Assert.Equal(12, bars.Distinct().Count());
        Assert.All(bars, title => Assert.DoesNotMatch("[0-9]", title));
        if (language == UiLanguage.Italian) Assert.Contains("Barra sfumata blu", bars);
    }
}
