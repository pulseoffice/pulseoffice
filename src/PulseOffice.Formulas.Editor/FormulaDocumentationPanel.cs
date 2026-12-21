using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Formulas;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Formulas.Editor;

public sealed class FormulaDocumentationPanel : UserControl
{
    private static readonly FontFamily Mono = new("Menlo, Consolas, monospace");

    private readonly IReadOnlyDictionary<string, string> _texts;
    private readonly StackPanel _body;

    public FormulaDocumentationPanel(IReadOnlyDictionary<string, string> texts)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _body = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        Content = new ScrollViewer
        {
            Content = _body,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        }.Sized(ScrollViewer.PaddingProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
    }

    public void ShowEmpty(string message)
    {
        _body.Children.Clear();
        _body.Children.Add(Secondary(message));
    }

    public void ShowGuide()
    {
        _body.Children.Clear();

        _body.Children.Add(Heading(_texts["guide.title"]));

        foreach (var key in new[] { "guide.syntax", "guide.palette", "guide.preview", "guide.problems" })
            _body.Children.Add(Secondary(_texts[key]));
    }

    public void Show(FormulaEntry entry, string title, string? summary)
    {
        ArgumentNullException.ThrowIfNull(entry);

        _body.Children.Clear();

        _body.Children.Add(Heading(title));

        var sample = new FormulaSample { GlyphSize = 24 }.Sized(FormulaSample.HeightProperty, m => m.Scaled(54));
        sample.Show(entry.Snippet);

        _body.Children.Add(Plate(sample));
        _body.Children.Add(Snippet(entry.Snippet));

        if (summary is { Length: > 0 }) _body.Children.Add(Secondary(summary));

        _body.Children.Add(new TextBlock
        {
            Text = _texts["insertHint"],
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
    }

    private Control Plate(Control child)
    {
        var plate = new Border
        {
            Child = child,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

        plate.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised);
        plate.Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        plate.BorderThickness = new Thickness(1);

        return plate;
    }

    private Control Snippet(string snippet)
    {
        var text = new TextBlock
        {
            FontFamily = Mono,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);

        text.Inlines?.Add(new Run(snippet)
            .ThemedInline(Run.ForegroundProperty, "PulseAccentText"));

        return Plate(text);
    }

    private Control Heading(string text) => new TextBlock
    {
        Text = text,
        FontWeight = FontWeight.SemiBold,
        TextWrapping = TextWrapping.Wrap,
        HorizontalAlignment = HorizontalAlignment.Left,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);

    private Control Secondary(string text) => new TextBlock
    {
        Text = text,
        TextWrapping = TextWrapping.Wrap,
    }
        .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
        .Sized(TextBlock.LineHeightProperty, m => m.FontSizeSmall * 1.5)
        .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
}
