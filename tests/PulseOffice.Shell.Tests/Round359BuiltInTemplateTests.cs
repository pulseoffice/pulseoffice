using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round359BuiltInTemplateTests
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "templates");

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    [InlineData("de")]
    [InlineData("es")]
    [InlineData("pt-PT")]
    [InlineData("nl")]
    [InlineData("sv")]
    [InlineData("nb")]
    [InlineData("nn")]
    [InlineData("tr")]
    [InlineData("da")]
    [InlineData("fr")]
    [InlineData("ar")]
    [InlineData("ru")]
    [InlineData("uk")]
    [InlineData("be")]
    [InlineData("ja")]
    [InlineData("zh-Hans")]
    [InlineData("zh-Hant")]
    [InlineData("hi")]
    [InlineData("pl")]
    [InlineData("cs")]
    [InlineData("sk")]
    [InlineData("hr")]
    [InlineData("sr-Latn")]
    [InlineData("bs")]
    [InlineData("sl")]
    [InlineData("ca")]
    [InlineData("eu")]
    [InlineData("is")]
    [InlineData("fo")]
    [InlineData("lb")]
    [InlineData("sq")]
    [InlineData("mt")]
    [InlineData("ga")]
    [InlineData("cy")]
    [InlineData("gd")]
    [InlineData("br")]
    [InlineData("az")]
    [InlineData("kk")]
    [InlineData("hy")]
    [InlineData("eo")]
    [InlineData("ka")]
    [InlineData("bn")]
    [InlineData("mr")]
    [InlineData("ne")]
    [InlineData("id")]
    [InlineData("vi")]
    [InlineData("te")]
    [InlineData("gu")]
    [InlineData("pa")]
    [InlineData("sa")]
    [InlineData("ckb")]
    [InlineData("ms")]
    [InlineData("fil")]
    [InlineData("sw")]
    [InlineData("ta")]
    [InlineData("ml")]
    [InlineData("kn")]
    [InlineData("as")]
    [InlineData("or")]
    [InlineData("sr-Cyrl")]
    [InlineData("ro")]
    [InlineData("hu")]
    [InlineData("el")]
    [InlineData("bg")]
    [InlineData("mk")]
    [InlineData("gl")]
    [InlineData("af")]
    [InlineData("fi")]
    [InlineData("et")]
    [InlineData("lt")]
    [InlineData("lv")]
    [InlineData("ko")]
    [InlineData("he")]
    [InlineData("fa")]
    [InlineData("ur")]
    [InlineData("th")]
    public void Every_language_ships_a_letter_a_cv_a_report_a_budget_and_a_talk(UiLanguage language)
    {
        var templates = new BuiltInTemplates(new BuiltInTemplateFolder(Root), new TextCatalog(language));

        var files = templates.Files();

        Assert.Equal(3, files.Count(file => file.Module == ModuleKind.Documents));
        Assert.Single(files, file => file.Module == ModuleKind.Sheets);
        Assert.Single(files, file => file.Module == ModuleKind.Presentations);
        Assert.All(files, file => Assert.Equal(language.Tag, Path.GetFileName(Path.GetDirectoryName(file.Path))));
    }

    [Fact]
    public void A_flat_file_outside_the_built_in_folder_is_not_a_built_in_template()
    {
        var templates = new BuiltInTemplates(new BuiltInTemplateFolder(Root), new TextCatalog(UiLanguage.English));

        Assert.Null(templates.ModuleOf(Path.Combine(PulseOffice.Testing.TestTemp.Root, "Letter.fodt")));
        var letter = templates.Files().First(file => file.Module == ModuleKind.Documents);
        Assert.Equal(ModuleKind.Documents, templates.ModuleOf(letter.Path));
    }

    [Fact]
    public void Built_in_files_have_ascii_names_and_keep_their_titles()
    {
        var templates = new BuiltInTemplates(new BuiltInTemplateFolder(Root), new TextCatalog(UiLanguage.French));

        Assert.All(Directory.EnumerateFiles(Root, "*", SearchOption.AllDirectories), path => Assert.True(Path.GetFileName(path).All(char.IsAscii), path));
        Assert.Contains("Exposé", templates.Files().Select(file => templates.TitleOf(file.Path)));
    }
}
