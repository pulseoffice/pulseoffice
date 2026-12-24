using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Search;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round416FindAndSizeTests
{
    private static UiThreadSession Session => MacroEventsViewTests.Session;

    private sealed class Source : IFindPanelSource
    {
        public IFindReplaceTarget? Target() => new Document();

        public void Highlight(FindRequest request)
        {
        }

        public void ClearHighlights()
        {
        }
    }

    private sealed class Document : IFindReplaceTarget
    {
        public IReadOnlyList<FindOption> Options => [];

        public string InitialQuery => string.Empty;

        public bool IsReadOnly => false;

        public bool SupportsFindNext => true;

        public string? Summarize(FindRequest request) => string.Empty;

        public string FindNext(FindRequest request) => string.Empty;

        public string ReplaceAll(FindRequest request) => string.Empty;
    }

    [Fact]
    public Task Tab_goes_from_the_search_field_to_the_replacement_field() => Session.Dispatch(() =>
    {
        var panel = new FindPanelView(new Source(), new TextCatalog(UiLanguage.English), replaceUnfolded: true);
        panel.Rebuild();
        var window = new Window { Width = 400, Height = 600, Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var fields = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(panel).OfType<TextBox>().Take(2).ToList();
        fields[0].Focus();

        window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
        Dispatcher.UIThread.RunJobs();

        Assert.True(fields[1].IsFocused);
        window.Close();
        return Task.CompletedTask;
    }, CancellationToken.None);

    private sealed class Chooser : IPortalFileChooser
    {
        public List<PortalOpenRequest> Asked { get; } = [];

        public bool IsAvailable => true;

        public Task<PortalOpenResult?> OpenFileAsync(PortalOpenRequest request, CancellationToken ct = default)
        {
            Asked.Add(request);
            return Task.FromResult<PortalOpenResult?>(null);
        }
    }

    [Fact]
    public async Task Only_opening_a_document_offers_to_open_it_read_only()
    {
        var chooser = new Chooser();
        var dialogs = new PortalFileDialogService(null!, chooser, new PortalRequestNaming(), () => null, NullLogger<PortalFileDialogService>.Instance, new TextCatalog(UiLanguage.English));

        await dialogs.OpenFileAsync("Picture", [], TestContext.Current.CancellationToken);
        await dialogs.OpenDocumentAsync("Open", [], TestContext.Current.CancellationToken);

        Assert.Null(chooser.Asked[0].ReadOnlyChoiceLabel);
        Assert.NotNull(chooser.Asked[1].ReadOnlyChoiceLabel);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(300, 1)]
    [InlineData(4096, 4)]
    public void A_small_picture_never_reads_as_empty(long bytes, long expected) => Assert.Equal(expected, PulseOffice.UI.Controls.Objects.Kilobytes.Of(bytes));
}
