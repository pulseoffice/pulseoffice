using PulseOffice.Localization;
using PulseOffice.UI.Controls.TextFormat;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round359ChapterPresetTests
{
    [Fact]
    public void The_full_outline_preset_numbers_every_level_with_its_parents()
    {
        var catalog = new ListPresetCatalog(new TextCatalog(UiLanguage.Italian));
        ListLevelFormat[] levels = [.. Enumerable.Range(0, 3).Select(_ => new ListLevelFormat(ListNumbering.None))];
        var presets = catalog.Presets(new ListFormatRequest(levels, 0, [ListNumbering.None, ListNumbering.Arabic], ListFeatures.All, ListSampleMode.Headings));

        var applied = catalog.Apply(levels, 0, presets.Single(preset => preset.Caption == "1.1"));

        Assert.Equal([1, 2, 3], applied.Select(level => level.DisplayLevels));
        Assert.All(applied, level => Assert.Equal(ListNumbering.Arabic, level.Numbering));
    }
}
