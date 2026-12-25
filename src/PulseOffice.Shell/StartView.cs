using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Shortcuts;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell;

public sealed class StartView : UserControl
{
    private const int RecentShown = 8;
    private const string PinnedIconKey = "shell.file.recent.pinCurrent";

    private readonly IRecentDocuments _recent;
    private readonly ITextCatalog _texts;
    private readonly IIconCatalog _icons;
    private readonly Grid _recentList = new();
    private readonly WcagColorContrast _contrast = new();
    private readonly IRecentAvailability _availability;
    private readonly Dictionary<string, Button> _entries = new(StringComparer.Ordinal);
    private CancellationTokenSource? _checking;
    private readonly HashSet<string> _marked = new(StringComparer.Ordinal);
    private readonly Avalonia.Threading.DispatcherTimer _recheck = new() { Interval = TimeSpan.FromSeconds(30) };
    private WindowBase? _host;
    private string? _focusedRecent;
    private Button? _openButton;

    public event EventHandler<string>? CommandRequested;

    public StartView(IRecentDocuments recent, ITextCatalog texts, IIconCatalog icons, IRecentAvailability? availability = null, IDocumentModuleOf? modules = null)
    {
        _modules = modules;
        _availability = availability ?? new FileRecentAvailability();
        _recent = recent ?? throw new ArgumentNullException(nameof(recent));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _icons = icons ?? throw new ArgumentNullException(nameof(icons));
        _recheck.Tick += OnRecheck;

        Rebuild();
    }

    private readonly IDocumentModuleOf? _modules;
    private readonly TextBlock _paletteGesture = new();
    private Border? _paletteChip;

    public void ShowPaletteGesture(string gesture)
    {
        _paletteGesture.Text = gesture;
        if (_paletteChip is not null) _paletteChip.IsVisible = gesture.Length > 0;
    }

    private ModuleIdentity IdentityOf(string path) =>
        _modules?.ModuleOf(path) is { } kind and not ModuleKind.Shell
            ? ModuleIdentity.For(kind)
            : ModuleIdentity.FromExtension(Path.GetExtension(path)) ?? ModuleIdentity.Sheets;

    private void OnRecheck(object? sender, EventArgs e) => _ = RecheckAvailabilityAsync();

    public Task RecheckAvailabilityAsync() =>
        _entries.Count == 0 ? Task.CompletedTask : MarkMissingAsync([.. _entries.Keys]);

    private void OnRecentChanged(object? sender, EventArgs e) => Avalonia.Threading.Dispatcher.UIThread.Post(FillRecent);

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _recent.Changed -= OnRecentChanged;
        _recent.Changed += OnRecentChanged;
        ActualThemeVariantChanged -= OnThemeChanged;
        ActualThemeVariantChanged += OnThemeChanged;
        if (_host is not null) _host.Activated -= OnRecheck;
        _host = TopLevel.GetTopLevel(this) as WindowBase;
        if (_host is not null) _host.Activated += OnRecheck;
        _recheck.Start();
        Rebuild();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _recent.Changed -= OnRecentChanged;
        ActualThemeVariantChanged -= OnThemeChanged;
        _recheck.Stop();
        if (_host is not null) _host.Activated -= OnRecheck;
        _host = null;
    }

    private void OnThemeChanged(object? sender, EventArgs e) => Rebuild();

    private void Rebuild()
    {
        Content = Build();
        FillRecent();
    }

    private bool Dark => ActualThemeVariant == Avalonia.Styling.ThemeVariant.Dark
        || ActualThemeVariant?.InheritVariant == Avalonia.Styling.ThemeVariant.Dark;

    private IBrush TileBackground(Color accent) => new SolidColorBrush(accent, Dark ? 0.24 : 0.12);

    private IBrush TileGlyph(Color accent) => new SolidColorBrush(_contrast.Readable(accent, [Surface()], ReadableAccentPalette.TextContrast));

    private Color Surface() =>
        this.FindResource(Palette.Keys.Surface) is ISolidColorBrush surface ? surface.Color : Palette.Colors(Dark)[Palette.Keys.Surface];

    private IBrush CreateFill(Color accent) => new SolidColorBrush(_contrast.Readable(accent, [Color.Parse(Palette.OnAccent)], ReadableAccentPalette.TextContrast));

    private Control Build()
    {
        var page = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(StackPanel.MaxWidthProperty, m => m.Scaled(820))
            .Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingLarge * 2, m.SpacingLarge * 2))
            .Sized(StackPanel.SpacingProperty, m => m.SpacingLarge * 1.4);

        page.Children.Add(Heading());
        page.Children.Add(SearchBox());
        page.Children.Add(Modules());
        page.Children.Add(Recent());

        var scroll = new ScrollViewer
        {
            Content = page,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
        };

        return new Panel { Children = { Backdrop(), scroll } };
    }

    private Control Backdrop()
    {
        var wash = new Border
        {
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(16, 37, 99, 235), 0),
                    new GradientStop(Color.FromArgb(0, 37, 99, 235), 0.55),
                },
            },
        };

        var glow = new Panel();

        for (var index = 0; index < ModuleIdentity.All.Count; index++)
        {
            var identity = ModuleIdentity.All[index];

            glow.Children.Add(new Avalonia.Controls.Shapes.Ellipse
            {
                Width = 520,
                Height = 520,
                Opacity = 0.04,
                Fill = new SolidColorBrush(Color.Parse(identity.AccentHex)),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness((index - 1) * 460, 0, 0, -340),
                IsHitTestVisible = false,
            });
        }

        return new Panel { Children = { wash, glow }, IsHitTestVisible = false };
    }

    private Control Heading()
    {
        var logo = new Border
        {
            CornerRadius = new CornerRadius(14),
            Background = new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.Parse("#3730A3"), 0),
                    new GradientStop(Color.Parse("#1E1B4B"), 1),
                },
            },
            Child = new Avalonia.Controls.Shapes.Path
            {
                Data = Geometry.Parse("M3 13 H8 L10.5 7 L14 19 L16.5 13 H21"),
                Stroke = new SolidColorBrush(Color.Parse("#C7D2FE")),
                StrokeThickness = 2.2,
                StrokeLineCap = PenLineCap.Round,
                StrokeJoin = PenLineJoin.Round,
                Width = 24,
                Height = 24,
                Stretch = Stretch.None,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            },
        }.Sized(Border.HeightProperty, m => m.Scaled(48)).Sized(Border.WidthProperty, m => m.Scaled(48));

        var lines = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };

        lines.Children.Add(new TextBlock
        {
            Text = _texts[GreetingKey(DateTime.Now.Hour)],
            FontWeight = FontWeight.SemiBold,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeDisplay - 4).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));

        lines.Children.Add(new TextBlock
        {
            Text = _texts["welcome.subtitle"],
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        return new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { logo, lines },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingMedium + 2);
    }

    private static double ActionHeight(DesignTokens.Metrics metrics) => metrics.ControlHeight + 2;

    private string GreetingKey(int hour) => hour switch
    {
        >= 5 and < 13 => "start.greeting.morning",
        >= 13 and < 18 => "start.greeting.afternoon",
        _ => "start.greeting.evening",
    };

    private Control SearchBox()
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);

        if (_icons.Find("shell.view.commandPalette") is { } search)
            row.Children.Add(new IconView(search, m => m.IconSize + 2)
            {
                VerticalAlignment = VerticalAlignment.Center,
            }.Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary));

        var prompt = new TextBlock
        {
            Text = _texts["start.search"],
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Grid.SetColumn(prompt, 1);
        row.Children.Add(prompt);

        if (_paletteChip is not null) _paletteChip.Child = null;
        _paletteChip = new Border
        {
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6, 2),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
            Child = _paletteGesture.HoldsCode().Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary),
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight)).Themed(Border.BorderBrushProperty, Palette.Keys.Border);
        Grid.SetColumn(_paletteChip, 2);
        row.Children.Add(_paletteChip);

        var button = new Button
        {
            Content = row,
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Cursor = new Cursor(StandardCursorType.Ibeam),
        }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingMedium + 2, m.SpacingMedium - 1));
        button.Classes.Add("startSearch");
        button.Themed(BackgroundProperty, Palette.Keys.Surface);
        button.Themed(BorderBrushProperty, Palette.Keys.Border);
        Avalonia.Automation.AutomationProperties.SetName(button, _texts["start.search"]);
        button.Click += (_, _) => CommandRequested?.Invoke(this, "shell.view.commandPalette");

        return button;
    }

    private Control Modules()
    {
        var cards = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium + 2);

        for (var index = 0; index < ModuleIdentity.All.Count; index++)
        {
            var card = ModuleCard(ModuleIdentity.All[index]);
            Grid.SetColumn(card, index);
            cards.Children.Add(card);
        }

        return cards;
    }

    private Control Recent()
    {
        var section = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall + 2);

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };

        var caption = new TextBlock
        {
            Text = _texts["start.recent"],
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);

        var open = _openButton = Quiet(_texts["start.open"], "shell.file.open", "shell.file.open");
        open.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(open, 1);

        header.Children.Add(caption);
        header.Children.Add(open);

        if (_recentList.Parent is Border previous) previous.Child = null;

        var list = new RoundedFrame(_recentList, _ => 12).Themed(Border.BackgroundProperty, Palette.Keys.Surface);

        section.Children.Add(header);
        section.Children.Add(list);

        return section;
    }

    private void FillRecent()
    {
        var keep = KeptFocus();
        _recentList.Children.Clear();
        _recentList.RowDefinitions.Clear();
        _entries.Clear();
        _marked.Clear();

        var items = _recent.Items.Take(RecentShown).ToList();

        if (items.Count == 0)
        {
            _recentList.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            _recentList.Children.Add(EmptyRecent());
            return;
        }

        for (var index = 0; index < items.Count; index++)
        {
            _recentList.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var entry = RecentEntry(items[index], index < items.Count - 1);
            Grid.SetRow(entry, index);
            _recentList.Children.Add(entry);
        }

        _ = MarkMissingAsync(items.Select(item => item.Path).ToList());
        RestoreFocus(keep);
    }

    private (string Path, int Index)? KeptFocus()
    {
        if (_focusedRecent is not { } path || !_entries.ContainsKey(path)) return null;
        var focused = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        if (focused is not null && !_recentList.IsKeyboardFocusWithin) return null;
        return (path, _entries.Keys.ToList().IndexOf(path));
    }

    private void RestoreFocus((string Path, int Index)? keep)
    {
        if (keep is not { } kept) return;
        var rows = _entries.Values.ToList();
        var target = _entries.TryGetValue(kept.Path, out var same) ? same
            : rows.Count > 0 ? rows[Math.Min(kept.Index, rows.Count - 1)]
            : _openButton;
        if (target is null) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => target.Focus(NavigationMethod.Tab), Avalonia.Threading.DispatcherPriority.Input);
    }

    private async Task MarkMissingAsync(IReadOnlyList<string> paths)
    {
        _checking?.Cancel();
        _checking?.Dispose();
        var checking = _checking = new CancellationTokenSource();
        IReadOnlySet<string> missing;
        try
        {
            missing = await _availability.MissingAsync(paths, checking.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (checking.IsCancellationRequested) return;
        if (_marked.Any(path => !missing.Contains(path)))
        {
            FillRecent();
            return;
        }

        foreach (var path in missing)
            if (!_marked.Contains(path) && _entries.TryGetValue(path, out var entry))
            {
                _marked.Add(path);
                MarkMissing(entry, path);
            }
    }

    private void MarkMissing(Button entry, string path)
    {
        entry.Classes.Add("startRecentMissing");
        entry.Opacity = 0.6;
        ToolTip.SetTip(entry, _texts.Format("start.missingRecentTip", path));
        if (entry.Content is Grid { Children: [.., StackPanel trailing] })
            trailing.Children.Insert(0, new TextBlock
            {
                Text = _texts["start.missingRecent"],
                Name = "startRecentMissing",
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));
    }

    private Control EmptyRecent()
    {
        var content = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall)
            .Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingLarge, m.SpacingLarge + 6));

        if (_icons.Find("shell.file.open") is { } folder)
            content.Children.Add(new IconView(folder, m => m.IconSize * 1.6)
            {
                HorizontalAlignment = HorizontalAlignment.Center,
            }.Themed(IconView.ForegroundProperty, Palette.Keys.TextDisabled));

        content.Children.Add(new TextBlock
        {
            Text = _texts["start.emptyTitle"],
            FontWeight = FontWeight.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));

        content.Children.Add(new TextBlock
        {
            Text = _texts["start.noRecent"],
            TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        return content;
    }

    private Control RecentEntry(RecentDocument document, bool divided)
    {
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
        }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium);

        var identity = IdentityOf(document.Path);
        var accent = Color.Parse(identity.AccentHex);

        if (_icons.Find($"module.{identity.Kind.ToString().ToLowerInvariant()}") is { } geometry)
            row.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = TileBackground(accent),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new IconView(geometry, m => m.IconSize)
                {
                    Foreground = TileGlyph(accent),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            }.Sized(Border.HeightProperty, m => m.Scaled(32)).Sized(Border.WidthProperty, m => m.Scaled(32)));

        var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };

        lines.Children.Add(new TextBlock
        {
            Text = document.Name,
            FontWeight = FontWeight.Medium,
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));

        var folder = new TextBlock
        {
            Text = _texts.Isolated(Folder(document)),
            TextTrimming = TextTrimming.LeadingCharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        ToolTip.SetTip(folder, _texts.Isolated(document.Path));
        lines.Children.Add(folder);

        Grid.SetColumn(lines, 1);
        row.Children.Add(lines);

        var opened = new TextBlock
        {
            Text = Since(document.LastOpened.LocalDateTime),
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        var trailing = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        if (document.Pinned && _icons.Find(PinnedIconKey) is { } pinGlyph)
        {
            var pinned = new IconView(pinGlyph, m => m.IconSize)
            {
                VerticalAlignment = VerticalAlignment.Center,
                Name = "startRecentPinned",
            }.Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary);
            ToolTip.SetTip(pinned, _texts["start.pinnedRecent"]);
            trailing.Children.Add(pinned);
        }
        trailing.Children.Add(opened);
        Grid.SetColumn(trailing, 2);
        row.Children.Add(trailing);

        var button = new Button
        {
            Content = row,
            Background = Brushes.Transparent,
            BorderThickness = default,
            CornerRadius = default,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Cursor = new Cursor(StandardCursorType.Hand),
        }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingMedium + 2, m.SpacingSmall + 2));
        button.Classes.Add("startRecent");
        _entries[document.Path] = button;
        button.GotFocus += (_, _) => _focusedRecent = document.Path;

        Avalonia.Automation.AutomationProperties.SetName(button,
            document.Pinned ? $"{document.Name} ({_texts["start.pinnedRecent"]})" : document.Name);
        button.Click += (_, _) => OpenRecent(document);
        button.ContextMenu = RecentMenu(document);

        if (!divided) return button;

        var divider = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false }
            .Themed(Border.BackgroundProperty, Palette.Keys.Border);
        return new Panel { Children = { button, divider } };
    }

    private ContextMenu RecentMenu(RecentDocument document)
    {
        var pin = new MenuItem { Header = _texts[document.Pinned ? "start.unpinRecent" : "start.pinRecent"] };
        pin.Click += (_, _) => _recent.SetPinned(document.Path, !document.Pinned);

        var remove = new MenuItem { Header = _texts["start.removeRecent"] };
        remove.Click += (_, _) => _recent.Forget(document.Path);

        return new ContextMenu { ItemsSource = new[] { pin, remove } };
    }

    private void OpenRecent(RecentDocument document)
    {
        var items = _recent.Items;
        for (var index = 0; index < items.Count; index++)
        {
            if (!string.Equals(items[index].Path, document.Path, StringComparison.Ordinal)) continue;

            CommandRequested?.Invoke(this, $"shell.file.recent.{index}");
            return;
        }
    }

    private string Since(DateTime opened)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var days = (DateTime.Today - opened.Date).Days;
        return days switch
        {
            0 => opened.ToString("t", culture),
            1 => _texts["start.yesterday"],
            > 1 and < 7 => culture.DateTimeFormat.GetDayName(opened.DayOfWeek),
            _ => opened.ToString("d", culture),
        };
    }

    private string Folder(RecentDocument document)
    {
        var folder = Path.GetDirectoryName(document.Path) ?? string.Empty;
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        var trimmedHome = home.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (trimmedHome.Length > 0 && folder.StartsWith(trimmedHome, StringComparison.OrdinalIgnoreCase)
            && (folder.Length == trimmedHome.Length || folder[trimmedHome.Length] == Path.DirectorySeparatorChar || folder[trimmedHome.Length] == Path.AltDirectorySeparatorChar))
            folder = "~" + folder[trimmedHome.Length..];

        return folder;
    }

    private Button Quiet(string label, string iconKey, string commandId)
    {
        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);

        if (_icons.Find(iconKey) is { } geometry)
            content.Children.Add(new IconView(geometry, m => m.IconSize)
            {
                VerticalAlignment = VerticalAlignment.Center,
            }.Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary));

        content.Children.Add(new TextBlock
        {
            Text = label,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        var button = new Button
        {
            Content = content,
            Background = Brushes.Transparent,
            BorderThickness = default,
            Cursor = new Cursor(StandardCursorType.Hand),
        }
            .Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall / 2))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));

        button.Classes.Add("startQuiet");
        Avalonia.Automation.AutomationProperties.SetName(button, label);
        button.Click += (_, _) => CommandRequested?.Invoke(this, commandId);

        return button;
    }

    private Control ModuleCard(ModuleIdentity identity)
    {
        var accentColor = Color.Parse(identity.AccentHex);
        var module = identity.Kind.ToString().ToLowerInvariant();

        var content = new StackPanel { Spacing = 2 };

        if (_icons.Find($"module.{module}") is { } geometry)
            content.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(13),
                Background = TileBackground(accentColor),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new IconView(geometry, m => m.IconSize * 1.5)
                {
                    Foreground = TileGlyph(accentColor),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            }.Sized(Border.HeightProperty, m => m.Scaled(48)).Sized(Border.WidthProperty, m => m.Scaled(48)).Sized(Border.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingMedium)));

        content.Children.Add(new TextBlock
        {
            Text = identity.BrandName,
            FontWeight = FontWeight.SemiBold,
            Foreground = TileGlyph(accentColor),
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeHeading + 1));

        content.Children.Add(new TextBlock
        {
            Text = _texts[$"start.tagline.{module}"],
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
        }
            .Sized(StackPanel.SpacingProperty, m => m.SpacingSmall)
            .Sized(StackPanel.MarginProperty, m => new Thickness(0, m.SpacingMedium + 2, 0, 0));

        var create = new Button
        {
            Content = new Border
            {
                Background = CreateFill(accentColor),
                CornerRadius = new CornerRadius(8),
                Child = new TextBlock { Text = _texts["start.create"], VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold, Foreground = new SolidColorBrush(Color.Parse(Palette.OnAccent)) }.Sized(TextBlock.FontSizeProperty, m => m.FontSize),
            }
                .Sized(Border.HeightProperty, ActionHeight)
                .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium + 4, 0)),
            Background = Brushes.Transparent,
            BorderThickness = default,
            Padding = default,
            CornerRadius = new CornerRadius(10),
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        create.Classes.Add("startCreate");
        Avalonia.Automation.AutomationProperties.SetName(create, $"{_texts["start.create"]} {identity.BrandName}");
        create.Click += (_, _) => CommandRequested?.Invoke(this, $"shell.file.new.{module}");

        var templates = new Button
        {
            Content = new TextBlock { Text = _texts["start.templatesShort"] }.Sized(TextBlock.FontSizeProperty, m => m.FontSize)
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Cursor = new Cursor(StandardCursorType.Hand),
        }.Sized(Button.HeightProperty, ActionHeight).Sized(Button.PaddingProperty, m => new Thickness(m.SpacingMedium, 0)).Themed(BorderBrushProperty, Palette.Keys.Border);
        Avalonia.Automation.AutomationProperties.SetName(templates, $"{_texts["start.templatesShort"]} {identity.BrandName}");
        templates.Click += (_, _) => CommandRequested?.Invoke(this, $"shell.file.templates.{module}");

        actions.Children.Add(create);
        actions.Children.Add(templates);
        content.Children.Add(actions);

        var card = new Border
        {
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1),
            Child = content,
            RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translateY(0px)"),
            Transitions =
            [
                new TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(140) },
                new BoxShadowsTransition { Property = Border.BoxShadowProperty, Duration = TimeSpan.FromMilliseconds(140) },
            ],
        }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingLarge))
            .Themed(Border.BackgroundProperty, Palette.Keys.Surface)
            .Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        card.PointerEntered += (_, _) =>
        {
            card.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translateY(-2px)");
            card.BoxShadow = BoxShadows.Parse($"0 10 24 0 {Shadow(accentColor)}");
        };
        card.PointerExited += (_, _) =>
        {
            card.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translateY(0px)");
            card.BoxShadow = default;
        };

        return card;
    }

    private string Shadow(Color accent) => $"#{0x22:X2}{accent.R:X2}{accent.G:X2}{accent.B:X2}";
}
