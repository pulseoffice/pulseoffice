using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Themes;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Galleries;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI.Design;

public sealed record MasterGalleryItem(SlideMaster Master, string Caption, string? Group = null);

public sealed record MasterGalleryAction(string Key, string Label, bool Primary = false);

public sealed record MasterGalleryRequest(
    IReadOnlyList<MasterGalleryItem> Items, int Selected, string Explanation, IReadOnlyList<MasterGalleryAction> Actions, SlideSize Size)
{
    public string? NamePrompt { get; init; }

    public Func<MasterGalleryItem, string>? SuggestedName { get; init; }
}

public sealed record MasterGalleryResult(int Index, string Action, string Name);

public sealed record MasterGalleryServices(IThemePreviews Previews, IGalleryNavigator Navigator, ITextCatalog Texts);

public sealed class MasterThumbnailPainter(IThemePreviews previews, IReadOnlyList<MasterGalleryItem> items, SlideSize size) : IThumbnailPainter<int>
{
    public Control Create(int item, Size area) => previews.Create(items[item].Master.Theme, items[item].Master, size, area.Width, area.Height);

    public void Repaint(Control thumbnail, int item)
    {
    }
}

public sealed class MasterGalleryView : UserControl, PulseOffice.UI.Controls.Panels.ILivePreviewContent, IDialogFooterOwner, IDialogSizeHint
{
    private const double TileWidth = 156;

    private readonly MasterGalleryRequest _request;
    private readonly ThumbnailGallery<int> _gallery;
    private readonly TextBox? _name;
    private string? _suggested;

    private readonly string _primary;

    public MasterGalleryView(MasterGalleryRequest request, MasterGalleryServices services, bool inPanel = false)
    {
        _request = request ?? throw new ArgumentNullException(nameof(request));
        ArgumentNullException.ThrowIfNull(services);
        var thumbnailWidth = TileWidth - 10;
        var ratio = request.Size.Width.Value > 0 ? (double)request.Size.Height.Value / request.Size.Width.Value : 9.0 / 16.0;
        _gallery = new ThumbnailGallery<int>(
            [.. request.Items.Select((item, index) => new ThumbnailGalleryItem<int>(index, item.Caption, item.Group))],
            new MasterThumbnailPainter(services.Previews, request.Items, request.Size),
            services.Navigator,
            new ThumbnailGalleryOptions
            {
                TileWidth = TileWidth,
                ThumbnailWidth = thumbnailWidth,
                ThumbnailHeight = Math.Round(thumbnailWidth * ratio),
                FrameRadius = m => m.RadiusTight,
                Columns = inPanel ? 1 : 4,
                Scrolls = true,
                MaxViewportHeight = 440,
                AccessibleName = request.Explanation,
            });
        _gallery.Select(Math.Clamp(request.Selected, 0, Math.Max(0, request.Items.Count - 1)));
        _gallery.SelectionChanged += (_, index) =>
        {
            Suggest(index);
            PreviewChanged?.Invoke(this, EventArgs.Empty);
        };
        var primary = request.Actions.FirstOrDefault(action => action.Primary) ?? request.Actions[^1];
        _primary = primary.Key;
        _gallery.Invoked += (_, _) => Complete(primary.Key);

        var content = new StackPanel
        {
            Children =
            {
                new TextBlock { Text = request.Explanation, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 2).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
                _gallery,
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);

        if (request.NamePrompt is { } prompt)
        {
            _name = inPanel
                ? new TextBox { HorizontalAlignment = HorizontalAlignment.Stretch }
                : new TextBox { HorizontalAlignment = HorizontalAlignment.Left }.Sized(TextBox.WidthProperty, m => m.Scaled(280));
            AutomationProperties.SetName(_name, prompt);
            var row = new StackPanel
            {
                Orientation = inPanel ? Orientation.Vertical : Orientation.Horizontal,
                Children = { new TextBlock { Text = prompt, VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary), _name },
            }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium);
            content.Children.Add(row);
            Suggest(_gallery.SelectedIndex);
        }

        Content = content;
        var footer = new DialogFooter().WithCancel(services.Texts["prompt.cancel"], () => Completed?.Invoke(this, null));
        foreach (var action in request.Actions)
            footer.WithAction(action.Label, () => Complete(action.Key), primary: action.Primary);
        Footer = footer;
    }

    public event EventHandler<object?>? Completed;

    public event EventHandler? PreviewChanged;

    public object? PreviewResult() =>
        _gallery.SelectedIndex < 0 ? null : new MasterGalleryResult(_gallery.SelectedIndex, _primary, (_name?.Text ?? string.Empty).Trim());

    public Control? Footer { get; }

    public double? PreferredWidth => 4 * (TileWidth + 8) + 60;

    public ThumbnailGallery<int> Gallery => _gallery;

    public TextBox? NameBox => _name;

    public void Complete(string action)
    {
        if (_gallery.SelectedIndex < 0) return;
        Completed?.Invoke(this, new MasterGalleryResult(_gallery.SelectedIndex, action, (_name?.Text ?? string.Empty).Trim()));
    }

    private void Suggest(int index)
    {
        if (_name is null || index < 0 || _request.SuggestedName is not { } suggest) return;
        var name = suggest(_request.Items[index]);
        if (string.IsNullOrWhiteSpace(_name.Text) || _name.Text == _suggested) _name.Text = name;
        _suggested = name;
    }
}
