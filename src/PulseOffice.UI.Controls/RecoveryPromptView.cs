using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class RecoveryPromptView : UserControl, IDialogContent, IDialogFooterOwner
{
    public sealed record Entry(string Id, string Title, DateTimeOffset SavedAt, string? OriginalPath);

    public sealed record Selection(IReadOnlySet<string> Restore);

    private readonly Dictionary<string, CheckBox> _choices = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, CheckBox> Choices => _choices;

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    public RecoveryPromptView(
        IReadOnlyList<Entry> entries, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(texts);

        var layout = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);

        layout.Children.Add(new TextBlock
        {
            Text = texts["recovery.explanation"],
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        foreach (var entry in entries)
        {
            var row = new StackPanel { Spacing = 2 };

            var choice = new CheckBox
            {
                IsChecked = true,
                Content = new TextBlock
                {
                    Text = entry.Title,
                    FontWeight = FontWeight.SemiBold,
                }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary),
            };
            Avalonia.Automation.AutomationProperties.SetName(choice, entry.Title);
            _choices[entry.Id] = choice;
            row.Children.Add(choice);

            row.Children.Add(new TextBlock
            {
                Text = entry.OriginalPath is { } path
                    ? texts.Format("recovery.item.from", entry.SavedAt.ToLocalTime().ToString("g"), path)
                    : texts.Format("recovery.item.unsaved", entry.SavedAt.ToLocalTime().ToString("g")),
                TextWrapping = TextWrapping.Wrap,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

            layout.Children.Add(new Border
            {
                Child = row,
            }
                .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
                .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
                .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken));
        }

        layout.Children.Add(new TextBlock
        {
            Text = texts["recovery.selectHint"],
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        Content = new ScrollViewer { Content = layout, MaxHeight = 420 };

        Footer = new DialogFooter()
            .WithCancel(texts["recovery.later"], () => Completed?.Invoke(this, null))
            .WithAction(texts["recovery.discard"], () => Completed?.Invoke(this, false))
            .WithAction(texts["recovery.restore"], () => Completed?.Invoke(this, Selected()), primary: true);
    }

    public Selection Selected() =>
        new(_choices.Where(pair => pair.Value.IsChecked == true).Select(pair => pair.Key).ToHashSet(StringComparer.Ordinal));
}
