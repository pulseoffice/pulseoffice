using System.Text.Json;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round400TextFrameKeywordsTests
{
    private static Dictionary<string, string> Texts(string language)
    {
        var assembly = typeof(TextCatalog).Assembly;
        var name = assembly.GetManifestResourceNames().Single(resource => resource.EndsWith($".{language}.json", StringComparison.Ordinal));
        using var stream = assembly.GetManifestResourceStream(name)!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("fr")]
    public void Folio_text_frame_is_found_by_the_text_box_name_of_the_other_modules(string language)
    {
        var texts = Texts(language);

        Assert.Contains(texts["command.deck.insert.textBox.title"], texts["command.folio.insert.textFrame.keywords"], StringComparison.OrdinalIgnoreCase);
    }
}
