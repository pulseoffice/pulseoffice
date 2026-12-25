using System.Globalization;
using PulseOffice.Foundation.Languages;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization.Languages;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class InterfaceLanguagesTests
{
    private sealed class Catalogs(params string[] tags) : ITextCatalogSource
    {
        public IReadOnlyCollection<string> Tags => tags;

        public IReadOnlyDictionary<string, string> Read(UiLanguage language) => new Dictionary<string, string>
        {
            ["files"] = "other {0}", ["files.zero"] = "none", ["files.one"] = "one {0}", ["files.two"] = "two", ["files.few"] = "few {0}", ["files.many"] = "many {0}",
            ["days"] = "days {0}", ["days.one"] = "a day", ["named"] = "{0}: {1}", ["named.few1"] = "{0}: few {1}",
        };
    }

    private static readonly string[] Everything = [.. LanguageTable.Shared.All.Select(language => language.Tag)];

    [Theory]
    [InlineData("pt-BR", "pt-BR")]
    [InlineData("pt-PT", "pt-PT")]
    [InlineData("pt-AO", "pt-PT")]
    [InlineData("pt", "pt-BR")]
    [InlineData("zh-TW", "zh-Hant")]
    [InlineData("zh-HK", "zh-Hant")]
    [InlineData("zh-Hant-MO", "zh-Hant")]
    [InlineData("zh-CN", "zh-Hans")]
    [InlineData("zh-Hans-SG", "zh-Hans")]
    [InlineData("sr-RS", "sr-Cyrl")]
    [InlineData("sr-Latn-RS", "sr-Latn")]
    [InlineData("sr-ME", "sr-Latn")]
    [InlineData("no", "nb")]
    [InlineData("nn-NO", "nn")]
    [InlineData("tl-PH", "fil")]
    [InlineData("iw-IL", "he")]
    [InlineData("de-CH", "de")]
    [InlineData("bs-Latn-BA", "bs")]
    [InlineData("az-Cyrl-AZ", null)]
    [InlineData("pa-Arab-PK", null)]
    [InlineData("tlh", null)]
    public void A_system_language_finds_its_interface_language(string system, string? expected) =>
        Assert.Equal(expected, LanguageTable.Shared.Nearest(system)?.Tag);

    [Theory]
    [InlineData("pt-PT", "pt-BR")]
    [InlineData("nn-NO", "nb")]
    [InlineData("it-IT", "en")]
    [InlineData("", "en")]
    public void Without_its_catalog_a_language_uses_its_nearest_relative_or_English(string system, string expected)
    {
        var languages = new InterfaceLanguages(LanguageTable.Shared, new Catalogs("en", "nb", "pt-BR"), () => CultureInfo.GetCultureInfo(system));

        Assert.Equal(expected, languages.Definition(UiLanguage.System).Tag);
        Assert.Equal(["en", "nb", "pt-BR"], languages.Offered.Select(language => language.Tag));
        Assert.Equal(UiLanguage.System, languages.FromSetting("it"));
        Assert.Equal("pt-BR", languages.FromSetting("pt-BR").Tag);
        Assert.Equal(UiLanguage.System, languages.FromSetting(null));
    }

    [Fact]
    public void Every_language_has_distinct_names_and_a_culture_with_plain_numbers_and_dates()
    {
        var all = LanguageTable.Shared.All;
        var plain = new PlainCultures();

        Assert.Equal(all.Count, all.Select(language => language.NativeName).Distinct().Count());
        Assert.Equal(all.Count, all.Select(language => language.EnglishName).Distinct().Count());
        Assert.All(all, language =>
        {
            var culture = plain.Of(CultureInfo.GetCultureInfo(language.Region));
            Assert.Equal(language.Tag, LanguageTable.Shared.For(culture)?.Tag);
            Assert.Equal("-", culture.NumberFormat.NegativeSign);
            Assert.Contains(culture.NumberFormat.NumberDecimalSeparator, new[] { ".", "," });
            Assert.All((-1234.5).ToString("0.0", culture), character => Assert.True(char.IsAscii(character)));
            var day = new DateTime(2026, 12, 24);
            Assert.Contains("2026", day.ToString("d", culture), StringComparison.Ordinal);
            Assert.Equal(day, DateTime.Parse(day.ToString("d", culture), culture));
            Assert.True(language.Fallback is null || LanguageTable.Shared.Find(language.Fallback) is not null);
        });
    }

    [Theory]
    [InlineData("it-IT")]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("es-ES")]
    [InlineData("fr-FR")]
    public void A_culture_already_plain_stays_the_same(string name)
    {
        var culture = CultureInfo.GetCultureInfo(name);
        Assert.Same(culture, new PlainCultures().Of(culture));
    }

    [Theory]
    [InlineData("it", "0:other 1:one 2:other 11:other")]
    [InlineData("fr", "0:one 1:one 2:other")]
    [InlineData("ja", "0:other 1:other 2:other")]
    [InlineData("ru", "0:many 1:one 2:few 5:many 11:many 21:one 22:few 111:many")]
    [InlineData("pl", "0:many 1:one 2:few 5:many 21:many 22:few 112:many")]
    [InlineData("cs", "0:other 1:one 3:few 5:other")]
    [InlineData("sl", "1:one 2:two 3:few 5:other 101:one 102:two")]
    [InlineData("ar", "0:zero 1:one 2:two 3:few 11:many 100:other 103:few")]
    [InlineData("lv", "0:zero 1:one 2:other 11:zero 21:one")]
    [InlineData("lt", "1:one 2:few 10:other 11:other 21:one")]
    [InlineData("cy", "0:zero 1:one 2:two 3:few 4:other 6:many")]
    [InlineData("ga", "1:one 2:two 3:few 7:many 11:other")]
    [InlineData("ro", "0:few 1:one 2:few 19:few 20:other 101:few")]
    [InlineData("he", "1:one 2:two 3:other")]
    public void Whole_numbers_take_the_plural_form_of_the_language(string tag, string expected)
    {
        var rule = LanguageTable.Shared.Find(tag)!.Plural;
        var numbers = expected.Split(' ').Select(pair => int.Parse(pair.Split(':')[0], CultureInfo.InvariantCulture));

        Assert.Equal(expected, string.Join(' ', numbers.Select(number => $"{number}:{rule.FormOf(number).ToString().ToLowerInvariant()}")));
    }

    [Theory]
    [InlineData("en", 1.5, PluralForm.Other)]
    [InlineData("fr", 1.5, PluralForm.One)]
    [InlineData("cs", 1.5, PluralForm.Many)]
    [InlineData("ru", 1.5, PluralForm.Other)]
    [InlineData("da", 0.5, PluralForm.One)]
    [InlineData("en", double.NaN, PluralForm.Other)]
    [InlineData("en", double.MaxValue, PluralForm.Other)]
    public void Fractions_take_the_plural_form_of_the_language(string tag, double number, PluralForm expected) =>
        Assert.Equal(expected, LanguageTable.Shared.Find(tag)!.Plural.FormOf(number));

    [Theory]
    [InlineData("ru", 21, "one 21")]
    [InlineData("ru", 3, "few 3")]
    [InlineData("ru", 5, "many 5")]
    [InlineData("ja", 1, "other 1")]
    [InlineData("ar", 0, "none")]
    [InlineData("ar", 2, "two")]
    [InlineData("fr", 0, "one 0")]
    public void A_counted_text_takes_the_form_of_its_language(string tag, int count, string expected) =>
        Assert.Equal(expected, new TextCatalog(new Catalogs(Everything), UiLanguage.Of(tag)).Format("files", count));

    [Fact]
    public void A_form_that_does_not_show_the_number_serves_only_the_number_it_names()
    {
        var texts = new TextCatalog(new Catalogs(Everything), UiLanguage.Of("ru"));

        Assert.Equal("a day", texts.Format("days", 1));
        Assert.Equal("days 21", texts.Format("days", 21));
        Assert.Equal("days 3", texts.Format("days", 3));
        Assert.Equal("a.ods: few 3", texts.Format("named", "a.ods", 3));
    }
}
