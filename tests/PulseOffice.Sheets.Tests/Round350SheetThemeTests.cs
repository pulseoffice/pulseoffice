using PulseOffice.Document.Themes;
using PulseOffice.Sheets.Styling;
using Xunit;

namespace PulseOffice.Sheets.Tests;

public sealed class Round350SheetThemeTests
{
    [Fact]
    public void The_applied_theme_is_recognised_from_the_accent_styles()
    {
        var workbook = Workbook.CreateDefault();
        var palettes = new ThemePalettes();
        var applier = new SheetThemeApplier(new CellStyleDelta());

        Assert.Equal("neutral", applier.Current(workbook, palettes.All)?.Key);
        applier.Apply(workbook, palettes.Find("warm")!);
        Assert.Equal("warm", applier.Current(workbook, palettes.All)?.Key);
    }
}
