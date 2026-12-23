using Avalonia.Media;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round380BundledFontMappingTests
{
    [Fact]
    public void A_bundled_family_resolves_by_its_plain_name_to_the_bundled_collection()
    {
        var mappings = new FontFamilyMappingTable();
        var bundled = new FontFamily("fonts:Inter#Inter");
        mappings.Bundle("Inter", bundled);

        Assert.True(mappings.TryGetValue("inter", out var target));
        Assert.Same(bundled, target);
        Assert.Same(bundled, new RuntimeFonts(mappings).Resolve("Inter"));
    }
}
