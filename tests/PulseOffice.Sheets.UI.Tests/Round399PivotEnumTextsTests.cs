using PulseOffice.Localization;
using PulseOffice.Sheets.Pivot;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public class Round399PivotEnumTextsTests
{
    private static readonly TextCatalog Texts = new(UiLanguage.English);

    public static TheoryData<string> Keys()
    {
        var keys = new TheoryData<string>();
        foreach (var name in Enum.GetNames<ValueDisplayMode>()) keys.Add("pivot.showAs." + char.ToLowerInvariant(name[0]) + name[1..]);
        foreach (var name in Enum.GetNames<PivotLayout>()) keys.Add("pivot.layout." + char.ToLowerInvariant(name[0]) + name[1..]);
        return keys;
    }

    [Theory]
    [MemberData(nameof(Keys))]
    public void Every_pivot_choice_built_from_an_enum_has_its_text_in_five_languages(string key)
    {
        foreach (var language in new[] { UiLanguage.English, UiLanguage.Italian, UiLanguage.German, UiLanguage.Spanish, UiLanguage.French })
            Assert.Contains(key, Texts.KeysIn(language));
    }
}
