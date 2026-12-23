using Avalonia.Controls;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;

namespace PulseOffice.Presentations.UI.Design;

public sealed record LayoutThumbnail(Theme Theme, SlideMaster Master, SlideLayoutTemplate Layout, SlideSize Size) : RibbonThumbnail
{
    public HeaderFooterSettings? HeaderFooter { get; init; }

    public string? Language { get; init; }
}

public sealed record LayoutChoice(string Key, SlideMaster Master, SlideLayoutTemplate Layout, string Title, string? Section);

public interface ILayoutChoices
{
    IReadOnlyList<LayoutChoice> For(Presentation deck, Slide? current);

    LayoutChoice? Resolve(Presentation deck, Slide? current, string key);

    string? KeyOf(Presentation deck, Slide slide);

    IReadOnlyList<RibbonChoice> Ribbon(Presentation deck, Slide? current);

    string Title(SlideMaster master, SlideLayoutTemplate layout);
}

public sealed class LayoutChoices(IDeckChoiceNames names) : ILayoutChoices
{
    private const char Separator = '\u001F';

    public IReadOnlyList<LayoutChoice> For(Presentation deck, Slide? current)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var own = current is null ? deck.Master : deck.MasterOf(current);
        var masters = new[] { own }.Concat(deck.Masters.Where(master => !ReferenceEquals(master, own))).ToList();
        var grouped = masters.Count > 1;
        return [.. masters.SelectMany(master => master.Layouts.Select(layout =>
            new LayoutChoice(Key(master, layout), master, layout, Title(master, layout), grouped ? master.Name : null)))];
    }

    public LayoutChoice? Resolve(Presentation deck, Slide? current, string key) =>
        For(deck, current).FirstOrDefault(choice => string.Equals(choice.Key, key, StringComparison.Ordinal));

    public string? KeyOf(Presentation deck, Slide slide)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(slide);
        var master = deck.MasterOf(slide);
        var layout = master.Template(slide);
        return master.Layouts.Contains(layout) ? Key(master, layout) : null;
    }

    public IReadOnlyList<RibbonChoice> Ribbon(Presentation deck, Slide? current) =>
        [.. For(deck, current).Select(choice => new RibbonChoice(choice.Key, choice.Title)
        {
            Thumbnail = new LayoutThumbnail(ReferenceEquals(choice.Master, deck.Master) ? deck.Theme : choice.Master.Theme, choice.Master, choice.Layout, deck.Size)
            {
                HeaderFooter = deck.HeaderFooter,
                Language = deck.TextLanguage,
            },
            Section = choice.Section,
        })];

    public string Title(SlideMaster master, SlideLayoutTemplate layout) =>
        layout.HasOwnName ? layout.Name : names.Layout(layout.Kind);

    private string Key(SlideMaster master, SlideLayoutTemplate layout) => $"{master.Id}{Separator}{layout.Id}";
}

public interface ILayoutPreviews
{
    Control Create(Theme theme, SlideMaster master, SlideLayoutTemplate layout, SlideSize size, double width, double height);

    Control Create(LayoutThumbnail thumbnail, double width, double height);

    Slide Sample(SlideLayoutTemplate layout);
}

public sealed class LayoutPreviews(ISlideRenderer renderer, ISlideFactory slides, PulseOffice.Localization.ITextCatalog texts, HeaderFooterResolver chrome) : ILayoutPreviews
{
    public Control Create(Theme theme, SlideMaster master, SlideLayoutTemplate layout, SlideSize size, double width, double height) =>
        Create(new LayoutThumbnail(theme, master, layout, size), width, height);

    public Control Create(LayoutThumbnail thumbnail, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(thumbnail);
        var slide = Sample(thumbnail.Layout);
        var shown = thumbnail.HeaderFooter is { } settings
            ? chrome.Resolve(settings, slide, 1, DateTime.Now, thumbnail.Master.Elements, thumbnail.Language)
            : default;
        return new Themes.ThemePreview(renderer, slide, thumbnail.Size, thumbnail.Theme, thumbnail.Master)
        {
            Width = width,
            Height = height,
            OutlinesPlaceholders = true,
            Chrome = shown,
        };
    }

    public Slide Sample(SlideLayoutTemplate layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var slide = slides.Create("layout-preview", layout);
        foreach (var element in slide.Elements.OfType<TextElement>().ToList())
            if (element.Text.PlainText.Length == 0 && Prompt(element) is { Length: > 0 } prompt)
                slide.Replace(element with { Text = element.Text.WithPlainText(prompt) });
        return slide;
    }

    private string? Prompt(TextElement element) => element.Prompt ?? element.Text.Role switch
    {
        PlaceholderRole.Title => texts["deck.placeholder.title"],
        PlaceholderRole.Subtitle => texts["deck.placeholder.subtitle"],
        PlaceholderRole.Body => texts["deck.placeholder.body"],
        PlaceholderRole.Text => texts["deck.placeholder.text"],
        _ => null,
    };
}

public sealed class LayoutThumbnailPainter(ILayoutPreviews previews) : IRibbonThumbnailPainter
{
    public bool Accepts(RibbonThumbnail thumbnail) => thumbnail is LayoutThumbnail;

    public Control Paint(RibbonThumbnail thumbnail, double width, double height)
    {
        return previews.Create((LayoutThumbnail)thumbnail, width, height);
    }
}
