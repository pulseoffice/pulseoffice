using PulseOffice.Localization;
using PulseOffice.UI.Controls.TextFormat;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round371OutlinePresetTests
{
    [Fact]
    public void Heading_presets_fit_without_scrolling_and_only_the_full_outline_previews_sub_levels()
    {
        var request = new ListFormatRequest([new ListLevelFormat(ListNumbering.Arabic)], 0,
            [.. Enum.GetValues<ListNumbering>().Where(numbering => numbering != ListNumbering.Bullet)], ListFeatures.Affixes, ListSampleMode.Headings);

        var presets = new ListPresetCatalog(new TextCatalog(UiLanguage.English)).Presets(request);

        Assert.True(presets.Count <= 8);
        Assert.Equal("1.1", Assert.Single(presets, preset => preset.Outlined).Caption);
    }
}
