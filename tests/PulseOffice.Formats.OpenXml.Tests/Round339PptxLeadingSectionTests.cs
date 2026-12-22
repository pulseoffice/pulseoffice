using System.IO.Compression;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round339PptxLeadingSectionTests
{
    [Fact]
    public void The_section_before_the_first_one_is_named_in_the_deck_language()
    {
        var themes = new ThemeCatalog();
        var master = new MasterFactory().CreateStandard(themes.Default);
        var deck = new Presentation { Master = master, Theme = themes.Default };
        deck.Properties.Language = "it-IT";
        for (var i = 0; i < 2; i++) deck.AddExisting(new SlideFactory().Create(deck.NextId(), master, SlideLayout.Blank));
        deck.Slides[1].SectionName = "Seconda";

        using var stream = new MemoryStream();
        Assert.True(new PptxWriter().Write(deck, stream).Succeeded);
        stream.Position = 0;
        using var archive = new ZipArchive(stream);
        using var reader = new StreamReader(archive.GetEntry("ppt/presentation.xml")!.Open());

        Assert.Contains("name=\"Sezione predefinita\"", reader.ReadToEnd(), StringComparison.Ordinal);
    }
}
