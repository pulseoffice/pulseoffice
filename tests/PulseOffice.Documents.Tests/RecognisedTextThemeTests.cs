using PulseOffice.Document.Commands;
using PulseOffice.Document.Themes;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class RecognisedTextThemeTests
{
    [Fact]
    public void The_applied_theme_is_recognised_and_undo_forgets_it()
    {
        var services = new ServiceCollection().AddDocumentsModel().BuildServiceProvider();
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var history = new UndoStack();
        var themes = services.GetRequiredService<ITextTheme>();
        var forest = services.GetRequiredService<IThemePalettes>().Find("forest")!;
        var before = themes.Of(document);

        services.GetRequiredService<ITextThemeApplier>().Apply(document, history, forest);
        Assert.Equal("forest", themes.Of(document)?.Key);
        history.Undo();

        Assert.Equal(before, themes.Of(document));
    }
}
