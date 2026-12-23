using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round373PartDamageReportTests
{
    [Fact]
    public void A_damaged_docx_part_is_named_like_a_damaged_pptx_part()
    {
        var damage = new[] { new PartDamage("word/styles.xml", PartDamageKind.Recovered), new PartDamage("word/footer1.xml", PartDamageKind.Skipped) };

        var reported = new PartDamageReport().Of(damage, new PartDamageCodes("DOCX105", "DOCX284")).ToList();

        Assert.Equal(["DOCX105", "DOCX284"], reported.Select(diagnostic => diagnostic.Code));
        Assert.Contains("word/styles.xml", reported[0].Message, StringComparison.Ordinal);
        Assert.Equal("word/footer1.xml", reported[1].Arguments.Single());
    }
}
