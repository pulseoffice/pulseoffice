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
    [InlineData("fr/Lettre.fodt")]
    public void The_letter_date_is_a_live_date_field(string file)
    {
        var body = XDocument.Load(Path.Combine(Root, file)).Descendants(Text + "p").ToList();

        var date = Assert.Single(body.SelectMany(paragraph => paragraph.Elements(Text + "date")));
        Assert.Equal("false", (string?)date.Attribute(Text + "fixed"));
        Assert.DoesNotContain(body, paragraph => paragraph.Value.Contains("CAP ", StringComparison.Ordinal));
    }
}
