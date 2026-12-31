using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public sealed record ChosenChrome(ChromeKind Kind, PlaceholderTemplate Place, string Sample, Action<PlaceholderTemplate> Commit)
{
    public Action? Reset { get; init; }

    public Action? Hide { get; init; }

    public RichText Text => new(Place.Role, [Place.Seed with { Text = Sample, Runs = [] }]);

    public void Move(DocumentRect bounds) => Commit(Place with { Bounds = bounds });

    public void Format(Func<RichText, (int Start, int End)?, RichText> transform)
    {
        ArgumentNullException.ThrowIfNull(transform);
        if (transform(Text, null) is not { Paragraphs: [var changed, ..] }) return;
        var run = changed.EffectiveRuns()[0];
        Commit(Place with
        {
            Seed = Place.Seed with
            {
                Align = changed.Align,
                Direction = changed.Direction,
                FontSize = run.FontSize ?? changed.FontSize,
                Bold = run.Bold,
                Italic = run.Italic,
                Color = run.Color,
                ColorRole = run.ColorRole,
            },
        });
    }
}

internal sealed class DeckChromeChoice(DeckViewState state)
{
    private readonly SlideView _canvas = state.Canvas;

    public ChosenChrome? Current() => state.Mode switch
    {
        DeckViewMode.Master => state.MasterChrome(),
        DeckViewMode.NotesMaster or DeckViewMode.HandoutMaster => null,
        _ => OnSlide(),
    };

    private ChosenChrome? OnSlide()
    {
        if (state.Current is not { } slide || _canvas.SelectedChrome is not { } kind) return null;
        var places = _canvas.ChromePlaces;
        var actions = state.Actions;
        return new ChosenChrome(kind, places.Of(state.Deck.MasterOf(slide), slide, kind, state.Deck.Size), _canvas.Chrome.TextOf(kind) ?? string.Empty,
            place => actions.SetSlideChrome(slide, places.With(slide.Chrome, kind, place)))
        {
            Reset = places.IsOwn(slide, kind) ? () => actions.SetSlideChrome(slide, places.With(slide.Chrome, kind, null)) : null,
            Hide = () => actions.SetSlideHeaderFooter(slide, Without(slide.HeaderFooter ?? state.Deck.HeaderFooter with { ShowOnTitleSlide = true }, kind)),
        };
    }

    public ChosenChrome? OnMaster(SlideView canvas, SlideMaster master, SlideLayoutTemplate layout)
    {
        if (canvas.SelectedChrome is not { } kind) return null;
        var places = canvas.ChromePlaces;
        var actions = state.Actions;
        var sample = canvas.Chrome.TextOf(kind) ?? string.Empty;
        if (state.MasterObjectScope == MasterObjectScope.Master)
            return new ChosenChrome(kind, places.OfMaster(master, kind, state.Deck.Size), sample, place => actions.ReplaceMaster(master with { Chrome = places.With(master.Chrome, kind, place) }))
            {
                Reset = master.Chrome.Any(place => places.KindOf(place.Slot) == kind) ? () => actions.ReplaceMaster(master with { Chrome = places.With(master.Chrome, kind, null) }) : null,
            };
        void Lay(PlaceholderTemplate? place) => actions.ReplaceMaster(master with
        {
            Layouts = [.. master.Layouts.Select(each => string.Equals(each.Id, layout.Id, StringComparison.Ordinal) ? each with { Placeholders = places.With(each.Placeholders, kind, place) } : each)],
        });
        return new ChosenChrome(kind, places.Of(master, layout, kind, state.Deck.Size), sample, Lay)
        {
            Reset = layout.Placeholders.Any(place => places.KindOf(place.Slot) == kind) ? () => Lay(null) : null,
        };
    }

    private HeaderFooterSettings Without(HeaderFooterSettings settings, ChromeKind kind) => kind switch
    {
        ChromeKind.Date => settings with { ShowDate = false },
        ChromeKind.Footer => settings with { ShowFooter = false },
        _ => settings with { ShowSlideNumber = false },
    };
}
