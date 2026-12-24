using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round410FileTypeNamesTests
{
    public static TheoryData<UiLanguage, string> Readers()
    {
        var data = new TheoryData<UiLanguage, string>();
        string[] lists = [".odt .fodt .ott .odm .sxw .stw .sxg", ".ods .fods .ots .sxc .stc", ".odp .fodp .otp .sxi .sti", ".html .htm", ".tsv .tab .txt"];
        foreach (var language in new[] { UiLanguage.English, UiLanguage.Italian, UiLanguage.German, UiLanguage.Spanish, UiLanguage.French })
            foreach (var list in lists) data.Add(language, list);
        return data;
    }

    [Theory]
    [MemberData(nameof(Readers))]
    public void Every_open_filter_of_a_reader_family_comes_out_localized_with_its_extensions(UiLanguage language, string list)
    {
        var extensions = list.Split(' ');
        var filter = new FileTypeNames(new TextCatalog(language)).Localize(new FileFilter("Untranslated", extensions));

        Assert.NotEqual("Untranslated", filter.Name);
        Assert.All(extensions, extension => Assert.Contains(extension, filter.Name, StringComparison.Ordinal));
    }
}
