using System.Text.RegularExpressions;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class CountAndQuoteTextsTests
{
    private static readonly Regex CountedNoun = new(@"\{0\}(?: [a-z-]+)? ([a-z]+s)\b", RegexOptions.Compiled);
    private static readonly Regex QuotedPlaceholder = new(@"([""“„«])[ \u00a0]?\{\d+\}[ \u00a0]?([""”“»])", RegexOptions.Compiled);

    private static readonly HashSet<string> NeverOne = new(StringComparer.Ordinal)
    {
        "animatedImage.explanation", "imageCheck.ok", "imageCheck.header", "asset.tooMany", "solver.status.NotLinear",
        "solver.status.ErrorValue", "status.sheet.nameTaken", "deck.export.video.perSecond", "dialog.compress.allPictures",
        "ribbon.keyTip.options", "diagnostic.cloud030", "status.scenarios.badName", "diagnostic.fmt011",
        "redact.folio.auto.done", "conditional.describe.icons", "prompt.rule.styleTaken", "goalSeek.found",
        "styles.rename.invalid", "session.reopen.explanation", "diagnostic.csv006", "database.resized",
    };

    private static readonly Dictionary<UiLanguage, (string Open, string Close)> Quotes = new()
    {
        [UiLanguage.Italian] = ("«", "»"),
        [UiLanguage.Spanish] = ("«", "»"),
        [UiLanguage.French] = ("« ", " »"),
        [UiLanguage.English] = ("“", "”"),
        [UiLanguage.German] = ("„", "“"),
    };

    [Fact]
    public void Every_count_text_has_its_singular()
    {
        var catalog = new TextCatalog(UiLanguage.English);
        var keys = catalog.KeysIn(UiLanguage.English).ToHashSet(StringComparer.Ordinal);
        var missing = keys
            .Where(key => !key.EndsWith(".one", StringComparison.Ordinal) && !NeverOne.Contains(key) && !keys.Contains(key + ".one"))
            .Where(key => CountedNoun.Match(catalog[key]) is { Success: true } match && !match.Groups[1].Value.EndsWith("ss", StringComparison.Ordinal)
                && !match.Groups[1].Value.EndsWith("us", StringComparison.Ordinal) && !match.Groups[1].Value.EndsWith("is", StringComparison.Ordinal))
            .ToList();
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void Quoted_names_use_the_quotes_of_the_language(UiLanguage language)
    {
        var catalog = new TextCatalog(language);
        var (open, close) = Quotes[language];
        var wrong = catalog.KeysIn(language)
            .Where(key => !key.Contains("sample", StringComparison.Ordinal))
            .Where(key => QuotedPlaceholder.Matches(catalog[key]).Any(match => !match.Value.StartsWith(open, StringComparison.Ordinal) || !match.Value.EndsWith(close, StringComparison.Ordinal)))
            .ToList();
        Assert.Empty(wrong);
    }

    [Fact]
    public void A_count_after_the_first_argument_picks_its_singular_too()
    {
        var english = new TextCatalog(UiLanguage.English);
        var italian = new TextCatalog(UiLanguage.Italian);

        Assert.Equal("a.odp saved — 1 feature not kept by the format: x", english.Format("status.saved.losses", "a.odp", 1, "x"));
        Assert.Equal("a.odp saved — 2 features not kept by the format: x", english.Format("status.saved.losses", "a.odp", 2, "x"));
        Assert.Equal("a.ods aperto con 1 avviso", italian.Format("status.opened.warnings", "a.ods", 1));
    }
}
