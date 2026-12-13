using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI;

public sealed class DeckNotesPane : UserControl
{
    private const double NotesFontSize = 14;

    private readonly TextBlock _title;
    private readonly ITextCatalog _texts;
    private readonly DesignTokens.Metrics _metrics;

    public DeckNotesPane(ITextCatalog texts, DesignTokens.Metrics metrics, double shortest, double tallest)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _metrics = metrics;
        _title = new TextBlock { FontSize = metrics.FontSizeSmall, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center }
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Box = new TextBox
        {
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            FontSize = NotesFontSize,
            MinHeight = shortest,
            MaxHeight = tallest,
            VerticalContentAlignment = VerticalAlignment.Top,
        };
        Heading = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Children = { _title } };
        Content = new StackPanel { Spacing = metrics.SpacingSmall, Children = { Heading, Box } };
        Retitle();
    }

    public TextBox Box { get; }

    public Grid Heading { get; }

    public void Retitle()
    {
        _title.Text = _texts["deck.presenter.notes"];
        Box.PlaceholderText = _texts["deck.notes.placeholder"];
        AutomationProperties.SetName(Box, _texts["deck.presenter.notes"]);
    }

    public DeckNotesPane WithNavigation(int index, int count, Action<int> goTo)
    {
        var position = new TextBlock
        {
            Text = _texts.Format("deck.status.slide", index + 1, count),
            FontSize = _metrics.FontSizeSmall,
            VerticalAlignment = VerticalAlignment.Center,
        }.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = _metrics.SpacingSmall,
            Children =
            {
                Step(InterfaceGlyphs.ChevronLeft, "command.deck.navigate.previous.title", index > 0, () => goTo(index - 1)),
                position,
                Step(InterfaceGlyphs.ChevronRight, "command.deck.navigate.next.title", index < count - 1, () => goTo(index + 1)),
            },
        };
        Grid.SetColumn(row, 1);
        Heading.Children.Add(row);
        return this;
    }

    private Button Step(IconGeometry glyph, string key, bool enabled, Action run)
    {
        var button = new Button
        {
            Content = new IconView(glyph, 14).Themed(IconView.ForegroundProperty, Palette.Keys.TextPrimary),
            Padding = new Thickness(_metrics.SpacingSmall),
            IsEnabled = enabled,
        };
        AutomationProperties.SetName(button, _texts[key]);
        ToolTip.SetTip(button, _texts[key]);
        button.Click += (_, _) => run();
        return button;
    }
}
