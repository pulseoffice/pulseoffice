using System.Text.RegularExpressions;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class BritishSpellingTests
{
    private static readonly Regex American = new(
        @"\b(colors?|centers?|centered|gray|grayscale|capitaliz\w*|customiz\w*|maximiz\w*|minimiz\w*|organiz\w*|emphasiz\w*|authoriz\w*|centimeters?)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    [Fact]
    public void English_interface_texts_use_british_spelling_throughout()
    {
        var catalog = new TextCatalog(UiLanguage.English);
        var american = catalog.KeysIn(UiLanguage.English)
            .Where(key => !key.StartsWith("api.", StringComparison.Ordinal) && !key.EndsWith(".keywords", StringComparison.Ordinal))
            .Where(key => American.IsMatch(catalog[key]))
            .Select(key => $"{key}: {catalog[key]}")
            .ToList();
        Assert.Empty(american);
    }
}
