using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.StyleCatalog;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Search;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round367RegexSpecialTests
{
    [Fact]
    public Task The_tab_special_inserted_in_regex_mode_finds_the_tab() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Testo con\ttabulazione");
        var texts = new TextCatalog(UiLanguage.English);
        var target = new FolioFindTarget(scene.Editor, new FolioFindCommandsFactory().Create(scene.Services), texts, new FolioStyleNames(texts, new DefaultStyleSheetFactory()), string.Empty, null);
        var options = new HashSet<string>(StringComparer.Ordinal) { "regex" };
        var tab = target.Specials.Single(special => special.LabelKey == "folio.find.special.tab");

        target.FindNext(new FindRequest(tab.QueryCode(options), string.Empty, options));

        Assert.Equal("^t", tab.QueryCode(new HashSet<string>()));
        Assert.Equal("\t", scene.Editor.SelectedText());
    }, CancellationToken.None);
}
