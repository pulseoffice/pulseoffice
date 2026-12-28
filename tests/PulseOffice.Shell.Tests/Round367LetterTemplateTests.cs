using System.Xml.Linq;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round367LetterTemplateTests
{
    private static readonly XNamespace Text = "urn:oasis:names:tc:opendocument:xmlns:text:1.0";

    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "templates");

    [Theory]
    [InlineData("it/Lettera.fodt")]
    [InlineData("en/Letter.fodt")]
    [InlineData("de/Brief.fodt")]
    [InlineData("es/Carta.fodt")]
    [InlineData("pt-PT/Carta.fodt")]
    [InlineData("nl/Brief.fodt")]
    [InlineData("sv/Brev.fodt")]
    [InlineData("nb/Brev.fodt")]
    [InlineData("nn/Brev.fodt")]
    [InlineData("tr/Mektup.fodt")]
    [InlineData("da/Brev.fodt")]
    [InlineData("fr/Lettre.fodt")]
    [InlineData("ar/Letter.fodt")]
    [InlineData("ru/Letter.fodt")]
    [InlineData("uk/Letter.fodt")]
    [InlineData("be/Letter.fodt")]
    [InlineData("ja/Letter.fodt")]
    [InlineData("pl/Letter.fodt")]
    [InlineData("cs/Letter.fodt")]
    [InlineData("sk/Letter.fodt")]
    [InlineData("hr/Letter.fodt")]
    [InlineData("sr-Latn/Letter.fodt")]
    [InlineData("bs/Letter.fodt")]
    [InlineData("sl/Letter.fodt")]
    [InlineData("ca/Carta.fodt")]
    [InlineData("eu/Gutuna.fodt")]
    [InlineData("is/Bref.fodt")]
    [InlineData("sr-Cyrl/Letter.fodt")]
    [InlineData("ro/Scrisoare.fodt")]
    [InlineData("hu/Letter.fodt")]
    [InlineData("el/Letter.fodt")]
    [InlineData("bg/Letter.fodt")]
    [InlineData("fi/Kirje.fodt")]
    [InlineData("et/Kiri.fodt")]
    [InlineData("lt/Laiskas.fodt")]
    [InlineData("lv/Vestule.fodt")]
    [InlineData("ko/Letter.fodt")]
    [InlineData("th/Letter.fodt")]
    [InlineData("zh-Hant/Letter.fodt")]
    [InlineData("he/Letter.fodt")]
    [InlineData("fa/Letter.fodt")]
    [InlineData("gl/Carta.fodt")]
    [InlineData("af/Brief.fodt")]
    public void The_letter_date_is_a_live_date_field(string file)
    {
        var body = XDocument.Load(Path.Combine(Root, file)).Descendants(Text + "p").ToList();

        var date = Assert.Single(body.SelectMany(paragraph => paragraph.Elements(Text + "date")));
        Assert.Equal("false", (string?)date.Attribute(Text + "fixed"));
        Assert.DoesNotContain(body, paragraph => paragraph.Value.Contains("CAP ", StringComparison.Ordinal));
    }
}
