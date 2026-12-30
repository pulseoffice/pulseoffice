using System.Text.Json;
using Xunit;

namespace PulseOffice.Localization.Tests;

public class InstallerLanguagesTests
{
    private const string LanguagesOfNsis = """
        Afrikaans Albanian Arabic Armenian Asturian Basque Belarusian Bosnian Breton Bulgarian Catalan Corsican Croatian Czech
        Danish Dutch English Esperanto Estonian Farsi Finnish French Galician Georgian German Greek Hebrew Hindi Hungarian
        Icelandic Indonesian Irish Italian Japanese Korean Kurdish Latvian Lithuanian Luxembourgish Macedonian Malay Mongolian
        Norwegian NorwegianNynorsk Pashto Polish Portuguese PortugueseBR Romanian Russian ScotsGaelic Serbian SerbianLatin
        SimpChinese Slovak Slovenian Spanish SpanishInternational Swedish Tatar Thai TradChinese Turkish Ukrainian Uzbek
        Vietnamese Welsh
        """;

    [Fact]
    public void The_installer_asks_only_for_languages_that_its_builder_has()
    {
        var known = LanguagesOfNsis.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        using var table = JsonDocument.Parse(File.ReadAllText(Path.Combine(Root(), "src", "PulseOffice.Foundation", "Languages", "languages.json")));
        var asked = table.RootElement.GetProperty("languages").EnumerateArray()
            .Where(language => language.TryGetProperty("installer", out _))
            .Select(language => language.GetProperty("installer").GetString()!)
            .ToList();

        Assert.Contains("Italian", asked);
        Assert.DoesNotContain(asked, name => !known.Contains(name));
        Assert.Equal(asked.Count, asked.Distinct(StringComparer.Ordinal).Count());
    }

    private static string Root()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "PulseOffice.slnx"))) directory = directory.Parent;
        return directory!.FullName;
    }
}
