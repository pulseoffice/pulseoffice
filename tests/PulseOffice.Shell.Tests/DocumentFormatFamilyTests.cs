using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class DocumentFormatFamilyTests
{
    private readonly DocumentFormatFamily _family = new(new FixedDefaultSaveFormat(false));

    [Theory]
    [InlineData(null, "ODF")]
    [InlineData("/tmp/bilancio.ods", "ODF")]
    [InlineData("/tmp/bilancio.xlsx", "OOXML")]
    [InlineData("/tmp/Relazione.DOCX", "OOXML")]
    [InlineData("/tmp/dati.csv", "CSV")]
    public void LaBarraDiStatoDiceIlFormatoDelFileAperto(string? path, string expected) =>
        Assert.Equal(expected, _family.Of(path));

    [Fact]
    public void Without_a_file_the_status_bar_names_the_default_format() =>
        Assert.Equal("OOXML", new DocumentFormatFamily(new FixedDefaultSaveFormat(true)).Of(null));

    [Theory]
    [InlineData("/tmp/Letter.ott", true)]
    [InlineData("/tmp/Budget.XLTX", true)]
    [InlineData("/tmp/Deck.potx", true)]
    [InlineData("/tmp/Letter.odt", false)]
    [InlineData(null, false)]
    public void Template_files_are_recognised_for_the_title_marker(string? path, bool expected) =>
        Assert.Equal(expected, _family.IsTemplate(path));
}
