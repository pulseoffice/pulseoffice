using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.StyleCatalog;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class LinuxF12FindStyleNameTests
{
    [Fact]
    public Task Find_and_replace_lists_character_styles_by_their_translated_names() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var texts = new TextCatalog(UiLanguage.Italian);
        var names = new FolioStyleNames(texts, new DefaultStyleSheetFactory());
        var target = new FolioFindTarget(scene.Editor, new FolioFindCommandsFactory().Create(scene.Services), texts, names, string.Empty, null);

        var labels = target.Choices.Single(choice => choice.Key == "findCharacterStyle").Values.Select(value => value.Label).ToList();

        Assert.Contains(names.Title("Emphasis"), labels);
        Assert.NotEqual("Emphasis", names.Title("Emphasis"));
        Assert.DoesNotContain("Emphasis", labels);
    }, CancellationToken.None);
}
