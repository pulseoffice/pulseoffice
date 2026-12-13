using Avalonia.Media;
using PulseOffice.Typography.Sources;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class FontSubstitutionTests
{
    private sealed class Installed(params string[] families) : IInstalledFontNames
    {
        public IReadOnlyList<string> Families => families;
    }

    private sealed class Order : IFontFaceOrder
    {
        public List<string> Settled { get; } = [];

        public void Settle(string family) => Settled.Add(family);
    }

    private static FontFamilyMappingTable Applied(params string[] families)
    {
        var table = new FontFamilyMappingTable();
        new MissingFontSubstitution(table, new MetricCompatibleSubstitutes(), new Installed(families)).Apply();
        return table;
    }

    [Theory]
    [InlineData("Calibri", "Carlito")]
    [InlineData("Calibri", "Liberation Sans")]
    [InlineData("Cambria", "Liberation Serif")]
    public void A_missing_family_is_drawn_everywhere_with_its_installed_substitute(string missing, string installed)
    {
        Assert.True(Applied("Noto Sans", installed).TryGetValue(missing, out var mapped));
        Assert.Equal(installed, mapped.Name);
    }

    [Fact]
    public void An_installed_family_is_never_mapped() =>
        Assert.False(Applied("Calibri", "Carlito").ContainsKey("Calibri"));

    [Fact]
    public Task A_substituted_family_does_not_count_as_embedded() => MacroEventsViewTests.Session.Dispatch(() =>
        Assert.False(new RuntimeFonts(Applied("Carlito")).Contains("Calibri")), CancellationToken.None);

    [Fact]
    public void Looking_a_family_up_settles_its_faces_first()
    {
        var order = new Order();

        new FontFamilyMappingTable(order).TryGetValue("Noto Sans", out _);

        Assert.Equal(["Noto Sans"], order.Settled);
    }

    [Fact]
    public Task Settling_twice_asks_once_and_survives_a_missing_family() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var order = new RegularFaceFirst();
        order.Settle("No Such Family");
        order.Settle("No Such Family");
        order.Settle(FontFamily.DefaultFontFamilyName);
        Assert.True(FontManager.Current.TryGetGlyphTypeface(new Typeface("No Such Family"), out _));
    }, CancellationToken.None);
}
