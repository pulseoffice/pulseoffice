using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Documents;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Shell;
using PulseOffice.Text.Rich.Bidi;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class RightToLeftInterfaceTests(SharedExchangeSuite shared) : IClassFixture<SharedExchangeSuite>
{
    private static void Settle(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    [Fact]
    public Task The_shell_mirrors_live_while_sheets_and_caption_buttons_stay() => shared.Dispatch(async () =>
    {
        var suite = await shared.Renewed();
        suite.Activate(ModuleKind.Sheets);
        var window = Assert.IsType<ShellWindow>(suite.Service<IShellWindowHost>().Primary);
        var direction = suite.Service<IInterfaceDirection>();
        var panel = suite.Service<ISidePanelHost>();
        if (!panel.IsOpen) panel.Toggle();
        Settle(window);
        Rect Of<T>() where T : Visual => window.GetVisualDescendants().OfType<T>().First(found => found.IsEffectivelyVisible).AreaIn(window)!.Value;
        var before = (Panel: Of<SidePanelView>(), Captions: Of<CaptionButtons>(), Grid: Of<PulseOffice.Sheets.UI.SheetGridView>());
        try
        {
            direction.Use("ar");
            Settle(window);

            Assert.Equal(FlowDirection.RightToLeft, window.FlowDirection);
            Assert.Equal(window.Bounds.Width - before.Panel.Right, Of<SidePanelView>().X, 1.0);
            Assert.Equal(before.Captions, Of<CaptionButtons>());
            var grid = window.GetVisualDescendants().OfType<PulseOffice.Sheets.UI.SheetGridView>().First();
            Assert.Equal(FlowDirection.LeftToRight, grid.FlowDirection);
            Assert.True(grid.TransformToVisual(window)!.Value.M11 > 0);
        }
        finally
        {
            direction.Use("en");
            Settle(window);
            panel.Close();
        }
        Assert.Equal(FlowDirection.LeftToRight, window.FlowDirection);
    }, CancellationToken.None);

    private sealed class RightToLeftTexts(ITextCatalog inner) : ITextCatalog
    {
        public UiLanguage Language => inner.Language;

        public string this[string key] => inner[key];

        public string Format(string key, params object?[] arguments) => inner.Format(key, arguments);

        public bool Contains(string key) => inner.Contains(key);

        public bool IsRightToLeft => true;

        public void Use(UiLanguage language) => inner.Use(language);

        public event EventHandler? LanguageChanged
        {
            add => inner.LanguageChanged += value;
            remove => inner.LanguageChanged -= value;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task New_documents_start_in_the_direction_of_the_interface(bool rightToLeft) => shared.Dispatch(async () =>
    {
        var suite = await shared.Renewed();
        var texts = rightToLeft ? new RightToLeftTexts(suite.Service<ITextCatalog>()) : suite.Service<ITextCatalog>();
        TextDirection? expected = rightToLeft ? TextDirection.RightToLeft : null;

        var folio = new PulseOffice.Documents.UI.Shell.FolioBlankDocument(suite.Service<ITextDocumentFactory>(), texts).Create();
        Assert.Equal(expected, folio.Styles.Paragraph.Find(DefaultStyleNames.Standard)!.Paragraph.Direction);

        var masters = new PulseOffice.Presentations.UI.NewMasters(suite.Service<IMasterFactory>(), suite.Service<IMasterDirection>(), texts);
        var deck = new PulseOffice.Presentations.UI.DeckBlankPresentation(
            suite.Service<ISlideFactory>(), masters, suite.Service<IThemeCatalog>(), suite.Service<PulseOffice.Presentations.UI.Themes.IThemeNames>()).Create();
        Assert.All(deck.Slides[0].Elements.OfType<TextElement>(), element => Assert.Equal(expected, element.Text.Paragraphs[0].Direction));
        var date = suite.Service<ISlideChromePlaces>().OfMaster(deck.Master, ChromeKind.Date, deck.Size);
        Assert.Equal(rightToLeft, date.Bounds.Left.Value > deck.Size.Width.Value / 2);
    }, CancellationToken.None);
}
