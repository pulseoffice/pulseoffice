using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Units;
using PulseOffice.Foundation.Zoom;
using PulseOffice.Presentations.UI.ObjectFormatting;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Formatting;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckMediaStartsTests
{
    private sealed class FixedLength(int? length) : IMediaLengths
    {
        public int Measured { get; private set; }

        public Task<int?> MeasureAsync(MediaElement media, Presentation? deck)
        {
            Measured++;
            return Task.FromResult(length);
        }
    }

    private readonly UndoStack _history = new();
    private readonly Slide _slide = new("s1", SlideLayout.Blank);
    private readonly FixedLength _length = new(4200);
    private readonly DeckMediaStarts _starts;
    private readonly ActiveDeckContext _context = new();

    public DeckMediaStartsTests()
    {
        var deck = new Presentation();
        deck.AddExisting(_slide);
        _slide.Add(new MediaElement
        {
            Id = "film", Kind = MediaKind.Video, Data = [1], MimeType = "video/mp4",
            Bounds = new DocumentRect(Twip.Zero, Twip.Zero, Twip.FromCentimeters(4), Twip.FromCentimeters(4)),
        });
        _starts = new DeckMediaStarts(new MediaStarts(), _length, new FakeTextCatalog());
        _context.Attach(new DeckTarget(deck, new DeckActions(deck, _history, new SlideFactory(), new FakeTextCatalog()), () => _slide, () => 0, () => { },
            _ => { }, () => false, () => _slide.Find("film"), () => [], _ => { }, _ => { }, () => null, _ => { }, () => DeckViewMode.Normal, () => null,
            () => new ViewZoom(ViewZoomMode.FitWhole, 1), _ => { }, () => 1, () => false, _ => false,
            new DeckViewOptions(), _ => { }, (_, _) => false, (_, _, _) => false, () => null, () => null, () => null));
    }

    private MediaElement Film => (MediaElement)_slide.Find("film")!;

    [Fact]
    public async Task A_start_is_measured_once_and_is_one_undo_step()
    {
        await _starts.ChooseAsync(_context.Target!, _slide, "film", new MediaStartChoice(MediaStart.AfterPrevious));
        await _starts.ChooseAsync(_context.Target!, _slide, "film", new MediaStartChoice(MediaStart.WithPrevious, 500));

        Assert.Equal(4200, Assert.Single(_slide.Animations).DurationMs);
        Assert.Equal(1, _length.Measured);
        _history.Undo();
        Assert.Equal(new MediaStartChoice(MediaStart.AfterPrevious), _starts.Of(_slide, "film"));
        _history.Undo();
        Assert.Empty(_slide.Animations);
    }

    [Fact]
    public async Task The_commands_show_and_change_the_start_and_the_playback()
    {
        var commands = new DeckMediaPlaybackCommands(_context, _starts).GetCommands().ToDictionary(command => command.Id.Value);
        var context = new CommandContext(PulseOffice.Foundation.Modules.ModuleKind.Presentations, SelectionKind.Media, DocumentState.DocumentOpen);
        Assert.True(commands["deck.media.start.whenClicked"].IsChosen(context));

        await commands["deck.media.start.withPrevious"].Execute(context, CancellationToken.None);
        await commands["deck.media.acrossSlides"].Execute(context, CancellationToken.None);
        await commands["deck.media.fullScreen"].Execute(context, CancellationToken.None);

        Assert.True(commands["deck.media.start.withPrevious"].IsChosen(context));
        Assert.Equal((MediaElement.EverySlide, true), (Film.StopAfterSlides, Film.FullScreen));
    }

    [Fact]
    public void The_panel_changes_start_and_delay_through_the_animations()
    {
        var target = new DeckMediaFormatTarget(_context.Target!, _slide, "film", new FormatEditRounds(), new FakeTextCatalog(), _starts);
        var before = target.State;

        target.ChangeMedia("start", target.Media with { Start = (int)MediaStart.InClickSequence });
        target.ChangeMedia("delay", target.Media with { Delay = TimeSpan.FromSeconds(2) });
        target.ChangeMedia("rewind", target.Media with { RewindWhenFinished = true });

        Assert.Equal(new MediaStartChoice(MediaStart.InClickSequence, 2000), _starts.Of(_slide, "film"));
        Assert.True(Film.RewindWhenFinished);
        Assert.NotEqual(before, target.State);
    }
}
