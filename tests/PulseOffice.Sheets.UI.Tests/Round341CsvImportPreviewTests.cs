using System.Globalization;
using System.Text;
using PulseOffice.Formats.Interchange.Text.Plain;
using PulseOffice.Localization;
using PulseOffice.Sheets.UI.Dialogs;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round341CsvImportPreviewTests
{
    private readonly CsvImportPrompt _prompt = new(null!, new TextCatalog(UiLanguage.Italian), null!, new CodePages());

    [Fact]
    public void The_line_cut_by_the_end_of_the_head_is_left_out_of_the_preview()
    {
        var head = Encoding.ASCII.GetBytes("a,b,c\n" + new string('x', CsvImportPrompt.HeadLength - 6));

        var preview = _prompt.Preview(head, 65001, 0);

        Assert.Equal(["a,b,c"], preview.Lines);
        Assert.False(preview.Cut);
    }

    [Fact]
    public void A_single_line_longer_than_the_head_is_marked_as_cut()
    {
        var preview = _prompt.Preview(Encoding.ASCII.GetBytes(new string(',', CsvImportPrompt.HeadLength)), 65001, 0);

        Assert.True(preview.Cut);
    }

    [Fact]
    public void The_invariant_culture_gets_a_translated_label()
    {
        var invariant = _prompt.LanguageChoices(CultureInfo.InvariantCulture).Single(choice => choice.Culture.Length == 0);

        Assert.StartsWith("Neutra", invariant.Label, StringComparison.Ordinal);
    }
}
