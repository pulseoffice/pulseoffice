using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Tabs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class RibbonTabStrip : TabStrip<RibbonTab>
{
    private const double SidePadding = 16;
    private const double Gap = 2;
    private const double AccentBar = 2;

    public RibbonTabStrip(DesignTokens.Metrics metrics) : base(metrics)
    {
        Height = metrics.ControlHeight + metrics.SpacingSmall;
        ClipToBounds = true;
    }

    private Pen? _borderPen;
    private Pen? _seamPen;

    public event EventHandler<RibbonTab>? TabChosen;

    public RibbonTab? Current => SelectedIndex >= 0 && SelectedIndex < Items.Count ? Items[SelectedIndex] : null;

    protected override TabGeometry Geometry => new(SidePadding / 2, SidePadding, Gap, Metrics.FontSize + 1);

    public IReadOnlyList<RibbonTab> Tabs => Items;

    public void Choose(int index) => SelectAt(index);

    public void Replace(IReadOnlyList<RibbonTab> tabs) => Swap(tabs);

    public void Show(IReadOnlyList<RibbonTab> tabs, string? keepTitle)
    {
        ArgumentNullException.ThrowIfNull(tabs);
        var restored = tabs.ToList().FindIndex(tab => tab.Title == keepTitle);
        Present(tabs, restored >= 0 ? restored : 0);
        if (Current is { } current) TabChosen?.Invoke(this, current);
    }

    protected override bool FitsAvailableWidth => true;

    protected override string Title(RibbonTab item) => item.Title;

    protected override void DrawBackground(DrawingContext context)
    {
        var baseline = Bounds.Height - 0.5;
        context.DrawLine(BorderPen(), new Point(0, baseline), new Point(Bounds.Width, baseline));
    }

    protected override void DrawTab(DrawingContext context, RibbonTab item, Rect bounds, FormattedText text, bool selected, bool hovered)
    {
        var body = bounds.Deflate(new Thickness(0, 3, 0, 0));
        var radius = new CornerRadius(Metrics.RadiusSoft, Metrics.RadiusSoft, 0, 0);
        var look = ContextualLook(item, selected, hovered, ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark);
        var band = new Rect(body.X + Metrics.RadiusSoft / 2, body.Y, body.Width - Metrics.RadiusSoft, AccentBar + (look is not null && selected ? 1 : 0));

        if (selected)
        {
            var surface = Themed(Palette.Keys.SurfaceRaised, Brushes.White);
            var baseline = Bounds.Height - 0.5;
            var accent = this.FindResource("PulseAccent") as IBrush ?? Brushes.SteelBlue;
            context.DrawRectangle(surface, BorderPen(), new RoundedRect(body, radius));
            if (look is { } tinted) context.DrawRectangle(new SolidColorBrush(tinted.Tint), null, new RoundedRect(body, radius));
            context.DrawLine(SeamPen(surface), new Point(body.X + 1, baseline), new Point(body.Right - 1, baseline));
            context.FillRectangle(look is { } banded ? new SolidColorBrush(banded.Band) : accent, band);
            text.SetForegroundBrush(look is { } inked ? new SolidColorBrush(inked.Text) : this.FindResource("PulseAccentText") as IBrush ?? accent);
        }
        else if (look is { } tinted)
        {
            context.DrawRectangle(new SolidColorBrush(tinted.Tint), null, new RoundedRect(body, radius));
            context.FillRectangle(new SolidColorBrush(tinted.Band), band);
            text.SetForegroundBrush(new SolidColorBrush(tinted.Text));
        }
        else
        {
            if (hovered) context.DrawRectangle(Themed(Palette.Keys.Hover, Brushes.Transparent), null, new RoundedRect(body, radius));
            text.SetForegroundBrush(Themed(Palette.Keys.TextSecondary, Brushes.Gray));
        }

        context.DrawText(text, new Point(bounds.X + (bounds.Width - text.Width) / 2, bounds.Y + (bounds.Height - text.Height) / 2 + 1));
    }

    public static ContextualTabLook? ContextualLook(RibbonTab item, bool selected, bool hovered, bool dark)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is not { IsContextual: true, AccentHex: { } hex } || !Color.TryParse(hex, out var accent)) return null;
        var strength = (dark ? 0.20 : 0.10) + (hovered && !selected ? 0.10 : 0);
        var tint = new Color((byte)Math.Round(255 * strength), accent.R, accent.G, accent.B);
        var text = dark ? new Color(255, Lighten(accent.R), Lighten(accent.G), Lighten(accent.B)) : accent;
        return new ContextualTabLook(accent, tint, text);
    }

    private static byte Lighten(byte channel) => (byte)(channel + (255 - channel) * 0.45);

    private Pen BorderPen()
    {
        var brush = Themed(Palette.Keys.Border, Brushes.Gray);
        if (_borderPen is null || !ReferenceEquals(_borderPen.Brush, brush)) _borderPen = new Pen(brush, 1);
        return _borderPen;
    }

    private Pen SeamPen(IBrush surface)
    {
        if (_seamPen is null || !ReferenceEquals(_seamPen.Brush, surface)) _seamPen = new Pen(surface, 2);
        return _seamPen;
    }

    protected override void Chosen(int index, RibbonTab item) => TabChosen?.Invoke(this, item);

    public event EventHandler<RibbonTab>? TabPressed;

    public event EventHandler<RibbonTab>? TabDoubleTapped;

    protected override void Pressed(int index, RibbonTab item) => TabPressed?.Invoke(this, item);

    protected override void DoubleTappedOn(int index, RibbonTab item) => TabDoubleTapped?.Invoke(this, item);
}

public sealed record ContextualTabLook(Color Band, Color Tint, Color Text);
