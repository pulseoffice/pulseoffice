using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.DataDialogs;

public sealed class ValidationHelpPane : UserControl
{
    private readonly TextBlock _balloonTitle;
    private readonly TextBlock _balloonText;
    private readonly Border _balloon;
    private readonly LedgerDialogKit _kit;

    public ValidationHelpPane(LedgerDialogKit kit, string title, string message, bool show = true)
    {
        ArgumentNullException.ThrowIfNull(kit);
        _kit = kit;
        Title = new TextBox { Text = title, MaxLength = 32 }.Sized(TextBox.MinWidthProperty, m => m.Scaled(240));
        Message = new TextBox { Text = message, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 255 }.Sized(TextBox.MinWidthProperty, m => m.Scaled(240)).Sized(TextBox.HeightProperty, m => m.Scaled(96));
        ShowOnSelect = kit.Check("validation.showInput", show || title.Length + message.Length == 0);

        _balloonTitle = new TextBlock { FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        _balloonText = new TextBlock { TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        _balloon = new Border
        {
            BorderThickness = new Thickness(1),
            Margin = new Thickness(24, 4, 0, 0),
            Child = new StackPanel { Spacing = 2, Children = { _balloonTitle, _balloonText } },
        }.Sized(Border.WidthProperty, m => m.Scaled(170))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.Radius))
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised)
            .Themed(Border.BorderBrushProperty, Palette.Keys.BorderStrong);

        var layout = new TwoPaneDialogLayout()
        {
            Header = kit.Help("validation.help.explanation"),
            Preview = new StackPanel
            {
                Children = { kit.Caption("validation.preview"), new ValidationCellSketch(), _balloon },
            }.Sized(StackPanel.WidthProperty, m => m.Scaled(200)).Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
        };
        var section = layout.AddSection((string?)null);
        section.Add(null, ShowOnSelect, DialogRowKind.Indented);
        section.Add(kit["validation.inputTitle"], Title);
        section.Add(kit["validation.inputMessage"], Message, alignTop: true);
        Layout = layout;
        Content = layout;

        Title.TextChanged += (_, _) => Refresh();
        Message.TextChanged += (_, _) => Refresh();
        ShowOnSelect.IsCheckedChanged += (_, _) => Refresh();
        Refresh();
    }

    public TwoPaneDialogLayout Layout { get; }

    public TextBox Title { get; }

    public TextBox Message { get; }

    public CheckBox ShowOnSelect { get; }

    public bool BalloonVisible => _balloon.IsVisible;

    public string BalloonText => $"{_balloonTitle.Text}|{_balloonText.Text}";

    private void Refresh()
    {
        var title = Title.Text ?? string.Empty;
        var message = Message.Text ?? string.Empty;
        _balloonTitle.Text = title;
        _balloonTitle.IsVisible = title.Length > 0;
        _balloonText.Text = message.Length > 0 ? message : _kit["validation.preview.noMessage"];
        _balloon.IsVisible = ShowOnSelect.IsChecked == true;
        Title.IsEnabled = Message.IsEnabled = ShowOnSelect.IsChecked == true;
    }
}

public sealed class ValidationErrorPane : UserControl
{
    private readonly IValidationAlertContents _contents;
    private readonly TextBlock _cardTitle;
    private readonly TextBlock _cardText;
    private readonly DockPanel _cardButtons;
    private readonly Border _card;

    public ValidationErrorPane(LedgerDialogKit kit, IValidationAlertContents contents, ValidationAlert alert, string title, string message, bool show = true)
    {
        ArgumentNullException.ThrowIfNull(kit);
        _contents = contents ?? throw new ArgumentNullException(nameof(contents));
        Alert = kit.Choices("validation.alert",
        [
            ("stop", "validation.alert.stop", "validation.alert.stop"),
            ("warning", "validation.alert.warning", "validation.alert.warning"),
            ("information", "validation.alert.information", "validation.alert.information"),
        ], (int)alert, showLabels: true, columns: 1);
        Title = new TextBox { Text = title, MaxLength = 32 }.Sized(TextBox.MinWidthProperty, m => m.Scaled(240));
        Message = new TextBox { Text = message, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MaxLength = 255 }.Sized(TextBox.MinWidthProperty, m => m.Scaled(240)).Sized(TextBox.HeightProperty, m => m.Scaled(96));
        ShowOnError = kit.Check("validation.showError", show);

        _cardTitle = new TextBlock { FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }.Sized(TextBlock.FontSizeProperty, m => m.FontSize)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        _cardText = new TextBlock { TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        _cardButtons = new DockPanel { LastChildFill = false };
        _card = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 8),
            BoxShadow = BoxShadows.Parse("0 4 12 0 #40000000"),
            Child = new StackPanel { Spacing = 8, Children = { _cardTitle, _cardText, _cardButtons } },
        }.Sized(Border.WidthProperty, m => m.Scaled(210))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        var layout = new TwoPaneDialogLayout()
        {
            Header = kit.Help("validation.error.explanation"),
            Preview = new StackPanel { Children = { kit.Caption("validation.preview"), _card } }.Sized(StackPanel.WidthProperty, m => m.Scaled(220)).Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
        };
        var section = layout.AddSection((string?)null);
        section.Add(null, ShowOnError, DialogRowKind.Indented);
        section.Add(kit["validation.alert"], Alert, alignTop: true);
        section.Add(kit["validation.errorTitle"], Title);
        section.Add(kit["validation.errorMessage"], Message, alignTop: true);
        Layout = layout;
        Content = layout;

        Alert.SelectionChanged += (_, _) => Refresh();
        Title.TextChanged += (_, _) => Refresh();
        Message.TextChanged += (_, _) => Refresh();
        ShowOnError.IsCheckedChanged += (_, _) => Refresh();
        Refresh();
    }

    public TwoPaneDialogLayout Layout { get; }

    public IconChoiceGroup Alert { get; }

    public TextBox Title { get; }

    public TextBox Message { get; }

    public CheckBox ShowOnError { get; }

    public ValidationAlert Chosen => (ValidationAlert)Math.Max(Alert.SelectedIndex, 0);

    public IReadOnlyList<string> CardButtons => [.. _cardButtons.Children.OfType<Border>().Select(button => (button.Child as TextBlock)?.Text ?? string.Empty)];

    public string CardTitle => _cardTitle.Text ?? string.Empty;

    public string CardText => _cardText.Text ?? string.Empty;

    private void Refresh()
    {
        var content = _contents.For(new DataValidation
        {
            Range = new Addressing.CellRange(default, default),
            Alert = Chosen,
            ErrorTitle = Title.Text,
            ErrorMessage = Message.Text,
        });
        _cardTitle.Text = content.Title;
        _cardText.Text = content.Message;

        _cardButtons.Children.Clear();
        foreach (var choice in content.Choices.Where(choice => choice.IsCancel))
            _cardButtons.Children.Add(CardButton(choice.Label, primary: false, Dock.Left));
        foreach (var choice in content.Choices.Where(choice => !choice.IsCancel).Reverse())
            _cardButtons.Children.Add(CardButton(choice.Label, choice.IsDefault, Dock.Right));

        _card.Opacity = ShowOnError.IsChecked == true ? 1 : 0.35;
        Alert.IsEnabled = Title.IsEnabled = Message.IsEnabled = ShowOnError.IsChecked == true;
    }

    private Border CardButton(string label, bool primary, Dock side)
    {
        var button = new Border
        {
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 2),
            Margin = side == Dock.Left ? default : new Thickness(4, 0, 0, 0),
            Child = primary
                ? new TextBlock { Text = label, Foreground = Brushes.White }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                : new TextBlock { Text = label }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary),
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Themed(Border.BackgroundProperty, primary ? "PulseAccent" : Palette.Keys.SurfaceSunken)
            .Themed(Border.BorderBrushProperty, primary ? "PulseAccent" : Palette.Keys.Border);
        DockPanel.SetDock(button, side);
        return button;
    }
}

public sealed class ValidationCellSketch : UserControl
{
    public ValidationCellSketch()
    {
        var line = new SolidColorBrush(Color.FromRgb(0xD1, 0xD5, 0xDB));
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("60,60,60"), RowDefinitions = new RowDefinitions("20,20") };
        for (var row = 0; row < 2; row++)
            for (var column = 0; column < 3; column++)
            {
                var selected = row == 1 && column == 1;
                var cell = new Border
                {
                    Background = Brushes.White,
                    BorderBrush = selected ? new SolidColorBrush(Color.FromRgb(0x16, 0xA3, 0x4A)) : line,
                    BorderThickness = selected ? new Thickness(2) : new Thickness(0, 0, 1, 1),
                };
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column);
                grid.Children.Add(cell);
            }

        Content = new Border { BorderBrush = line, BorderThickness = new Thickness(1, 1, 0, 0), Child = grid, HorizontalAlignment = HorizontalAlignment.Left };
    }
}
