using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

internal sealed class SlideTile(Slide slide, Border frame, Border edge, TextBlock number, PulseOffice.UI.Controls.Panels.ViewportDeferredHost picture)
{
    public Slide Slide => slide;

    public Border Frame => frame;

    public Border Edge => edge;

    public TextBlock Number => number;

    public PulseOffice.UI.Controls.Panels.ViewportDeferredHost Picture => picture;

    public SlideView? RealizedThumb { get; set; }

    public SlideView Thumb
    {
        get
        {
            picture.Realize();
            return RealizedThumb!;
        }
    }
}

internal sealed class DeckSlideTiles(DeckViewState state, ISlideRenderer renderer, PulseOffice.UI.Controls.Objects.IAnimatedImageProbe stillImages)
{
    private readonly PulseOffice.UI.Controls.Text.TextDecorationFactory _decorations = new();

    private const double DigitShare = 0.66;

    private const double VeilOpacity = 0.55;

    public SlideTile Create(Slide slide, int index)
    {
        var deck = state.Deck;
        var digits = Math.Max(2, deck.Slides.Count.ToString(CultureInfo.InvariantCulture).Length);
        var number = new TextBlock
        {
            Text = (index + 1).ToString(CultureInfo.CurrentCulture),
            TextAlignment = TextAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            TextDecorations = slide.Hidden ? _decorations.Strikethrough() : null,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Sized(TextBlock.WidthProperty, m => Math.Ceiling(digits * m.FontSizeSmall * DigitShare))
            .Sized(TextBlock.MarginProperty, m => new Thickness(0, 2, m.SpacingSmall, 0));

        SlideTile? tile = null;
        var deferred = new PulseOffice.UI.Controls.Panels.ViewportDeferredHost(() => Picture(tile!), (double)deck.Size.Height.Value / deck.Size.Width.Value);
        var edge = new Border { Child = deferred, BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(2), VerticalAlignment = VerticalAlignment.Top };

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        Grid.SetColumn(edge, 1);
        row.Children.Add(number);
        row.Children.Add(edge);

        var frame = new Border
        {
            Child = row,
            Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand),
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall / 2))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        tile = new SlideTile(slide, frame, edge, number, deferred);
        Mark(tile);
        return tile;
    }

    private Control Picture(SlideTile tile)
    {
        var deck = state.Deck;
        var slide = tile.Slide;
        var thumb = new SlideView(renderer, stillImages)
        {
            Deck = deck,
            Size = deck.Size,
            DeckTheme = deck.Theme,
            Master = deck.Master,
            Padding = 0,
            Zoom = PulseOffice.Foundation.Zoom.ViewZoom.Width,
            RendersAtFullSize = true,
            Chrome = state.ChromeFor(slide),
            Fields = new SlideFieldsFactory().For(deck, slide),
        };
        thumb.Show(slide);
        tile.RealizedThumb = thumb;
        if (!slide.Hidden) return thumb;
        return new Panel
        {
            Children =
            {
                thumb,
                new Border { Opacity = VeilOpacity, IsHitTestVisible = false }.Themed(Border.BackgroundProperty, Palette.Keys.Surface),
            },
        };
    }

    public void Mark(SlideTile tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        var current = ReferenceEquals(tile.Slide, state.Current);
        var chosen = current || state.Slides.Marks(tile.Slide, state.Current);
        tile.Edge.Themed(Border.BorderBrushProperty, chosen ? AccentService.AccentKey : Palette.Keys.Border);
        tile.Edge.BorderThickness = new Thickness(chosen ? 2 : 1);
        tile.Edge.Margin = new Thickness(chosen ? 0 : 1);
        tile.Number.FontWeight = current ? FontWeight.SemiBold : FontWeight.Normal;
        tile.Number.Themed(TextBlock.ForegroundProperty, chosen ? AccentService.AccentTextKey : Palette.Keys.TextSecondary);
        var chrome = state.ChromeFor(tile.Slide);
        if (tile.RealizedThumb is { } thumb && thumb.Chrome != chrome) thumb.Chrome = chrome;
    }
}
