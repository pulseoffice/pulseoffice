using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Lists;

public enum ListState { Hidden, Empty, Loading, Error }

public sealed class ListStateView : UserControl
{
    private readonly IIconCatalog? _icons;
    private readonly ContentControl _glyph = new() { HorizontalAlignment = HorizontalAlignment.Center };
    private readonly ProgressBar _progress = new ProgressBar { IsIndeterminate = true, HorizontalAlignment = HorizontalAlignment.Center }.Sized(ProgressBar.WidthProperty, m => m.Scaled(160));
    private readonly TextBlock _title = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, FontWeight = FontWeight.SemiBold };
    private readonly TextBlock _line = new() { TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center };
    private readonly Button _action;
    private Action? _run;

    public ListStateView(IIconCatalog? icons)
    {
        _icons = icons;
        _title.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1);
        _line.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        _line.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _action = new Button
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            FontWeight = FontWeight.SemiBold,
        }
            .Sized(Button.FontSizeProperty, m => m.FontSize)
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingLarge, m.SpacingSmall))
            .Sized(Button.MinHeightProperty, m => m.ControlHeight)
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _action.Classes.Add("dialogPrimary");
        _action.Click += (_, _) => _run?.Invoke();

        Content = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _glyph, _progress, _title, _line, _action },
        }.Sized(StackPanel.MaxWidthProperty, m => m.Scaled(340))
            .Sized(StackPanel.SpacingProperty, m => m.SpacingMedium)
            .Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingLarge));

        Show(ListState.Hidden, null, string.Empty, string.Empty, null, null);
    }

    public ListState State { get; private set; }

    public string Message => _line.Text ?? string.Empty;

    public Button Action => _action;

    public void ShowEmpty(string icon, string title, string line, string? actionLabel = null, Action? run = null) =>
        Show(ListState.Empty, icon, title, line, actionLabel, run);

    public void ShowLoading(string line) => Show(ListState.Loading, null, string.Empty, line, null, null);

    public void ShowError(string title, string line, string retryLabel, Action retry) =>
        Show(ListState.Error, "ui.notice.error", title, line, retryLabel, retry);

    public void Hide() => Show(ListState.Hidden, null, string.Empty, string.Empty, null, null);

    private void Show(ListState state, string? icon, string title, string line, string? actionLabel, Action? run)
    {
        State = state;
        IsVisible = state != ListState.Hidden;

        _glyph.Content = icon is not null && _icons?.Find(icon) is { } geometry
            ? new IconView(geometry, m => m.IconSize * 2.5).Themed(IconView.ForegroundProperty, state == ListState.Error ? Palette.Keys.Danger : Palette.Keys.TextSecondary)
            : null;
        _glyph.IsVisible = _glyph.Content is not null;
        _progress.IsVisible = state == ListState.Loading;
        _title.Text = title;
        _title.IsVisible = title.Length > 0;
        _line.Text = line;
        _line.IsVisible = line.Length > 0;
        _run = run;
        _action.Content = actionLabel;
        _action.IsVisible = actionLabel is not null && run is not null;

        AutomationProperties.SetName(this, title.Length > 0 ? $"{title}. {line}" : line);
        AutomationProperties.SetLiveSetting(this, AutomationLiveSetting.Polite);
    }
}
