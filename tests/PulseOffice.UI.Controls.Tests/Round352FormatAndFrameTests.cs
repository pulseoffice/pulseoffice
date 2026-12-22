using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Formatting;
using PulseOffice.UI.Controls.Shapes;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round352FormatAndFrameTests
{
    private sealed class MediaTarget : IMediaFormatTarget
    {
        public string Identity => "m";

        public object State => Identity;

        public EmbeddedObject? Content => null;

        public void ChangeContent(string field, Func<EmbeddedObject, EmbeddedObject> change) { }

        public MediaPlaybackOptions Media { get; private set; } = new();

        public void ChangeMedia(string field, MediaPlaybackOptions options) => Media = options;
    }

    [Fact]
    public Task Ticking_mute_disables_the_volume_at_once() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var section = new ObjectFormatSections(new TextCatalog(UiLanguage.English)).Sections(new MediaTarget()).Single(entry => entry.Key == "media");
        var panel = Assert.IsAssignableFrom<Panel>(section.Build());
        var mute = panel.Children.OfType<CheckBox>().Last();
        var volume = panel.Children[panel.Children.IndexOf(mute) + 1];

        Assert.True(volume.IsEnabled);
        mute.IsChecked = true;
        Assert.False(volume.IsEnabled);
    }, CancellationToken.None);

    [Fact]
    public Task Secondary_selection_draws_a_frame_and_eight_handles() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var chrome = new ObjectFrameChrome(new ObjectManipulator(), new FrameStyles().Filled);
        var drawing = new DrawingGroup();
        using (var context = drawing.Open())
            chrome.DrawSecondary(context, new FrameScene(new ObjectBox(10, 10, 100, 60), 0, Brushes.Blue));

        Assert.Equal(9, Leaves(drawing).Count());
    }, CancellationToken.None);

    private static IEnumerable<Avalonia.Media.Drawing> Leaves(Avalonia.Media.Drawing drawing) =>
        drawing is DrawingGroup group ? group.Children.SelectMany(Leaves) : [drawing];
}
