using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Reactive;
using Avalonia.Threading;
using Avalonia.VisualTree;
using PulseOffice.UI.Controls.Services;
using PulseOffice.Localization;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class DialogHost : ContentControl, IDialogService, PulseOffice.UI.Controls.Services.IOpenDialogCount, PulseOffice.UI.Controls.References.IDialogCollapse
{
    private readonly List<DialogEntry> _dialogs = [];
    private Border? _backdrop;
    private ContentPresenter? _dialogPresenter;
    private Panel? _layer;
    private IDisposable? _sizeSubscription;
    private IDisposable? _placementSubscription;
    private IDisposable? _growthSubscription;
    private bool _pinned;
    private Func<IDialogResultAdmission?>? _admission;

    public DialogHost()
    {
        BuildTemplate();

        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, (_, _) => _releaseWithoutPress = false, RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnPreviewPointerReleased, RoutingStrategies.Tunnel);
    }

    private bool _releaseWithoutPress;

    private void OnPreviewPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_releaseWithoutPress) return;
        _releaseWithoutPress = false;
        e.Handled = true;
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None && RunsDefaultFromChoice(e.Source))
        {
            e.Handled = true;
            return;
        }
        if (_dialogs.Count > 0 && _collapsed is null && TurnsPage(e))
        {
            e.Handled = true;
            return;
        }
        if (e.Key != Key.Escape || _dialogs.Count == 0 || _collapsed is not null) return;
        if (HasOpenDropDown(e.Source) || ContentKeepsEscape(e.Source)) return;

        if (_dialogs[^1].Options.CanCancelWithEscape) Close(null);
        e.Handled = true;
    }

    private bool TurnsPage(KeyEventArgs e)
    {
        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Alt) || e.Source is not Visual source) return false;
        var step = e.Key switch
        {
            Key.Tab => e.KeyModifiers.HasFlag(KeyModifiers.Shift) ? -1 : 1,
            Key.PageDown when !e.KeyModifiers.HasFlag(KeyModifiers.Shift) => 1,
            Key.PageUp when !e.KeyModifiers.HasFlag(KeyModifiers.Shift) => -1,
            _ => 0,
        };
        if (step == 0) return false;
        var strip = source.GetSelfAndVisualAncestors().TakeWhile(ancestor => !ReferenceEquals(ancestor, this))
            .Select(ancestor => ancestor.GetVisualDescendants().OfType<PulseOffice.UI.Controls.Tabs.PageTabStrip>()
                .FirstOrDefault(candidate => candidate.IsEffectivelyVisible && candidate.Titles.Count > 1))
            .FirstOrDefault(found => found is not null);
        if (strip is null) return false;
        strip.Select((strip.Selected + step + strip.Titles.Count) % strip.Titles.Count);
        strip.Focus(NavigationMethod.Tab);
        return true;
    }

    private bool RunsDefaultFromChoice(object? source)
    {
        if (source is not (ToggleButton or ComboBox { IsDropDownOpen: false }) || _dialogs.Count == 0 || _collapsed is not null) return false;
        if (_dialogs[^1].Frame is not { } frame) return false;
        if (Reachable(frame).OfType<Button>().FirstOrDefault(button => button.IsDefault) is not { } primary) return false;
        primary.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        return true;
    }

    public bool IsDialogOpen => _dialogs.Count > 0;

    public event EventHandler? DialogsChanged;

    public int OpenDialogCount => _dialogs.Count;

    private TopLevel? _topLevel;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _topLevel = TopLevel.GetTopLevel(this);
        _topLevel?.AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        _topLevel?.AddHandler(GotFocusEvent, OnWindowGotFocus, RoutingStrategies.Bubble);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _topLevel?.RemoveHandler(KeyDownEvent, OnWindowKeyDown);
        _topLevel?.RemoveHandler(GotFocusEvent, OnWindowGotFocus);
        _topLevel = null;
        base.OnDetachedFromVisualTree(e);
    }

    private bool InsideDialog(object? source)
    {
        if (_dialogs.Count == 0 || _dialogs[^1].Shell is not { } shell || source is not Visual visual) return false;
        if (ReferenceEquals(visual, shell) || shell.IsVisualAncestorOf(visual)) return true;
        if (visual is Avalonia.LogicalTree.ILogical logical && Avalonia.LogicalTree.LogicalExtensions.GetLogicalAncestors(logical).Contains(shell)) return true;
        return TopLevel.GetTopLevel(visual) is { } owner && !ReferenceEquals(owner, _topLevel);
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (_dialogs.Count == 0 || _collapsed is not null || InsideDialog(e.Source)) return;
        if (e.Key == Key.Escape && _dialogs[^1].Options.CanCancelWithEscape)
        {
            if (HasOpenDropDown(e.Source) || ContentKeepsEscape(e.Source)) return;
            Close(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Tab)
        {
            FocusInside(_dialogs[^1]);
            e.Handled = true;
        }
    }

    private void OnWindowGotFocus(object? sender, FocusChangedEventArgs e)
    {
        if (_dialogs.Count == 0 || _collapsed is not null || InsideDialog(e.Source)) return;
        var entry = _dialogs[^1];
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (_dialogs.Count > 0 && ReferenceEquals(_dialogs[^1], entry) && _collapsed is null
                && !InsideDialog(TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement())) FocusInside(entry);
        });
    }

    private bool ContentKeepsEscape(object? source) =>
        _dialogs.Count > 0 && _dialogs[^1].Content is IDialogContent content && content.KeepsEscape(source);

    private bool HasOpenDropDown(object? source) =>
        source is Visual visual && (visual.GetSelfAndVisualAncestors().Any(IsOpenDropDown)
            || visual is Avalonia.LogicalTree.ILogical logical && Avalonia.LogicalTree.LogicalExtensions.GetSelfAndLogicalAncestors(logical).Any(IsOpenDropDown))
        || _dialogs.Count > 0 && _dialogs[^1].Frame is { } frame && frame.GetVisualDescendants().Any(IsOpenDropDown);

    private static bool IsOpenDropDown(object element) => element switch
    {
        ComboBox combo => combo.IsDropDownOpen,
        AutoCompleteBox complete => complete.IsDropDownOpen,
        _ => false,
    };

    private sealed class DialogEntry(
        Control content,
        DialogOptions options,
        TaskCompletionSource<object?> completion,
        IInputElement? previousFocus,
        IDisposable? subscription)
    {
        public Control Content { get; } = content;

        public DialogOptions Options { get; } = options;

        public TaskCompletionSource<object?> Completion { get; } = completion;

        public IInputElement? PreviousFocus { get; } = previousFocus;

        public IDisposable? Subscription { get; } = subscription;

        public Control? Shell { get; set; }

        public Border? Frame { get; set; }

        public TextBlock? Title { get; set; }
    }

    private void BuildTemplate()
    {
        Template = new FuncControlTemplate((host, scope) =>
        {
            var content = new ContentPresenter
            {
                Name = "PART_ContentPresenter",
            };

            content.Bind(ContentPresenter.ContentProperty, host.GetObservable(ContentProperty));
            content.RegisterInNameScope(scope);

            _backdrop = new Border
            {
                IsVisible = false,
            };
            _backdrop.Bind(Border.BackgroundProperty, _backdrop.GetResourceObservable(Palette.Keys.Scrim));
            _backdrop.PointerPressed += OnBackdropPressed;

            _dialogPresenter = new ContentPresenter
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsVisible = false,
            };

            _layer = new Panel { Children = { content, _backdrop, _dialogPresenter } };
            return _layer;
        });
    }

    private void EnsureLayer()
    {
        if (_dialogPresenter is null) ApplyTemplate();
    }

    public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) =>
        ShowAsync<object>(content, options, ct);

    public async Task<TResult?> ShowAsync<TResult>(
        Control content, DialogOptions options, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(options);

        EnsureLayer();
        CloseOpenTips();

        if (content is IDialogSizeHint { PreferredWidth: { } hinted } && hinted > 0)
            options = options with { PreferredWidth = hinted };
        else if (content is IDialogSizeHint { LeastWidth: { } least } && least > options.PreferredWidth)
            options = options with { PreferredWidth = least };

        if (content is IDialogFooterOwner { Footer: DialogFooter footer }
            && footer.NaturalWidth + Dialogs.DialogLayoutMeasures.ChromeAllowance is var tray && tray > options.PreferredWidth)
            options = options with { PreferredWidth = tray };

        var completion = new TaskCompletionSource<object?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();

        DialogEntry? entry = null;
        IDisposable? subscription = null;
        if (content is IDialogContent dialogContent)
        {
            void Handler(object? _, object? result)
            {
                if (entry is not null && !(content is IDialogContent { CanClose: false })) Remove(entry, result);
            }

            dialogContent.Completed += Handler;
            subscription = new Unsubscriber(() => dialogContent.Completed -= Handler);
        }

        var ticket = _admission?.Invoke()?.Open();
        entry = new DialogEntry(content, options, completion, previousFocus, subscription);
        _dialogs.Add(entry);
        DialogsChanged?.Invoke(this, EventArgs.Empty);
        _releaseWithoutPress = true;
        Present(entry);

        await using (ct.Register(() => Dispatcher.UIThread.Post(() => Remove(entry, null))))
        {
            var result = await completion.Task.ConfigureAwait(true);
            if (result is not null && ticket is not null && !ticket.Admits()) return default;
            return result is TResult typed ? typed : default;
        }
    }

    private void CloseOpenTips()
    {
        foreach (var owner in this.GetVisualDescendants().OfType<Control>().Where(ToolTip.GetIsOpen).ToList())
            ToolTip.SetIsOpen(owner, false);
    }

    public void Close(object? result)
    {
        if (_dialogs.Count == 0) return;

        var entry = _dialogs[^1];
        if (entry.Content is IDialogContent { CanClose: false } refusing)
        {
            refusing.CloseRefused();
            return;
        }

        Remove(entry, result);
    }

    private void Remove(DialogEntry entry, object? result)
    {
        var index = _dialogs.IndexOf(entry);
        if (index < 0) return;

        var wasTop = index == _dialogs.Count - 1;
        if (_collapsed?.Entry == entry) EndCollapse(_collapsed, interrupted: true);

        _dialogs.RemoveAt(index);
        DialogsChanged?.Invoke(this, EventArgs.Empty);
        if (entry.Frame is { } closed && entry.Options.Accent is not null) _accents?.Release(closed);
        entry.Subscription?.Dispose();
        entry.Completion.TrySetResult(result);

        if (!wasTop) return;

        if (_dialogs.Count > 0)
        {
            Present(_dialogs[^1]);
        }
        else
        {
            _title = null;
            _placementSubscription?.Dispose();
            _placementSubscription = null;
            _growthSubscription?.Dispose();
            _growthSubscription = null;
            _sizeSubscription?.Dispose();
            _sizeSubscription = null;
            if (_backdrop is not null) _backdrop.IsVisible = false;
            if (_dialogPresenter is not null)
            {
                _dialogPresenter.IsVisible = false;
                _dialogPresenter.Content = null;
            }
        }

        if (entry.PreviousFocus is Visual previous && TopLevel.GetTopLevel(previous) is not null && previous is IInputElement input)
            input.Focus();
        else
            FocusDocument();
    }

    private void FocusDocument()
    {
        var target = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(this)
            .OfType<IDocumentFocusTarget>()
            .FirstOrDefault(candidate => candidate is Visual { IsEffectivelyVisible: true });

        target?.FocusDocument();
    }

    private void Present(DialogEntry entry)
    {
        if (_backdrop is null || _dialogPresenter is null) return;

        var content = entry.Content;
        var options = entry.Options;

        if (entry.Shell is null || entry.Frame is null) Build(entry);
        else
        {
            _title = entry.Title;
            if (_title is not null) _title.Text = options.Headline(_texts);
        }

        Describe(entry);

        FitToHost(entry.Frame!, options);

        _dialogPresenter.Content = entry.Shell;
        Unpin();
        _placementSubscription?.Dispose();
        var stale = true;
        _placementSubscription = _dialogPresenter.GetObservable(BoundsProperty).Subscribe(new AnonymousObserver<Rect>(placed =>
        {
            if (options.DocksAtStart) return;
            if (stale)
            {
                stale = false;
                return;
            }
            Pin(placed.Y, NaturalHeight(entry));
        }));
        _growthSubscription?.Dispose();
        _growthSubscription = entry.Frame!.GetObservable(BoundsProperty).Subscribe(new AnonymousObserver<Rect>(_ =>
        {
            if (_pinned) Pin(_dialogPresenter.Margin.Top, NaturalHeight(entry));
        }));

        _backdrop.IsVisible = true;
        _dialogPresenter.IsVisible = true;

        Avalonia.Threading.Dispatcher.UIThread.Post(() => FocusInside(entry), Avalonia.Threading.DispatcherPriority.Loaded);
    }

    private void FocusInside(DialogEntry entry)
    {
        if (!ReferenceEquals(_dialogPresenter?.Content, entry.Shell)) return;

        if (entry.Content is not Visual root || entry.Frame is not { } frame) return;

        if (TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is Visual focused
            && !ReferenceEquals(focused, frame) && frame.IsVisualAncestorOf(focused)) return;

        var target = Chosen(root) ?? InitialTarget(root, frame);

        if (target is not null) target.Focus(NavigationMethod.Tab);
        else
        {
            frame.Focusable = true;
            frame.Focus(NavigationMethod.Unspecified);
        }
    }

    private static InputElement? Chosen(Visual root) =>
        root is PulseOffice.UI.Controls.Services.IDialogInitialFocus { InitialFocus: { IsEffectivelyVisible: true, IsEffectivelyEnabled: true } chosen }
            ? chosen.Focusable ? chosen : Reachable(chosen).FirstOrDefault()
            : null;

    private static InputElement? InitialTarget(Visual content, Visual frame)
    {
        var inside = Reachable(content).ToList();

        return inside.FirstOrDefault(element => element is TextBox { IsReadOnly: false })
            ?? inside.FirstOrDefault(element => element is SelectingItemsControl or ToggleButton or NumericUpDown or Slider)
            ?? Reachable(frame).OfType<Button>().FirstOrDefault(button => button.IsDefault)
            ?? inside.FirstOrDefault(element => element is Button);
    }

    private static IEnumerable<InputElement> Reachable(Visual root) =>
        root.GetVisualDescendants()
            .OfType<InputElement>()
            .Where(element => element.Focusable && element.IsEffectivelyEnabled && element.IsEffectivelyVisible
                && KeyboardNavigation.GetIsTabStop(element));

    private void Build(DialogEntry entry)
    {
        var content = entry.Content;
        var options = entry.Options;

        var frame = new Border
        {
            Child = BuildFrameContent(content, options),
            Width = options.PreferredWidth,
            BorderThickness = new Thickness(0),
            BoxShadow = BoxShadows.Parse("0 24 64 -12 #3D000000"),
            ClipToBounds = true,
        }.Sized(Border.CornerRadiusProperty, m => options.DocksAtStart ? default : new CornerRadius(m.RadiusSoft));

        frame.Bind(BackgroundProperty, frame.GetResourceObservable(Palette.Keys.SurfaceOverlay));
        if (options.DocksAtStart) SlideIn(frame);

        if (!double.IsNaN(options.PreferredHeight)) frame.Height = options.PreferredHeight;

        var shell = new ScrollViewer
        {
            Content = frame,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
        }.Sized(ScrollViewer.MarginProperty, m => options.DocksAtStart ? default : new Thickness(m.SpacingLarge));

        KeyboardNavigation.SetTabNavigation(shell, KeyboardNavigationMode.Cycle);

        frame.Loaded += (_, _) => Fit(frame, options, Bounds);

        if (options.Accent is { } module && _accents is { } accents)
        {
            accents.SetModule(frame, (content as IDialogAccentSource)?.AccentModule ?? module);
            if (content is IDialogAccentSource source)
                source.AccentModuleChanged += (_, _) =>
                {
                    if (entry.Frame == frame) accents.SetModule(frame, source.AccentModule ?? module);
                };
        }

        entry.Shell = shell;
        entry.Frame = frame;
        entry.Title = _title;
    }

    private static void SlideIn(Border frame)
    {
        frame.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Parse("translateX(-48px)");
        frame.Transitions = [new Avalonia.Animation.TransformOperationsTransition { Property = RenderTransformProperty, Duration = TimeSpan.FromMilliseconds(140) }];
        frame.Loaded += (_, _) => frame.RenderTransform = Avalonia.Media.Transformation.TransformOperations.Identity;
    }

    private void Describe(DialogEntry entry)
    {
        if (entry.Frame is not { } frame) return;

        Avalonia.Automation.AutomationProperties.SetName(frame, entry.Options.Headline(_texts));
        Avalonia.Automation.AutomationProperties.SetHelpText(frame, entry.Options.AccessibleDescription);
    }

    private void FitToHost(Border frame, DialogOptions options)
    {
        Fit(frame, options, Bounds);
        _sizeSubscription?.Dispose();
        _sizeSubscription = this.GetObservable(BoundsProperty).Subscribe(new AnonymousObserver<Rect>(bounds =>
        {
            Fit(frame, options, bounds);
            Unpin();
        }));
    }

    public double? PinnedTop => _pinned ? _dialogPresenter?.Margin.Top : null;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == InterfaceMetrics.CurrentProperty && _dialogs is [.., { Frame: { } frame } shown])
            Fit(frame, shown.Options, Bounds);
    }

    private void Unpin()
    {
        if (_dialogPresenter is null) return;
        _pinned = false;
        var docked = _dialogs.Count > 0 && _dialogs[^1].Options.DocksAtStart;
        _dialogPresenter.HorizontalAlignment = docked ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        _dialogPresenter.VerticalAlignment = docked ? VerticalAlignment.Stretch : VerticalAlignment.Center;
        _dialogPresenter.Margin = default;
    }

    private double NaturalHeight(DialogEntry entry) =>
        entry is { Frame: { } frame, Shell: { } shell } && frame.Bounds.Height > 0 ? frame.Bounds.Height + shell.Margin.Top + shell.Margin.Bottom : 0;

    private void Pin(double placed, double height)
    {
        if (_dialogPresenter is null || height <= 0 || Bounds.Height <= 0) return;
        var lowest = Math.Max(0, Bounds.Height - height);
        var top = Math.Min(_pinned ? _dialogPresenter.Margin.Top : Math.Max(0, placed), lowest);
        if (_pinned && Math.Abs(top - _dialogPresenter.Margin.Top) < 0.5) return;
        _pinned = true;
        _dialogPresenter.VerticalAlignment = VerticalAlignment.Top;
        _dialogPresenter.Margin = new Thickness(0, top, 0, 0);
    }

    private void Fit(Border frame, DialogOptions options, Rect bounds)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;

        var metrics = InterfaceMetrics.GetCurrent(this);
        var margin = metrics.SpacingLarge * 2;
        var preferred = options.PreferredWidth * metrics.DialogScale;

        var width = Math.Max(240, bounds.Width - margin);
        var height = Math.Max(200, bounds.Height - margin);

        if (options.DocksAtStart)
        {
            frame.Width = Math.Min(metrics.DrawerWidth, Math.Max(200, bounds.Width - metrics.DrawerRowHeight));
            frame.Height = bounds.Height;
            return;
        }

        if (options.FillsWindow)
        {
            frame.Width = width;
            frame.Height = height;
            return;
        }

        frame.Width = Math.Min(options.FitsContent ? ContentWidth(frame, preferred, height) : preferred, width);

        if (!double.IsNaN(options.PreferredHeight))
            frame.Sized(Border.HeightProperty, m => Math.Min(options.PreferredHeight * m.DialogScale, height));
        else
            frame.MaxHeight = height;
    }

    private static double ContentWidth(Border frame, double cap, double height)
    {
        if (frame.Child is not { } child) return cap;
        child.Measure(new Size(double.PositiveInfinity, height));
        return Math.Clamp(Math.Ceiling(child.DesiredSize.Width), Dialogs.DialogLayoutMeasures.MinimumDialogWidth, cap);
    }

    private Control BuildFrameContent(Control content, DialogOptions options)
    {
        var layout = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };
        layout.Sized(Avalonia.Controls.Documents.TextElement.FontSizeProperty, m => m.FontSize);

        var accent = new Border { Height = 3 };

        accent.Bind(BackgroundProperty, accent.GetResourceObservable("PulseAccent"));

        var title = new TextBlock
        {
            Text = options.Headline(_texts),
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeHeading);

        title.Bind(TextBlock.ForegroundProperty, title.GetResourceObservable(Palette.Keys.TextPrimary));

        var close = new Button
        {
            Classes = { "dialogClose" },
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Content = _icons?.Find("ui.close") is { } geometry
                ? new IconView(geometry, m => m.IconSize)
                : new TextBlock { Text = "✕" },
        }
            .Sized(Button.WidthProperty, m => m.ControlHeight)
            .Sized(Button.HeightProperty, m => m.ControlHeight);

        if (_texts is null) Avalonia.Automation.AutomationProperties.SetName(close, "Close");
        else new LiveLanguage.LiveTexts(_texts).Name(close, catalog => catalog["prompt.close"]);
        close.Click += (_, _) => Close(null);

        _title = title;

        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        }.Sized(Grid.MarginProperty, m => new Thickness(
                m.SpacingLarge, m.SpacingMedium, m.SpacingMedium, m.SpacingMedium));

        Grid.SetColumn(title, 0);
        Grid.SetColumn(close, 1);

        row.Children.Add(title);
        row.Children.Add(close);

        var band = new Border
        {
            Child = row,
            BorderThickness = new Thickness(0, 0, 0, 1),
        };

        band.Bind(BackgroundProperty, band.GetResourceObservable(Palette.Keys.SurfaceRaised));
        band.Bind(Border.BorderBrushProperty, band.GetResourceObservable(Palette.Keys.Border));

        var footer = (content as IDialogFooterOwner)?.Footer;

        var body = new Border
        {
            Child = content,
        }.Sized(Border.PaddingProperty, m => new Thickness(
                m.SpacingLarge,
                m.SpacingLarge,
                m.SpacingLarge,
                m.SpacingLarge));

        Grid.SetRow(accent, 0);
        Grid.SetRow(band, 1);
        Grid.SetRow(body, 2);

        layout.Children.Add(accent);
        layout.Children.Add(band);
        layout.Children.Add(body);

        if (footer is not null)
        {
            var tray = new Border
            {
                Child = footer,
                BorderThickness = new Thickness(0, 1, 0, 0),
            }.Sized(Border.PaddingProperty, m => new Thickness(
                    m.SpacingLarge, m.SpacingMedium, m.SpacingLarge, m.SpacingMedium));

            tray.Bind(BackgroundProperty, tray.GetResourceObservable(Palette.Keys.SurfaceRaised));
            tray.Bind(Border.BorderBrushProperty, tray.GetResourceObservable(Palette.Keys.Border));

            Grid.SetRow(tray, 3);
            layout.Children.Add(tray);
        }

        return layout;
    }

    private IIconCatalog? _icons;

    private ITextCatalog? _texts;

    public void AdmitResultsThrough(Func<IDialogResultAdmission?> admission) => _admission = admission;

    private IAccentService? _accents;

    public void UseAccents(IAccentService accents) => _accents = accents;

    public void Use(IIconCatalog icons, ITextCatalog texts)
    {
        if (_texts is not null) _texts.LanguageChanged -= OnLanguageChanged;

        _icons = icons;
        _texts = texts;
        _texts.LanguageChanged += OnLanguageChanged;
    }

    public void Release()
    {
        if (_texts is not null) _texts.LanguageChanged -= OnLanguageChanged;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        if (_texts is null || _dialogs.Count == 0) return;

        if (_title is not null) _title.Text = _dialogs[^1].Options.Headline(_texts);
        Describe(_dialogs[^1]);
    }

    private TextBlock? _title;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _dialogs.Count > 0 && _collapsed is null && _dialogs[^1].Options.CanCancelWithEscape && !HasOpenDropDown(e.Source) && !ContentKeepsEscape(e.Source))
        {
            Close(null);
            e.Handled = true;
            return;
        }

        base.OnKeyDown(e);
    }

    private void OnBackdropPressed(object? sender, PointerPressedEventArgs e)
    {
        if (_dialogs.Count > 0 && _dialogs[^1].Options.CanCancelWithBackdrop) Close(null);
        e.Handled = true;
    }

    private Collapsed? _collapsed;

    public bool IsCollapsed => _collapsed is not null;

    public event EventHandler? CollapsedChanged;

    public string? TopDialogTitle => _dialogs.Count == 0
        ? null
        : _dialogs[^1].Options.Headline(_texts);


    public IDisposable Collapse(Control bar, Action interrupted)
    {
        ArgumentNullException.ThrowIfNull(bar);
        ArgumentNullException.ThrowIfNull(interrupted);

        if (_dialogs.Count == 0) throw new InvalidOperationException("No dialog is open.");
        if (_collapsed is not null) throw new InvalidOperationException("A dialog is already collapsed.");

        EnsureLayer();

        var accent = new Border
        {
            BorderThickness = new Thickness(2),
            IsHitTestVisible = false,
        };
        accent.Bind(Border.BorderBrushProperty, accent.GetResourceObservable("PulseAccent"));

        bar.HorizontalAlignment = HorizontalAlignment.Center;
        bar.VerticalAlignment = VerticalAlignment.Top;
        bar.Sized(Control.MarginProperty, m => new Thickness(m.SpacingLarge));

        var collapsed = new Collapsed(this, _dialogs[^1], bar, accent, interrupted);
        _collapsed = collapsed;

        if (_backdrop is not null) _backdrop.IsVisible = false;
        if (_dialogPresenter is not null) _dialogPresenter.IsVisible = false;

        _layer?.Children.Add(accent);
        _layer?.Children.Add(bar);

        CollapsedChanged?.Invoke(this, EventArgs.Empty);
        return collapsed;
    }

    private void EndCollapse(Collapsed collapsed, bool interrupted)
    {
        if (!ReferenceEquals(_collapsed, collapsed)) return;

        _collapsed = null;
        _layer?.Children.Remove(collapsed.Bar);
        _layer?.Children.Remove(collapsed.Accent);
        CollapsedChanged?.Invoke(this, EventArgs.Empty);

        if (interrupted)
        {
            collapsed.Interrupted();
            return;
        }

        if (_dialogs.Count == 0 || _dialogs[^1] != collapsed.Entry) return;

        if (_backdrop is not null) _backdrop.IsVisible = true;
        if (_dialogPresenter is not null) _dialogPresenter.IsVisible = true;
        var entry = collapsed.Entry;
        Dispatcher.UIThread.Post(() => FocusInside(entry), DispatcherPriority.Loaded);
    }

    private sealed class Collapsed(DialogHost host, DialogEntry entry, Control bar, Border accent, Action interrupted) : IDisposable
    {
        public DialogEntry Entry { get; } = entry;

        public Control Bar { get; } = bar;

        public Border Accent { get; } = accent;

        public Action Interrupted { get; } = interrupted;

        public void Dispose() => host.EndCollapse(this, interrupted: false);
    }

    private sealed class Unsubscriber(Action dispose) : IDisposable
    {
        public void Dispose() => dispose();
    }
}
