using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Scripting.Editor;

public sealed class DocumentationPanel : UserControl
{
    private static readonly FontFamily Mono = new("Menlo, Consolas, monospace");

    private readonly IReadOnlyDictionary<string, string> _texts;
    private readonly StackPanel _body;

    public DocumentationPanel(IReadOnlyDictionary<string, string> texts)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _body = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        Content = new ScrollViewer
        {
            Content = _body,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        }.Sized(ScrollViewer.PaddingProperty, m => new Thickness(0, m.SpacingSmall, m.SpacingSmall, 0));
    }

    public void ShowEmpty(string message)
    {
        _body.Children.Clear();

        _body.Children.Add(new TextBlock
        {
            Text = message,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
    }

    public void ShowGuide()
    {
        _body.Children.Clear();

        _body.Children.Add(Heading(_texts["guide.title"]));

        foreach (var key in new[] { "guide.editor", "guide.docs", "guide.language", "guide.lists" })
        {
            var parts = _texts[key].Split('|', 2);

            _body.Children.Add(new TextBlock
            {
                Text = parts[0],
                FontWeight = FontWeight.SemiBold,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

            _body.Children.Add(new TextBlock
            {
                Text = parts.Length > 1 ? parts[1] : string.Empty,
                TextWrapping = TextWrapping.Wrap,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSize)
                .Sized(TextBlock.LineHeightProperty, m => m.FontSize * 1.45)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));
        }
    }

    private Control Heading(string text) => new TextBlock
    {
        Text = text,
        FontWeight = FontWeight.SemiBold,
        TextWrapping = TextWrapping.Wrap,
    }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);

    public void Show(DocumentationTopic topic)
    {
        ArgumentNullException.ThrowIfNull(topic);

        _body.Children.Clear();

        _body.Children.Add(new TextBlock
        {
            Text = topic.Title,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));

        _body.Children.Add(Signature(topic.Signature));

        if (topic.Summary is { Length: > 0 })
            _body.Children.Add(new TextBlock
            {
                Text = topic.Summary,
                TextWrapping = TextWrapping.Wrap,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSize)
                .Sized(TextBlock.LineHeightProperty, m => m.FontSize * 1.45)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingSmall / 2, 0, 0))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));

        if (topic.IsDiagnostic)
            _body.Children.Add(new TextBlock
            {
                Text = $"{_texts.GetValueOrDefault("diagnostic")}: {_texts.GetValueOrDefault("diagnostic.note")}",
                TextWrapping = TextWrapping.Wrap,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingSmall / 2, 0, 0))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        if (topic.Example.Length > 0)
        {
            _body.Children.Add(new TextBlock
            {
                Text = _texts.GetValueOrDefault("example") ?? string.Empty,
                FontWeight = FontWeight.SemiBold,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
            _body.Children.Add(new TextBlock
            {
                Text = topic.Example,
                FontFamily = Mono,
                TextWrapping = TextWrapping.Wrap,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));
        }

        if (topic.Parameters.Count == 0) return;

        _body.Children.Add(new TextBlock
        {
            Text = _texts["parameters"],
            FontWeight = FontWeight.SemiBold,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        foreach (var parameter in topic.Parameters) _body.Children.Add(Parameter(parameter));
    }

    private Control Signature(string signature)
    {
        var text = new TextBlock
        {
            FontFamily = Mono,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall + 1);

        var open = signature.IndexOf('(', StringComparison.Ordinal);
        var colon = signature.LastIndexOf(':');

        if (open > 0 && colon > open)
        {
            text.Inlines =
            [
                Piece(signature[..open], Palette.Keys.TextPrimary, FontWeight.SemiBold),
                Piece(signature[open..colon], Palette.Keys.TextSecondary),
                Piece(signature[colon..], Palette.Keys.Success),
            ];
        }
        else if (colon > 0)
        {
            text.Inlines =
            [
                Piece(signature[..colon], Palette.Keys.TextPrimary, FontWeight.SemiBold),
                Piece(signature[colon..], Palette.Keys.Success),
            ];
        }
        else
        {
            text.Text = signature;
        }

        return new Border
        {
            Child = text,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall / 2))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Sized(Border.MarginProperty, m => new Thickness(0, m.SpacingSmall / 2, 0, 0))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
    }

    private Control Parameter(DocumentationParameter parameter)
    {
        var line = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Sized(TextBlock.LineHeightProperty, m => m.FontSizeSmall * 1.5)
            .Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));

        line.Inlines =
        [
            Piece(parameter.Name, Palette.Keys.Warning, FontWeight.SemiBold, Mono),
            Piece("  " + parameter.Description, Palette.Keys.TextSecondary),
        ];

        return line;
    }

    private static Run Piece(
        string text, string colourKey, FontWeight weight = FontWeight.Normal, FontFamily? family = null)
    {
        var run = new Run(text) { FontWeight = weight };

        if (family is not null) run.FontFamily = family;

        return run.ThemedInline(Avalonia.Controls.Documents.Run.ForegroundProperty, colourKey);
    }

    public Control TopicItem(IReadOnlyList<DocumentationTopic> shown, int index)
    {
        var topic = shown[index];
        var text = new TextBlock { Text = topic.Title };
        if (!topic.IsDiagnostic)
            return text;
        text.Themed(TextBlock.ForegroundProperty, Palette.Keys.Warning);
        if (index == 0 || shown[index - 1].IsDiagnostic)
            return text;
        var divided = new Border
        {
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = text,
        }
            .Sized(Border.PaddingProperty, m => new Thickness(0, m.SpacingSmall, 0, 0))
            .Sized(Border.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        divided.Themed(Border.BorderBrushProperty, Palette.Keys.BorderStrong);
        return divided;
    }
}
