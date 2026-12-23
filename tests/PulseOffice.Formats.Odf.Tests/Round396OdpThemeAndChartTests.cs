using System.IO.Compression;
using System.Xml.Linq;
using PulseOffice.Charts;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Formats.Packaging;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round396OdpThemeAndChartTests
{
    private readonly IThemeCatalog _themes = new ThemeCatalog();
    private readonly IMasterFactory _masters = new MasterFactory();
    private readonly XNamespace _style = OdfPackage.Namespaces.Style;
    private readonly XNamespace _draw = OdfPackage.Namespaces.Draw;

    [Fact]
    public void The_chart_area_of_an_odp_chart_is_transparent_like_the_chart_in_the_app()
    {
        var definition = new ChartDefinition { Id = "c1", Type = ChartType.Column, SourceSheet = string.Empty, SourceRange = string.Empty };
        var data = new ChartData(["A", "B"], [new ChartSeries("Uno", [1, 2])]);
        var document = new OdfDeckChartMapper().BuildDocument(definition, data, new DocumentSize(Twip.FromCentimeters(10), Twip.FromCentimeters(6)), System.Globalization.CultureInfo.InvariantCulture);

        var area = document.Descendants(_style + "style").Single(style => (string?)style.Attribute(_style + "name") == "pulseoffice-chart");

        Assert.Equal("none", (string?)area.Element(_style + "graphic-properties")!.Attribute(_draw + "fill"));
        Assert.Null(area.Element(_style + "graphic-properties")!.Attribute(_draw + "fill-color"));
    }

    [Fact]
    public void Layout_master_pages_carry_readable_layout_names_and_read_back_to_their_layouts()
    {
        var theme = _themes.Default;
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.SectionHeader));

        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Read, leaveOpen: true))
        {
            using var stream = zip.GetEntry("styles.xml")!.Open();
            var names = XDocument.Load(stream).Descendants(_style + "master-page").Select(page => (string?)page.Attribute(_style + "display-name")).ToList();
            Assert.Contains($"{master.Name} - {StandardLayoutNames.Of(SlideLayout.SectionHeader)}", names);
            Assert.DoesNotContain(names, name => name is not null && name.EndsWith(" " + nameof(SlideLayout.SectionHeader), StringComparison.Ordinal));
        }
        buffer.Position = 0;
        var back = new OdpReader(_themes, _masters).Read(buffer).Value!;
        Assert.True(back.Master.Template(SlideLayout.SectionHeader).HideMasterObjects == master.Template(SlideLayout.SectionHeader).HideMasterObjects);
    }

    [Fact]
    public void Theme_effect_styles_cross_odp()
    {
        var shadow = ShapeShadow.Default with { Enabled = true, ColorHex = "#000000", Opacity = 0.7, Blur = new Twip(80), OffsetX = new Twip(100), OffsetY = new Twip(120) };
        var theme = _themes.Default with { Effects = new EffectScheme { Intense = new ThemeEffect { Shadow = shadow, SoftEdge = new Twip(60) } } };
        var master = _masters.CreateStandard(theme);
        var deck = new Presentation { Theme = theme, Master = master };
        deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank));

        using var buffer = new MemoryStream();
        Assert.True(new OdpWriter().Write(deck, buffer).Succeeded);
        buffer.Position = 0;
        var back = new OdpReader(_themes, _masters).Read(buffer).Value!;

        Assert.Equal(theme.Effects, back.Theme.Effects);
    }
}
