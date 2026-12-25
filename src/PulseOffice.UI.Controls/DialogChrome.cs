using PulseOffice.Foundation.Text;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public class DialogChrome(IIconCatalog icons)
{
    protected IIconCatalog Icons { get; } = icons ?? throw new ArgumentNullException(nameof(icons));

    public TextBlock Caption(string text) => new TextBlock
    {
        Text = HeadingCase.Capitals(text),
        FontWeight = FontWeight.Medium,
        LetterSpacing = 0.6,
        VerticalAlignment = VerticalAlignment.Center,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    public TextBlock Caption(string text, Func<DesignTokens.Metrics, Thickness> margin) =>
        Caption(text).Sized(TextBlock.MarginProperty, margin);

    public TextBlock Description(string text) => new TextBlock
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    public Control Icon(string key, double size) =>
        Icons.Find(key) is { } geometry
            ? new IconView(geometry, m => m.IconOf(size)) { VerticalAlignment = VerticalAlignment.Center }
                .Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary)
            : new Border().Sized(Border.WidthProperty, m => m.IconOf(size)).Sized(Border.HeightProperty, m => m.IconOf(size));

    public Border Dot()
    {
        var dot = new Border
        {
            Width = 6,
            Height = 6,
            CornerRadius = new CornerRadius(3),
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(Border.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, 0));
        dot.Bind(Border.BackgroundProperty, dot.GetResourceObservable("PulseAccent"));
        return dot;
    }

    public Border Card(Control child) =>
        new RoundedFrame(child, m => m.RadiusSoft).Themed(Border.BackgroundProperty, Palette.Keys.Surface);
}
