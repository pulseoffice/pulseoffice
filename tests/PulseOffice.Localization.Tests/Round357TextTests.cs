using System.Text.RegularExpressions;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed partial class Round357TextTests
{
    private static readonly HashSet<string> ProperWords =
    [
        "Word", "Office", "Microsoft", "PulseOffice", "OpenDocument", "Ledger", "Folio", "Deck", "Bluetooth", "Hanja", "Fontwork",
        "Asian", "Excel", "PowerPoint", "Unicode", "Every", "Each", "Title", "Back", "Forward", "Beginning", "End", "Home", "Return", "Blank",
    ];

    [Fact]
    public void English_command_titles_and_dialog_tabs_are_in_sentence_case()
    {
        var texts = new TextCatalog(UiLanguage.English);
        var offenders = texts.KeysIn(UiLanguage.English)
            .Where(key => (key.Contains("command", StringComparison.Ordinal) && key.EndsWith(".title", StringComparison.Ordinal)) || TabKey().IsMatch(key))
            .Where(key => Word().Matches(texts[key]).Skip(1).Any(word => IsTitleCased(word.Value)))
            .Select(key => key + " = " + texts[key])
            .ToList();

        Assert.Empty(offenders);
    }

    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void The_slide_size_explanation_names_the_scaling_choice_shown(UiLanguage language)
    {
        var texts = new TextCatalog(language);

        Assert.Contains(texts["deck.slideSize.scaling.fit"], texts["deck.slideSize.explanation"], StringComparison.Ordinal);
        Assert.DoesNotContain("deck.slideSize.fit", texts.KeysIn(language));
    }

    [Fact]
    public void Every_setting_row_has_a_description_line()
    {
        var keys = new TextCatalog(UiLanguage.English).KeysIn(UiLanguage.English).ToHashSet(StringComparer.Ordinal);

        var missing = keys.Where(key => key.StartsWith("setting.", StringComparison.Ordinal) && key.EndsWith(".title", StringComparison.Ordinal)
            && !key.Contains(".choice.", StringComparison.Ordinal) && !keys.Contains(key[..^".title".Length] + ".description")).ToList();
        Assert.Equal([], missing);
    }

    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void The_plain_text_export_warnings_do_not_name_csv(UiLanguage language)
    {
        var texts = new TextCatalog(language);

        Assert.All(new[] { "diagnostic.csv001", "diagnostic.csv003", "diagnostic.csv004", "diagnostic.csv005" },
            key => Assert.DoesNotContain("CSV", texts[key], StringComparison.Ordinal));
    }

    private static bool IsTitleCased(string word) =>
        word.Length > 1 && char.IsUpper(word[0]) && !word[1..].Any(char.IsUpper) && !ProperWords.Contains(word);

    [GeneratedRegex(@"\.tab(\.|$)")]
    private static partial Regex TabKey();

    [GeneratedRegex(@"[A-Za-z][\w'’-]*")]
    private static partial Regex Word();
}
