using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Typography.Catalog;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Fonts;

public sealed record FontPickerServices(
    IFontCatalog Catalog,
    IRecentFonts Recent,
    IRuntimeFonts Runtime,
    IFontActivation Activation,
    IDialogService Dialogs,
    FontDescriptions Descriptions,
    IIconCatalog Icons,
    IDiagnosticTexts Diagnostics,
    IDisplayFonts Display,
    IFlyoutDismissal Dismissal);

public interface IFontPickerFactory
{
    FontPicker Create(string initial);
}

public sealed class FontPickerFactory(FontPickerServices services) : IFontPickerFactory
{
    public FontPicker Create(string initial) => new(initial, services);
}

public sealed class FontPicker : UserControl
{
    static FontPicker() => Avalonia.Automation.AutomationProperties.ControlTypeOverrideProperty.OverrideDefaultValue<FontPicker>(null);

    private const int MaximumOnlineRows = 200;

    private readonly SearchFolding _folding = new();
    private readonly FontPickerServices _services;
    private readonly TextBlock _name = new();
    private readonly Button _face;
    private readonly TextBox _search = new();
    private readonly ListBox _list = new();
    private readonly TextBlock _status = new();
    private readonly Flyout _flyout;
    private IReadOnlyList<FontFamilyInfo> _families = [];
    private Task _loading = Task.CompletedTask;
    private bool _listing;
    private CancellationTokenSource? _activation;

    public event EventHandler<string>? FamilyChanged;

    public event EventHandler? ShownChanged;

    public event EventHandler? OpenChanged;

    public string Shown => _name.Text ?? string.Empty;

    public string Title => _services.Descriptions.Texts["font.picker.tip"];

    public bool IsOpen => _flyout.IsOpen;

    public void Open()
    {
        if (!_flyout.IsOpen) _services.Dismissal.Toggle(_flyout, _face);
    }

    public void Close() => _flyout.Hide();

    protected override Avalonia.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => new FontPickerAutomationPeer(this);

    public string Family { get; private set; }

    public FontPicker(string initial, FontPickerServices services)
    {
        ArgumentNullException.ThrowIfNull(services);
        _services = services;
        Family = initial ?? string.Empty;

        _name.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1);
        _name.VerticalAlignment = VerticalAlignment.Center;
        _name.TextTrimming = TextTrimming.CharacterEllipsis;

        var faceLayout = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        faceLayout.Children.Add(_name);
        if (services.Icons.Find("ui.chevronDown") is { } chevron)
        {
            var icon = new IconView(chevron, m => m.IconSize * 0.75) { VerticalAlignment = VerticalAlignment.Center }.Sized(IconView.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
            Grid.SetColumn(icon, 1);
            faceLayout.Children.Add(icon);
        }

        _face = new Button
        {
            Classes = { "fieldFace" },
            Content = faceLayout,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        }
            .Sized(Button.MinHeightProperty, m => m.ControlHeight)
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall / 2))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        ToolTip.SetTip(_face, services.Descriptions.Texts["font.picker.tip"]);
        Avalonia.Automation.AutomationProperties.SetName(_face, services.Descriptions.Texts["font.picker.tip"]);

        _flyout = new Flyout
        {
            Placement = PlacementMode.BottomEdgeAlignedLeft,
            FlyoutPresenterClasses = { "plain" },
            Content = BuildPopup(),
        };
        services.Dismissal.PassThrough(_flyout);
        _flyout.Opened += (_, _) =>
        {
            OpenChanged?.Invoke(this, EventArgs.Empty);
            _loading = LoadAsync();
            _search.Text = string.Empty;
            Dispatcher.UIThread.Post(() => _search.Focus(), DispatcherPriority.Input);
        };

        _flyout.Closed += (_, _) =>
        {
            OpenChanged?.Invoke(this, EventArgs.Empty);
            _ = ChooseTypedAsync();
        };
        _face.Click += (_, _) => services.Dismissal.Toggle(_flyout, _face);
        Content = _face;
        ShowFamily();
    }

    private Control BuildPopup()
    {
        var texts = _services.Descriptions.Texts;

        _search.PlaceholderText = texts["font.picker.search"];
        _search.Sized(TextBox.FontSizeProperty, m => m.FontSize);
        if (_services.Icons.Find("ui.search") is { } glass)
            _search.InnerLeftContent = new IconView(glass, m => m.IconSize * 0.8) { VerticalAlignment = VerticalAlignment.Center }.Sized(IconView.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
        _search.TextChanged += (_, _) => Fill();
        _search.KeyDown += OnSearchKey;

        _list.ItemTemplate = new FuncDataTemplate<PickerRow>((row, _) => row is null ? new TextBlock() : RowView(row));
        _list.SelectionMode = SelectionMode.Single;
        _list.Styles.Add(new Avalonia.Styling.Style(selector => selector.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Avalonia.Styling.Setter(ListBoxItem.MinHeightProperty, 0d),
            },
        });
        _list.ContainerPrepared += (_, args) => (args.Container as ListBoxItem)?
            .Sized(ListBoxItem.PaddingProperty, m => new Thickness(m.SpacingSmall, 1))
            .Sized(ListBoxItem.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _list.Background = Brushes.Transparent;
        _list.Sized(ListBox.HeightProperty, m => 300 * m.DialogScale);
        _list.AddHandler(PointerReleasedEvent, (_, args) =>
        {
            if (args.Source is Visual visual && visual.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not null) Commit();
        }, Avalonia.Interactivity.RoutingStrategies.Bubble, handledEventsToo: true);
        _list.KeyDown += (_, args) =>
        {
            if (args.Key != Key.Enter) return;
            Commit();
            args.Handled = true;
        };

        _status.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _status.TextWrapping = TextWrapping.Wrap;
        _status.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var browse = new Button
        {
            Content = texts["font.picker.browse"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        }
            .Sized(Button.FontSizeProperty, m => m.FontSize)
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        browse.Click += async (_, _) => await BrowseAsync().ConfigureAwait(true);

        var surface = new Border
        {
            Margin = new Thickness(0, 0, 18, 18),
            BorderThickness = new Thickness(1),
            BoxShadow = BoxShadows.Parse("0 10 28 -6 #40101828"),
            Child = new StackPanel
            {
                Children = { _search, _list, _status, browse },
            }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall),
        }.Sized(Border.WidthProperty, m => m.Scaled(320))
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft));
        surface.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceOverlay);
        surface.Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        return surface;
    }

    private void OnSearchKey(object? sender, KeyEventArgs args)
    {
        switch (args.Key)
        {
            case Key.Down:
                _list.SelectedIndex = FirstSelectable(0, 1);
                _list.Focus();
                args.Handled = true;
                break;
            case Key.Enter:
                _ = EnterAsync((_search.Text ?? string.Empty).Trim());
                args.Handled = true;
                break;
            case Key.Tab:
                var query = (_search.Text ?? string.Empty).Trim();
                if (query.Length > 0) _ = EnterAsync(query);
                else _flyout.Hide();
                args.Handled = true;
                break;
        }
    }

    private async Task EnterAsync(string query)
    {
        await _loading.ConfigureAwait(true);
        var exact = _families.FirstOrDefault(family => string.Equals(family.Family, query, StringComparison.OrdinalIgnoreCase));
        var first = Rows(query).FirstOrDefault(row => row.Font is not null)?.Font;
        if (exact is not null) await ChooseAsync(exact).ConfigureAwait(true);
        else if (first is not null) await ChooseAsync(first).ConfigureAwait(true);
        else if (query.Length > 0) _status.Text = _services.Descriptions.Texts.Format("font.picker.noMatch", query);
    }

    private async Task ChooseTypedAsync()
    {
        var query = (_search.Text ?? string.Empty).Trim();
        if (query.Length == 0 || string.Equals(query, Family, StringComparison.OrdinalIgnoreCase)) return;
        await _loading.ConfigureAwait(true);
        if (_families.FirstOrDefault(family => string.Equals(family.Family, query, StringComparison.OrdinalIgnoreCase)) is { } exact
            && !string.Equals(exact.Family, Family, StringComparison.OrdinalIgnoreCase))
            await ChooseAsync(exact).ConfigureAwait(true);
    }

    private int FirstSelectable(int start, int step)
    {
        var rows = _list.ItemsSource as IReadOnlyList<PickerRow> ?? [];
        for (var index = start; index >= 0 && index < rows.Count; index += step)
            if (rows[index].Font is not null) return index;
        return -1;
    }

    private async Task LoadAsync()
    {
        _listing = true;
        try
        {
            _families = await _services.Catalog.ListAsync().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or HttpRequestException or OperationCanceledException or InvalidDataException)
        {
        }

        _listing = false;
        Fill();
    }

    private void Fill()
    {
        var rows = Rows((_search.Text ?? string.Empty).Trim()).ToList();
        _list.ItemsSource = rows;
        _status.Text = rows.Any(row => row.Font is not null) ? string.Empty
            : _services.Descriptions.Texts[_listing ? "font.picker.loading" : "font.picker.none"];
    }

    private IEnumerable<PickerRow> Rows(string query)
    {
        var texts = _services.Descriptions.Texts;
        var byName = _families.ToDictionary(family => family.Family, StringComparer.OrdinalIgnoreCase);

        if (query.Length == 0)
        {
            var recent = _services.Recent.All.Select(name => byName.GetValueOrDefault(name)).OfType<FontFamilyInfo>().ToList();
            if (recent.Count > 0)
            {
                yield return PickerRow.Header(texts["font.picker.recent"]);
                foreach (var family in recent) yield return PickerRow.Of(family);
            }

            var inDocument = _families.Where(family => family.InDocument).ToList();
            if (inDocument.Count > 0)
            {
                yield return PickerRow.Header(texts["font.picker.document"]);
                foreach (var family in inDocument) yield return PickerRow.Of(family);
            }

            yield return PickerRow.Header(texts["font.picker.all"]);
            foreach (var family in _families.Where(family => family.Origin is FontOrigin.System or FontOrigin.Downloaded or FontOrigin.Document))
                yield return PickerRow.Of(family);
            yield break;
        }

        var wanted = _folding.Query(query);
        var local = _families.Where(family => family.Origin != FontOrigin.Online && family.Matches(wanted)).ToList();
        foreach (var family in local) yield return PickerRow.Of(family);

        var online = _families.Where(family => family.Origin == FontOrigin.Online && family.Matches(wanted)).Take(MaximumOnlineRows).ToList();
        if (online.Count > 0)
        {
            yield return PickerRow.Header(texts["font.picker.online"]);
            foreach (var family in online) yield return PickerRow.Of(family);
        }
    }

    private Control RowView(PickerRow row)
    {
        if (row.Font is not { } family)
        {
            return new TextBlock
            {
                Text = HeadingCase.Capitals(row.Title),
                FontWeight = FontWeight.SemiBold,
                IsHitTestVisible = false,
            }.Spaced()
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall - 1)
                .Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        }

        var layout = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.MinHeightProperty, m => m.RowHeight + 6);
        layout.Children.Add(new TextBlock
        {
            Text = family.Family,
            FontFamily = family.Origin == FontOrigin.Online ? FontFamily.Default : _services.Display.Resolve(family.Family),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 3));

        if (family.Origin == FontOrigin.Online && _services.Icons.Find("ui.cloud") is { } cloud)
        {
            var icon = new IconView(cloud, m => m.IconSize * 0.8) { VerticalAlignment = VerticalAlignment.Center };
            ToolTip.SetTip(icon, _services.Descriptions.Texts["font.picker.downloadTip"]);
            Grid.SetColumn(icon, 1);
            layout.Children.Add(icon);
        }
        else if (!family.License.IsFree && family.License.Freedom == PulseOffice.Typography.Licensing.LicenseFreedom.Restricted)
        {
            var dot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), VerticalAlignment = VerticalAlignment.Center };
            dot.Themed(Border.BackgroundProperty, Palette.Keys.Warning);
            ToolTip.SetTip(dot, _services.Descriptions.Freedom(family.License));
            Grid.SetColumn(dot, 1);
            layout.Children.Add(dot);
        }

        return layout;
    }

    private void Commit()
    {
        if (_list.SelectedItem is PickerRow { Font: { } family }) _ = ChooseAsync(family);
    }

    private async Task ChooseAsync(FontFamilyInfo family)
    {
        _activation?.Cancel();
        var activation = new CancellationTokenSource();
        _activation = activation;
        var texts = _services.Descriptions.Texts;

        if (family.Origin == FontOrigin.Online || family.Origin == FontOrigin.Downloaded || family.Origin == FontOrigin.Document)
        {
            var progress = new Progress<FontProgress>(step =>
            {
                if (!activation.IsCancellationRequested)
                    _status.Text = texts.Format("font.picker.downloading", family.Family, (int)Math.Round(step.Fraction * 100));
            });
            OperationResult<bool> result;
            try
            {
                result = await _services.Activation.ActivateAsync(family, progress, activation.Token).ConfigureAwait(true);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (activation.IsCancellationRequested) return;
            if (!result.Succeeded)
            {
                _status.Text = texts.Format("font.picker.failed", family.Family, (result.Diagnostics.FirstOrDefault() is { } diagnostic ? _services.Diagnostics.Describe(diagnostic) : string.Empty));
                return;
            }
        }

        _search.Text = string.Empty;
        _flyout.Hide();
        Apply(family.Family);
    }

    private async Task BrowseAsync()
    {
        _flyout.Hide();
        var view = new FontBrowserView(Family, _services);
        var chosen = await _services.Dialogs.ShowAsync<string>(view, new DialogOptions
        {
            TitleKey = "font.browser.title",
            PreferredWidth = 1040,
            PreferredHeight = 680,
        }).ConfigureAwait(true);

        if (!string.IsNullOrWhiteSpace(chosen)) Apply(chosen);
    }

    private void Apply(string family)
    {
        Family = family;
        _services.Recent.Remember(family);
        ShowFamily();
        FamilyChanged?.Invoke(this, family);
    }

    public void Show(string family)
    {
        Family = family ?? string.Empty;
        ShowFamily();
    }

    public string? Inherited
    {
        get;
        set
        {
            field = value;
            ShowFamily();
        }
    }

    private void ShowFamily()
    {
        var shown = Family.Length > 0 ? Family : Inherited ?? string.Empty;
        _name.Text = shown.Length == 0 ? _services.Descriptions.Texts["font.picker.default"] : shown;
        _name.FontFamily = _services.Display.Resolve(shown);
        ShownChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed record PickerRow(string Title, FontFamilyInfo? Font)
    {
        public static PickerRow Header(string title) => new(title, null);

        public static PickerRow Of(FontFamilyInfo family) => new(family.Family, family);
    }
}
