using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using PulseOffice.Typography.Catalog;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Fonts;

public sealed class FontBrowserView : UserControl, IDialogContent, IDialogFooterOwner
{
    private const int MaximumRows = 3000;

    private readonly FontPickerServices _services;
    private readonly FontDescriptions _describe;
    private readonly PulseOffice.Foundation.Text.SearchFolding _folding = new();
    private readonly TextBox _search = new();
    private readonly ListBox _list = new();
    private readonly TextBlock _count = new();
    private readonly ComboBox _script = new();
    private readonly CheckBox _freeOnly = new();
    private readonly TextBox _sample = new();
    private readonly Slider _size = new();
    private readonly TextBlock _preview = new();
    private readonly TextBlock _previewNote = new();
    private readonly StackPanel _details = new();
    private readonly ProgressBar _progress = new();
    private readonly Button _download = new();
    private readonly Button _refresh = new();
    private readonly Button _cancelDownload = new();
    private readonly TextBlock _downloadStatus = new();
    private readonly List<ToggleButton> _origins = [];
    private readonly List<ToggleButton> _categories = [];
    private readonly FontScript?[] _scripts = [null, .. Enum.GetValues<FontScript>()];
    private readonly DialogFooter _footer;
    private IReadOnlyList<FontFamilyInfo> _families = [];
    private FontFamilyInfo? _selected;
    private CancellationTokenSource? _transfer;
    private readonly string _initial;

    public event EventHandler<object?>? Completed;

    public Control? Footer => _footer;

    public FontBrowserView(string initial, FontPickerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        _describe = services.Descriptions;
        _initial = initial ?? string.Empty;
        var texts = _describe.Texts;

        var layout = new Grid().SizedColumns("200,*,330");

        var filters = Filters();
        var list = ListColumn();
        var detail = DetailColumn();
        Grid.SetColumn(list, 1);
        Grid.SetColumn(detail, 2);
        layout.Children.Add(filters);
        layout.Children.Add(list);
        layout.Children.Add(detail);
        Content = layout;

        _footer = new DialogFooter()
            .WithCancel(texts["dialog.cancel"], Cancel)
            .WithAction(texts["font.browser.confirm"], () => _ = ConfirmAsync(), primary: true);

        AttachedToVisualTree += (_, _) => Loading = LoadAsync(refresh: false);
    }

    public Task Loading { get; private set; } = Task.CompletedTask;

    public int ShownCount => (_list.ItemsSource as IReadOnlyList<FontFamilyInfo>)?.Count ?? 0;

    private async Task LoadAsync(bool refresh)
    {
        try
        {
            if (refresh) await _services.Catalog.RefreshAsync().ConfigureAwait(true);
            _families = await _services.Catalog.ListAsync().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException or InvalidDataException)
        {
        }

        Fill();
    }

    private async Task ReachOnlineAsync()
    {
        if (!_refresh.IsEnabled) return;
        _refresh.IsEnabled = false;
        _count.Text = _describe.Texts["font.picker.loading"];
        try
        {
            await (Loading = LoadAsync(refresh: true)).ConfigureAwait(true);
        }
        finally
        {
            _refresh.IsEnabled = true;
        }
    }

    private Control Section(string title) => new TextBlock
    {
        Text = HeadingCase.Capitals(title),
        FontWeight = FontWeight.SemiBold,
        LetterSpacing = 0.6,
    }
        .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall - 1)
        .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, m.SpacingSmall / 2))
        .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

    private Control Filters()
    {
        var texts = _describe.Texts;
        var panel = new StackPanel { Spacing = 2 };

        panel.Children.Add(Section(texts["font.browser.source"]));
        var origins = new WrapPanel();
        AddChoice(origins, _origins, texts["font.source.all"], true);
        foreach (var origin in Enum.GetValues<FontOrigin>()) AddChoice(origins, _origins, _describe.Origin(origin), false, origin == FontOrigin.Online ? ReachOnlineAsync : null);
        panel.Children.Add(origins);

        panel.Children.Add(Section(texts["font.browser.category"]));
        var categories = new WrapPanel();
        AddChoice(categories, _categories, texts["font.category.all"], true);
        foreach (var category in Enum.GetValues<FontCategory>().Where(category => category != FontCategory.Unknown))
            AddChoice(categories, _categories, _describe.Category(category), false);
        panel.Children.Add(categories);

        panel.Children.Add(Section(texts["font.browser.script"]));
        _script.ItemsSource = _scripts.Select(script => script is { } value ? _describe.Script(value) : texts["font.script.all"]).ToList();
        _script.SelectedIndex = 0;
        Avalonia.Automation.AutomationProperties.SetName(_script, texts["font.browser.script"]);
        _script.HorizontalAlignment = HorizontalAlignment.Stretch;
        _script.Sized(ComboBox.FontSizeProperty, m => m.FontSize);
        _script.SelectionChanged += (_, _) => Fill();
        panel.Children.Add(_script);

        _freeOnly.Content = texts["font.browser.freeOnly"];
        _freeOnly.Sized(CheckBox.FontSizeProperty, m => m.FontSize);
        _freeOnly.Sized(CheckBox.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));
        _freeOnly.IsCheckedChanged += (_, _) => Fill();
        panel.Children.Add(_freeOnly);

        _refresh.Content = texts["font.browser.refresh"];
        _refresh.ContentTemplate = new Text.FittedTextTemplates().Wrapped;
        _refresh.Sized(Button.FontSizeProperty, m => m.FontSizeSmall);
        _refresh.Sized(Button.MarginProperty, m => new Thickness(0, m.SpacingMedium, 0, 0));
        _refresh.HorizontalAlignment = HorizontalAlignment.Stretch;
        _refresh.HorizontalContentAlignment = HorizontalAlignment.Center;
        _refresh.Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _refresh.Click += async (_, _) => await ReachOnlineAsync().ConfigureAwait(true);
        panel.Children.Add(_refresh);

        var surface = new Border
        {
            Child = new Dialogs.DialogScroller(panel),
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, 0, m.SpacingMedium, m.SpacingMedium))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft))
            .Sized(Border.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0));
        surface.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised);
        return surface;
    }

    private void AddChoice(Panel panel, List<ToggleButton> group, string label, bool selected, Func<Task>? chosen = null)
    {
        var chip = new ToggleButton
        {
            Content = label,
            IsChecked = selected,
            CornerRadius = new CornerRadius(999),
        }
            .Sized(ToggleButton.FontSizeProperty, m => m.FontSizeSmall + 1)
            .Sized(ToggleButton.MinHeightProperty, m => m.TargetHeight)
            .Sized(ToggleButton.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall - 1))
            .Sized(ToggleButton.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, m.SpacingSmall));
        chip.Click += (_, _) =>
        {
            foreach (var other in group) other.IsChecked = ReferenceEquals(other, chip);
            Fill();
            if (chosen is not null) _ = chosen();
        };
        group.Add(chip);
        panel.Children.Add(chip);
    }

    private Control ListColumn()
    {
        var texts = _describe.Texts;
        _search.PlaceholderText = texts["font.picker.search"];
        _search.Sized(TextBox.FontSizeProperty, m => m.FontSize);
        if (_services.Icons.Find("ui.search") is { } glass)
            _search.InnerLeftContent = new IconView(glass, m => m.IconSize * 0.8) { VerticalAlignment = VerticalAlignment.Center }.Sized(IconView.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
        _search.TextChanged += (_, _) => Fill();
        Avalonia.Automation.AutomationProperties.SetName(_search, texts["font.picker.search"]);
        Avalonia.Automation.AutomationProperties.SetName(_list, texts["font.browser.family"]);

        _count.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _count.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _list.ItemTemplate = new FuncDataTemplate<FontFamilyInfo>((family, _) => family is null ? new TextBlock() : Row(family));
        _list.SelectionMode = SelectionMode.Single;
        _list.Styles.Add(new Avalonia.Styling.Style(selector => selector.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Avalonia.Styling.Setter(ListBoxItem.MinHeightProperty, 0d),
            },
        });
        _list.ContainerPrepared += (_, args) => (args.Container as ListBoxItem)?
            .Sized(ListBoxItem.PaddingProperty, m => new Thickness(m.SpacingSmall, 3))
            .Sized(ListBoxItem.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _list.Background = Brushes.Transparent;
        _list.SelectionChanged += (_, _) => Select(_list.SelectedItem as FontFamilyInfo);
        _list.DoubleTapped += (_, _) => _ = ConfirmAsync();

        var frame = new RoundedFrame(_list, m => m.RadiusTight);
        frame.Themed(Border.BackgroundProperty, Palette.Keys.Surface);

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") }.Sized(Grid.RowSpacingProperty, m => m.SpacingSmall);
        Grid.SetRow(_count, 1);
        Grid.SetRow(frame, 2);
        grid.Children.Add(_search);
        grid.Children.Add(_count);
        grid.Children.Add(frame);
        return grid;
    }

    private Control Row(FontFamilyInfo family)
    {
        var name = new TextBlock
        {
            Text = family.Family,
            FontFamily = family.Origin == FontOrigin.Online ? FontFamily.Default : _services.Display.Resolve(family.Family),
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 6);

        var meta = new TextBlock
        {
            Text = $"{_describe.Category(family.Category)} · {_describe.Origin(family.Origin)}",
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var text = new StackPanel { Spacing = 0, Children = { name, meta } };
        var badge = new LicenseBadge(_describe.Freedom(family.License), _describe.FreedomKey(family.License), family.License.Name);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        }.Sized(Grid.MarginProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall / 2));
        Grid.SetColumn(badge, 1);
        ToolTip.SetTip(text, $"{family.Family}\n{meta.Text}");
        grid.Children.Add(text);
        grid.Children.Add(badge);
        return grid;
    }

    private Control DetailColumn()
    {
        var texts = _describe.Texts;

        _sample.Text = texts["font.browser.sampleText"];
        _sample.AcceptsReturn = true;
        _sample.TextWrapping = TextWrapping.Wrap;
        _sample.Sized(TextBox.FontSizeProperty, m => m.FontSize);
        _sample.MaxHeight = 64;
        _sample.TextChanged += (_, _) => _preview.Text = _sample.Text;

        _size.Minimum = 10;
        _size.Maximum = 72;
        _size.Value = 28;
        _size.ValueChanged += (_, _) => _preview.FontSize = _size.Value;
        Avalonia.Automation.AutomationProperties.SetName(_size, texts["font.browser.size"]);

        _preview.Text = _sample.Text;
        _preview.FontSize = _size.Value;
        _preview.Classes.Add("sample");
        _preview.TextWrapping = TextWrapping.Wrap;

        _previewNote.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _previewNote.TextWrapping = TextWrapping.Wrap;
        _previewNote.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var stage = new Border
        {
            ClipToBounds = true,
            Child = new ScrollViewer { Content = _preview, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden },
        }
            .Sized(Border.HeightProperty, m => 160 * m.DialogScale)
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft));
        stage.Themed(Border.BackgroundProperty, Palette.Keys.Surface);
        stage.Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        stage.BorderThickness = new Thickness(1);

        _progress.Minimum = 0;
        _progress.Maximum = 1;
        _progress.IsVisible = false;
        _download.Content = texts["font.browser.download"];
        _download.Classes.Add("dialogPrimary");
        _download.Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _download.Click += async (_, _) => await DownloadSelectedAsync().ConfigureAwait(true);
        _cancelDownload.Content = texts["font.browser.cancelDownload"];
        _cancelDownload.IsVisible = false;
        _cancelDownload.Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _cancelDownload.Click += (_, _) => _transfer?.Cancel();
        _downloadStatus.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _downloadStatus.TextWrapping = TextWrapping.Wrap;
        _downloadStatus.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var size = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        var sizeLabel = new TextBlock { Text = texts["font.browser.size"], VerticalAlignment = VerticalAlignment.Center }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Grid.SetColumn(_size, 1);
        size.Children.Add(sizeLabel);
        size.Children.Add(_size);

        var panel = new StackPanel
        {
            Children =
            {
                stage,
                _previewNote,
                _sample,
                size,
                _details,
            },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        var transfer = new StackPanel
        {
            Children =
            {
                new StackPanel { Orientation = Orientation.Horizontal, Children = { _download, _cancelDownload } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
                _progress,
                _downloadStatus,
            },
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall)
            .Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        DockPanel.SetDock(transfer, Dock.Bottom);
        return new DockPanel
        {
            Children = { transfer, new Dialogs.DialogScroller(panel) },
        }.Sized(DockPanel.MarginProperty, m => new Thickness(m.SpacingMedium, 0, 0, 0));
    }

    private void Fill()
    {
        var query = _folding.Query(_search.Text);
        var origin = Picked(_origins) is var index and > 0 ? (FontOrigin?)Enum.GetValues<FontOrigin>()[index - 1] : null;
        var categories = Enum.GetValues<FontCategory>().Where(category => category != FontCategory.Unknown).ToArray();
        var category = Picked(_categories) is var chosen and > 0 ? (FontCategory?)categories[chosen - 1] : null;
        var script = _script.SelectedIndex > 0 ? _scripts[_script.SelectedIndex] : null;
        var freeOnly = _freeOnly.IsChecked == true;

        var found = _families.Where(family =>
                family.Matches(query)
                && (origin is null || family.Origin == origin || (origin == FontOrigin.Document && family.InDocument))
                && (category is null || family.Category == category)
                && (script is null || family.Scripts.Contains(script.Value))
                && (!freeOnly || family.License.IsFree))
            .ToList();

        _list.ItemsSource = found.Take(MaximumRows).ToList();
        _count.Text = _describe.Texts.Format("font.browser.count", found.Count);

        var keep = _selected is not null ? found.FirstOrDefault(family => family.Family == _selected.Family) : null;
        keep ??= found.FirstOrDefault(family => string.Equals(family.Family, _initial, StringComparison.OrdinalIgnoreCase));
        if (keep is not null)
        {
            _list.SelectedItem = keep;
            _list.ScrollIntoView(keep);
        }
        else if (_selected is null && found.Count > 0)
        {
            _list.SelectedIndex = 0;
        }
    }

    private int Picked(List<ToggleButton> group) => group.FindIndex(choice => choice.IsChecked == true);

    private void Select(FontFamilyInfo? family)
    {
        if (family is null) return;
        _selected = family;
        var texts = _describe.Texts;

        var available = family.Origin != FontOrigin.Online;
        _preview.FontFamily = available ? _services.Display.Resolve(family.Family) : FontFamily.Default;
        _previewNote.Text = available ? string.Empty : texts["font.browser.previewNeedsDownload"];
        _download.IsVisible = !available;
        _downloadStatus.Text = string.Empty;

        _details.Children.Clear();
        _details.Children.Add(Detail(texts["font.browser.family"], new TextBlock { Text = family.Family, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap }));
        _details.Children.Add(Detail(texts["font.browser.styles"], Plain(_describe.Styles(family))));
        if (family.Scripts.Count > 0)
            _details.Children.Add(Detail(texts["font.browser.scripts"], Plain(string.Join(", ", family.Scripts.Select(_describe.Script)))));

        var license = new StackPanel { Spacing = 2 };
        license.Children.Add(new LicenseBadge(_describe.Freedom(family.License), _describe.FreedomKey(family.License)));
        license.Children.Add(Plain(family.License.Name));
        if (family.License.Url is { Length: > 0 } url) license.Children.Add(Plain(url, secondary: true));
        if (family.License.Text is { Length: > 0 } description) license.Children.Add(Plain(Shorten(description), secondary: true));
        _details.Children.Add(Detail(texts["font.browser.license"], license));

        _details.Children.Add(Detail(texts["font.browser.embedding"],
            new LicenseBadge(_describe.Embedding(family.Embedding), _describe.EmbeddingKey(family.Embedding))));
        _details.Children.Add(Detail(texts["font.browser.origin"], Plain($"{_describe.Origin(family.Origin)} · {family.SourceId}")));
        if (family.Designer is { Length: > 0 } designer) _details.Children.Add(Detail(texts["font.browser.designer"], Plain(designer)));
        if (family.Homepage is { Length: > 0 } homepage) _details.Children.Add(Detail(texts["font.browser.homepage"], Plain(homepage, secondary: true)));
    }

    private string Shorten(string text) => text.Length > 220 ? text[..220].TrimEnd() + "…" : text;

    private TextBlock Plain(string text, bool secondary = false)
    {
        var block = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSize);
        return secondary ? block.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary) : block;
    }

    private Control Detail(string label, Control value) => new StackPanel
    {
        Spacing = 2,
        Children =
        {
            new TextBlock { Text = label }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
            value,
        },
    }.Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingSmall / 2, 0, 0));

    private async Task<bool> DownloadSelectedAsync()
    {
        if (_selected is not { } family) return false;
        _transfer?.Cancel();
        _transfer = new CancellationTokenSource();
        var texts = _describe.Texts;

        _progress.IsVisible = true;
        _progress.Value = 0;
        _download.IsEnabled = false;
        _cancelDownload.IsVisible = true;
        _downloadStatus.Text = texts.Format("font.picker.downloading", family.Family, 0);

        try
        {
            var progress = new Progress<FontProgress>(step =>
            {
                _progress.Value = step.Fraction;
                _downloadStatus.Text = texts.Format("font.picker.downloading", family.Family, (int)Math.Round(step.Fraction * 100));
            });
            var result = await _services.Activation.ActivateAsync(family, progress, _transfer.Token).ConfigureAwait(true);
            if (!result.Succeeded)
            {
                _downloadStatus.Text = texts.Format("font.picker.failed", family.Family, (result.Diagnostics.FirstOrDefault() is { } diagnostic ? _services.Diagnostics.Describe(diagnostic) : string.Empty));
                return false;
            }

            _families = await _services.Catalog.ListAsync().ConfigureAwait(true);
            _selected = _families.FirstOrDefault(entry => entry.Family == family.Family) ?? family;
            Fill();
            Select(_selected);
            return true;
        }
        catch (OperationCanceledException)
        {
            _downloadStatus.Text = texts["font.browser.cancelled"];
            return false;
        }
        finally
        {
            _progress.IsVisible = false;
            _download.IsEnabled = true;
            _cancelDownload.IsVisible = false;
        }
    }

    private async Task ConfirmAsync()
    {
        if (_selected is not { } family) return;
        if (family.Origin != FontOrigin.System && family.Faces.Count > 0 && !_services.Runtime.Contains(family.Family)
            && !await DownloadSelectedAsync().ConfigureAwait(true))
            return;

        _services.Recent.Remember(family.Family);
        Completed?.Invoke(this, family.Family);
    }

    private void Cancel()
    {
        _transfer?.Cancel();
        Completed?.Invoke(this, null);
    }
}
