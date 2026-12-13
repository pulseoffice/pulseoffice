using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Theming;

public sealed class ResourceBrushes
{
    private const double DarkestPaper = 0.4;

    private readonly IBrush _plainPaper = new SolidColorBrush(Palette.Colors(PaletteVariant.Light)[Palette.Keys.Page]);

    public IBrush Paper(Control owner) =>
        Find(owner, Palette.Keys.Page, _plainPaper) is ISolidColorBrush paper && paper.Color.ToHsl().L >= DarkestPaper ? paper : _plainPaper;

    public IBrush Find(Control owner, string key, IBrush fallback)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!owner.TryFindResource(key, owner.ActualThemeVariant, out var value)) return fallback;
        return value switch
        {
            IBrush brush => brush,
            Color colour => new SolidColorBrush(colour),
            _ => fallback,
        };
    }
}
