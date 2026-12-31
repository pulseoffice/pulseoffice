using PulseOffice.UI.Controls.Choices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Exchange;

public sealed class PasteOptionsButton : Button
{
    private readonly IPasteOptionsOffer _offer;
    private readonly Flyout _flyout;
    private readonly StackPanel _list = new StackPanel { Spacing = 0 }.Sized(StackPanel.MinWidthProperty, m => m.Scaled(240));

    private readonly Func<bool> _belongsHere;

    public PasteOptionsButton(IPasteOptionsOffer offer, ITextCatalog texts, IIconCatalog? icons, Func<bool>? belongsHere = null, PulseOffice.UI.Controls.LiveLanguage.ILiveTexts? live = null)
    {
        _belongsHere = belongsHere ?? (() => true);
        ArgumentNullException.ThrowIfNull(texts);
        _offer = offer ?? throw new ArgumentNullException(nameof(offer));
        Content = icons?.Find("folio.clipboard.paste") is { } glyph
            ? new IconView(glyph, m => m.IconSize).Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary)
            : new TextBlock { Text = "⎘" };
        Padding = new Thickness(6, 4);
        BorderThickness = new Thickness(1);
        this.Themed(BackgroundProperty, Palette.Keys.SurfaceRaised).Themed(BorderBrushProperty, Palette.Keys.Border);
        this.Sized(PasteOptionsButton.MarginProperty, m => new Thickness(m.SpacingMedium));
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Bottom;
        IsVisible = false;
        (live ?? new PulseOffice.UI.Controls.LiveLanguage.LiveTexts(texts)).NameAndTip(this, catalog => catalog["pasteOptions.button"]);
        _flyout = new Flyout { Content = new ScrollViewer { Content = _list, MaxHeight = 420 }, Placement = Avalonia.Controls.PlacementMode.BottomEdgeAlignedLeft };
        _flyout.Opening += (_, _) => Fill();
        Flyout = _flyout;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _offer.Changed += OnOfferChanged;
        _tracker.Tick += OnTrack;
        Follow();
    }

    private void OnTrack(object? sender, EventArgs e) => Settle();

    private readonly Avalonia.Threading.DispatcherTimer _tracker = new() { Interval = TimeSpan.FromMilliseconds(120) };

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _offer.Changed -= OnOfferChanged;
        _tracker.Tick -= OnTrack;
        _tracker.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    private void OnOfferChanged(object? sender, EventArgs e) => Avalonia.Threading.Dispatcher.UIThread.Post(Follow);

    protected override Type StyleKeyOverride => typeof(Button);

    public IReadOnlyList<Button> Entries => [.. _list.Children.OfType<Button>()];

    public void Open()
    {
        if (!IsVisible) return;
        _flyout.ShowAt(this);
    }

    public void Follow()
    {
        IsVisible = _offer.IsOffered && _belongsHere();
        if (!IsVisible) _flyout.Hide();
        Settle();
        _tracker.IsEnabled = IsVisible && _offer.Place is not null;
    }

    private void Settle()
    {
        var current = IsVisible ? _offer.Place : null;
        var inView = current is null || current.Bounds.Intersects(new Rect(current.Host.Bounds.Size));
        Opacity = inView ? 1 : 0;
        IsHitTestVisible = inView;
        var spot = current is { } place && Parent is Visual parent
            ? place.Host.TranslatePoint(this.IsMirrored() == place.Host.IsMirrored() ? place.Bounds.BottomRight : place.Bounds.BottomLeft, parent)
            : null;
        if (spot is not { } at || Parent is not Control area)
        {
            Anchor(null);
            return;
        }
        var metrics = InterfaceMetrics.GetCurrent(this);
        var size = DesiredSize.Width > 0 ? DesiredSize : new Size(metrics.IconSize + 12, metrics.IconSize + 8);
        var x = Math.Round(Math.Clamp(at.X + 2, 0, Math.Max(0, area.Bounds.Width - size.Width)));
        var y = Math.Round(Math.Clamp(at.Y + 2, 0, Math.Max(0, area.Bounds.Height - size.Height)));
        Anchor(new Point(x, y));
    }

    public Point? Spot { get; private set; }

    private void Anchor(Point? spot)
    {
        if (spot == Spot && (spot is not null || HorizontalAlignment == HorizontalAlignment.Right)) return;
        Spot = spot;
        if (spot is not { } at)
        {
            RenderTransform = null;
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Bottom;
            this.Sized(PasteOptionsButton.MarginProperty, m => new Thickness(m.SpacingMedium));
            return;
        }
        if (HorizontalAlignment != HorizontalAlignment.Left)
        {
            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalAlignment = VerticalAlignment.Top;
            Margin = default;
        }
        RenderTransform = new Avalonia.Media.TranslateTransform(at.X, at.Y);
    }

    public void Fill()
    {
        _list.Children.Clear();
        for (var index = 0; index < _offer.Options.Count; index++)
        {
            var option = _offer.Options[index];
            var chosen = index;
            var face = new StackPanel
            {
                Spacing = 1,
                Children =
                {
                    new TextBlock { Text = option.Label }.Sized(TextBlock.FontSizeProperty, m => m.FontSize),
                    new TextBlock { Text = option.Description, TextWrapping = Avalonia.Media.TextWrapping.Wrap }.Sized(TextBlock.MaxWidthProperty, m => m.Scaled(320)).Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                        .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                },
            };
            var entry = new ChoiceButton
            {
                Content = face,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left,
            }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, 4));
            entry.Classes.Add("ribbon");
            entry.MarkChosen(index == _offer.Chosen);
            AutomationProperties.SetName(entry, option.Label);
            AutomationProperties.SetHelpText(entry, option.Description);
            entry.Click += (_, _) =>
            {
                _flyout.Hide();
                _offer.Choose(chosen);
            };
            _list.Children.Add(entry);
        }
    }
}
