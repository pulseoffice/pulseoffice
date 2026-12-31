using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Galleries;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI.Motion;

public sealed record AnimationPaneServices(
    IAnimationPresetRegistry Presets,
    IAnimationTimeline Timeline,
    IAnimationOrdering Ordering,
    IAnimationMotions Preview,
    IAnimationLooks Looks,
    IMeasureUnits Units,
    IIconCatalog Icons,
    ITextCatalog Texts,
    IGalleryNavigator Navigator,
    PulseOffice.Presentations.UI.Rendering.IRevealClipGeometry Clips,
    IAnimationSubtypeTable? Subtypes = null,
    ITextIterationReveal? Iteration = null,
    IFileDialogService? Files = null,
    IAnimationParagraphGrouping? Grouping = null,
    IMediaLengths? Lengths = null,
    ISoundFileImport? SoundFiles = null);

public sealed record AnimationPaneContext(
    Slide Slide,
    Func<SlideElement?> Selection,
    Func<string, string> TargetName,
    Action<IReadOnlyList<AnimationEffect>> Replace,
    Action Play)
{
    public Func<IReadOnlyList<string>> Sounds { get; init; } = () => [];

    public Action<string> PlayFrom { get; init; } = _ => { };

    public Presentation? Deck { get; init; }

    public Action<AnimationEffect> Chosen { get; init; } = _ => { };
}

public sealed class AnimationPane : UserControl
{
    private const double DragThreshold = 4;
    private const double BarHeight = 4;

    private readonly AnimationPaneServices _services;
    private readonly AnimationPaneContext _context;
    private readonly StackPanel _list = new() { Spacing = 2 };
    private readonly ContentControl _options = new();
    private readonly Border _dropMarker = new() { Height = 2, IsHitTestVisible = false, IsVisible = false };
    private readonly List<Button> _rows = [];
    private readonly AnimationEffectOptions _optionsBuilder;
    private string? _selectedId;
    private IReadOnlyList<AnimationEffect>? _shown;
    private int _dragFrom = -1;
    private Point _dragOrigin;
    private bool _dragging;
    private int _dropIndex = -1;

    public AnimationPane(AnimationPaneContext context, AnimationPaneServices services)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _dropMarker.Themed(Border.BackgroundProperty, "PulseAccent");
        _optionsBuilder = new AnimationEffectOptions(this, _context, _services);

        var add = new Button
        {
            Content = IconLabel("deck.anim.add", Texts["deck.motion.addEffect"]),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        AutomationProperties.SetName(add, Texts["deck.motion.addEffect"]);
        SlideElement? aimed = null;
        var gallery = GalleryFlyout(choice => Add(choice, aimed), null);
        gallery.Opening += (_, _) => aimed = _context.Selection();
        add.Flyout = gallery;
        AddButton = add;

        var play = new Button { Content = Icon("deck.anim.play") }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, 2));
        AutomationProperties.SetName(play, Texts["deck.motion.play"]);
        ToolTip.SetTip(play, Texts["deck.motion.play"]);
        play.Click += (_, _) => _context.Play();
        PlayButton = play;

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var caption = new TextBlock
        {
            Text = HeadingCase.Capitals(Texts["deck.animations"]),
            VerticalAlignment = VerticalAlignment.Center,
        }.Spaced().Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Grid.SetColumn(play, 1);
        header.Children.Add(caption);
        header.Children.Add(play);

        var listHost = new Panel();
        listHost.Children.Add(_list);
        listHost.Children.Add(new Canvas { Children = { _dropMarker }, IsHitTestVisible = false });
        listHost.AddHandler(PointerPressedEvent, OnPressed, RoutingStrategies.Tunnel, handledEventsToo: true);
        listHost.AddHandler(PointerMovedEvent, OnMoved, RoutingStrategies.Tunnel, handledEventsToo: true);
        listHost.AddHandler(PointerReleasedEvent, OnReleased, RoutingStrategies.Tunnel, handledEventsToo: true);
        listHost.AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        AutomationProperties.SetName(listHost, Texts["deck.animations"]);

        Content = new StackPanel
        {
            Children = { header, add, listHost, _options },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        Refresh();
    }

    public Button AddButton { get; }

    public Button PlayButton { get; }

    public IReadOnlyList<Button> Rows => _rows;

    public string? SelectedId => _selectedId;

    public ContentControl Options => _options;

    public Button? PlayFromButton => _optionsBuilder.PlayFromButton;

    public IReadOnlyList<string> DirectionsOf(AnimationEffect effect) => _optionsBuilder.Directions(effect);

    private ITextCatalog Texts => _services.Texts;

    private IReadOnlyList<AnimationEffect> Effects => [.. _context.Slide.Animations];

    public void Refresh()
    {
        var view = _services.Timeline.Build(_context.Slide);
        if (Changed() is { } changed) _selectedId = changed.Id;
        _shown = Effects;
        if (_selectedId is not null && view.Rows.All(row => row.Effect.Id != _selectedId)) _selectedId = null;
        _selectedId ??= view.Rows.FirstOrDefault()?.Effect.Id;

        _list.Children.Clear();
        _rows.Clear();
        if (view.Rows.Count == 0)
            _list.Children.Add(new TextBlock
            {
                Text = Texts["deck.animations.none"],
                TextWrapping = TextWrapping.Wrap,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        foreach (var row in view.Rows)
        {
            var button = Row(row, view);
            _rows.Add(button);
            _list.Children.Add(button);
        }

        _options.Content = view.Rows.FirstOrDefault(row => row.Effect.Id == _selectedId)?.Effect is { } selected ? _optionsBuilder.Build(selected) : null;
    }

    private AnimationEffect? Changed()
    {
        if (_shown is not { } shown) return null;
        var before = shown.ToDictionary(effect => effect.Id, StringComparer.Ordinal);
        var changed = Effects.Where(effect => !before.TryGetValue(effect.Id, out var old) || old != effect).ToList();
        if (changed.Count == 0 || changed.Any(effect => effect.Id == _selectedId)) return null;
        var aimed = _context.Selection()?.Id;
        return changed.FirstOrDefault(effect => effect.TargetId == aimed) ?? changed[0];
    }

    public void Follow(string? elementId)
    {
        if (elementId is null) return;
        var effects = Effects;
        if (effects.Any(effect => effect.Id == _selectedId && effect.TargetId == elementId)) return;
        if (effects.FirstOrDefault(effect => effect.TargetId == elementId) is not { } first) return;
        _selectedId = first.Id;
        Refresh();
    }

    public void FollowEffect(string id)
    {
        if (id == _selectedId || Effects.All(effect => effect.Id != id)) return;
        _selectedId = id;
        Refresh();
    }

    public void Select(string id)
    {
        _selectedId = id;
        Refresh();
        _rows.FirstOrDefault(row => row.Tag as string == id)?.Focus();
    }

    public void Add(AnimationPresetChoice choice) => Add(choice, _context.Selection());

    private void Add(AnimationPresetChoice choice, SlideElement? aimed)
    {
        var target = (aimed is not null ? _context.Slide.Find(aimed.Id) : null) ?? _context.Selection() ?? _context.Slide.InZOrder().OfType<TextElement>().FirstOrDefault() ?? _context.Slide.InZOrder().FirstOrDefault();
        if (target is null) return;
        var effect = new AnimationEffect
        {
            Id = _context.Slide.NextAnimationId(),
            TargetId = target.Id,
            Category = choice.Category,
            Preset = choice.Preset,
            Trigger = AnimationTrigger.OnClick,
        };
        if (target is MediaElement media && effect is { Category: AnimationCategory.Media, Preset: MediaPresets.Play } && _services.Lengths is { } lengths)
            _ = AddMeasuredAsync(effect, media, lengths);
        else if (FirstLevelBuild(target, effect) is { } built)
        {
            _selectedId = effect.Id;
            _context.Replace(built);
        }
        else Append(effect with { DurationMs = effect.Category == AnimationCategory.Media ? 1 : effect.DurationMs });
    }

    private IReadOnlyList<AnimationEffect>? FirstLevelBuild(SlideElement target, AnimationEffect effect) =>
        _services.Grouping is { } grouping
        && effect.Category is AnimationCategory.Entrance or AnimationCategory.Exit
        && target is TextElement { Text: { Role: PulseOffice.Text.Rich.PlaceholderRole.Body or PulseOffice.Text.Rich.PlaceholderRole.Text } text }
        && text.Paragraphs.Count(paragraph => paragraph.Text.Trim().Length > 0) > 1
            ? grouping.ByLevel([.. Effects, effect], effect, [.. text.Paragraphs.Select(paragraph => paragraph.BulletLevel)], 1)
            : null;

    private async Task AddMeasuredAsync(AnimationEffect effect, MediaElement media, IMediaLengths lengths)
    {
        var length = await lengths.MeasureAsync(media, _context.Deck).ConfigureAwait(true);
        if (_context.Slide.Find(media.Id) is null) return;
        Append(effect with { Id = _context.Slide.NextAnimationId(), DurationMs = length ?? 1 });
    }

    private void Append(AnimationEffect effect)
    {
        _selectedId = effect.Id;
        _context.Replace([.. Effects, effect]);
    }

    public void Move(int from, int to)
    {
        var effects = Effects;
        if (from < 0 || from >= effects.Count || from == to) return;
        _selectedId = effects[from].Id;
        _context.Replace(_services.Ordering.Move(effects, from, to));
    }

    public void ReplaceAll(IReadOnlyList<AnimationEffect> effects, string selectedId)
    {
        _selectedId = selectedId;
        _context.Replace(effects);
    }

    public IReadOnlyList<AnimationEffect> CurrentEffects => Effects;

    public void Edit(AnimationEffect edited)
    {
        _selectedId = edited.Id;
        _context.Replace(_services.Ordering.Replace(Effects, edited));
    }

    public void Remove(string id) => _context.Replace(_services.Ordering.Remove(Effects, id));

    private Button Row(AnimationTimelineRow row, AnimationTimelineView view)
    {
        var effect = row.Effect;
        var looks = _services.Looks;
        var number = new TextBlock
        {
            Text = row.ClickNumber?.ToString(CultureInfo.CurrentCulture) ?? string.Empty,
            TextAlignment = TextAlignment.End,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.WidthProperty, m => m.Scaled(16)).Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        var category = Icon(looks.IconKey(effect.Category), looks.ColorKey(effect.Category));
        var trigger = Icon($"deck.motion.trigger.{char.ToLowerInvariant(effect.Trigger.ToString()[0])}{effect.Trigger.ToString()[1..]}", Palette.Keys.TextSecondary, 0.7);
        ToolTip.SetTip(trigger, looks.TriggerName(effect.Trigger));
        var name = new TextBlock
        {
            Text = $"{EffectTarget(effect)} · {looks.PresetName(effect.Preset)}",
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);

        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*"), ColumnSpacing = 4 };
        Grid.SetColumn(category, 1);
        Grid.SetColumn(trigger, 2);
        Grid.SetColumn(name, 3);
        top.Children.Add(number);
        top.Children.Add(category);
        top.Children.Add(trigger);
        top.Children.Add(name);

        var start = Math.Max(0.0001, view.StartShare(row));
        var length = Math.Max(0.02, view.LengthShare(row));
        var rest = Math.Max(0.0001, 1 - start - length);
        var bar = new Border { CornerRadius = new CornerRadius(BarHeight / 2) }.Sized(Border.HeightProperty, m => m.Scaled(BarHeight))
            .Themed(Border.BackgroundProperty, looks.ColorKey(effect.Category));
        var track = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions($"{Star(start)}*,{Star(length)}*,{Star(rest)}*"),
            Margin = new Thickness(44, 3, 0, 0),
        };
        Grid.SetColumn(bar, 1);
        track.Children.Add(bar);
        ToolTip.SetTip(track, Texts.Format("deck.motion.timeRange", Seconds(row.StartMs), Seconds(row.EndMs)));

        var content = new StackPanel { Children = { top, track } };
        if (effect.IsTriggered)
        {
            var triggeredBy = new TextBlock
            {
                Text = Texts.Format("deck.motion.triggeredBy", _context.TargetName(effect.TriggerShapeId!)),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(44, 2, 0, 0),
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeTiny).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
            content.Children.Insert(0, triggeredBy);
        }

        var selected = effect.Id == _selectedId;
        var button = new PulseOffice.UI.Controls.Choices.ChoiceButton
        {
            IsChosen = selected,
            Tag = effect.Id,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(selected ? 1 : 0),
            Content = content,
        }
            .Sized(Button.PaddingProperty, m => new Thickness(2, 3, m.SpacingSmall, 4))
            .Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        if (selected) button.Themed(Button.BackgroundProperty, "PulseAccentSubtle").Themed(Button.BorderBrushProperty, "PulseAccent");
        AutomationProperties.SetName(button, $"{row.ClickNumber?.ToString(CultureInfo.CurrentCulture) ?? string.Empty} {looks.CategoryName(effect.Category)}, {name.Text}, {looks.TriggerName(effect.Trigger)}{(effect.IsTriggered ? ", " + Texts.Format("deck.motion.triggeredBy", _context.TargetName(effect.TriggerShapeId!)) : string.Empty)}".Trim());
        button.Click += (_, _) =>
        {
            if (_dragging) return;
            Select(effect.Id);
            _context.Chosen(effect);
        };
        return button;
    }

    private string Star(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private string Seconds(int milliseconds) => (milliseconds / 1000.0).ToString("0.##", CultureInfo.CurrentCulture);

    internal Flyout GalleryFlyout(Action<AnimationPresetChoice> chosen, AnimationEffect? current)
    {
        var flyout = new Flyout { Placement = PlacementMode.LeftEdgeAlignedTop };
        flyout.Opening += (_, _) =>
        {
            var (columns, height) = Room(flyout.Target);
            var gallery = EffectGallery(current, columns, height);
            void Choose()
            {
                if (gallery.SelectedItem is not { } choice) return;
                flyout.Hide();
                chosen(choice);
            }
            gallery.Invoked += (_, _) => Choose();
            foreach (var tile in gallery.Tiles) tile.Click += (_, _) => Choose();
            flyout.Content = new Border { Child = gallery }.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall));
        };
        return flyout;
    }

    private const int TileWidth = 76;
    private const int MostColumns = 6;
    private const double MostHeight = 420;
    private const double RoomMargin = 48;

    public static (int Columns, double Height) RoomFor(double left, double top, double windowHeight) => (
        Math.Clamp((int)((left - RoomMargin) / TileWidth), 2, MostColumns),
        Math.Clamp(windowHeight - top - RoomMargin * 3, 160, MostHeight));

    private static (int Columns, double Height) Room(Control? target)
    {
        if (target is null || TopLevel.GetTopLevel(target) is not { } top || target.AreaIn(top) is not { } at) return (MostColumns, MostHeight);
        return RoomFor(top.IsMirrored() ? top.Bounds.Width - at.Right : at.X, at.Bottom, top.Bounds.Height);
    }

    public ThumbnailGallery<AnimationPresetChoice> EffectGallery(AnimationEffect? current, int columns = MostColumns, double maxHeight = MostHeight)
    {
        var target = current is not null ? _context.Slide.Find(current.TargetId) : _context.Selection();
        AnimationCategory[] categories =
        [
            .. target is MediaElement ? [AnimationCategory.Media] : Array.Empty<AnimationCategory>(),
            AnimationCategory.Entrance, AnimationCategory.Emphasis, AnimationCategory.Exit, AnimationCategory.MotionPath,
        ];
        var items = categories.SelectMany(category => _services.Presets.Presets(category)
            .Select(preset => new ThumbnailGalleryItem<AnimationPresetChoice>(
                new AnimationPresetChoice(category, preset), _services.Looks.PresetName(preset), _services.Looks.CategoryName(category), preset))).ToList();
        var gallery = new ThumbnailGallery<AnimationPresetChoice>(
            items,
            new AnimationPresetPainter(_services.Preview, _services.Clips, _services.Looks, _services.Icons),
            _services.Navigator,
            new ThumbnailGalleryOptions
            {
                TileWidth = TileWidth,
                ThumbnailWidth = 68,
                ThumbnailHeight = 44,
                FrameRadius = m => m.RadiusTight,
                Columns = columns,
                Scrolls = true,
                MaxViewportHeight = maxHeight,
                Filterable = true,
                FilterPlaceholder = Texts["deck.motion.searchEffects"],
                EmptyText = Texts["deck.motion.noEffects"],
                AccessibleName = Texts["deck.motion.addEffect"],
            });
        if (current is not null) gallery.Select(new AnimationPresetChoice(current.Category, current.Preset));
        return gallery;
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        var effects = Effects;
        var index = effects.ToList().FindIndex(effect => effect.Id == _selectedId);
        if (index < 0) return;
        var alt = e.KeyModifiers.HasFlag(KeyModifiers.Alt);
        switch (e.Key)
        {
            case Key.Up when alt: Move(index, index - 1); e.Handled = true; break;
            case Key.Down when alt: Move(index, index + 1); e.Handled = true; break;
            case Key.Up when index > 0: Select(effects[index - 1].Id); e.Handled = true; break;
            case Key.Down when index < effects.Count - 1: Select(effects[index + 1].Id); e.Handled = true; break;
            case Key.Delete or Key.Back: Remove(effects[index].Id); e.Handled = true; break;
        }
    }

    private int RowIndexAt(Point point)
    {
        for (var index = 0; index < _rows.Count; index++)
        {
            var bounds = _rows[index].Bounds;
            if (point.Y < bounds.Y + bounds.Height / 2) return index;
        }
        return _rows.Count;
    }

    private void OnPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Visual host || !e.GetCurrentPoint(host).Properties.IsLeftButtonPressed) return;
        var point = e.GetPosition(_list);
        _dragFrom = _rows.FindIndex(row => row.Bounds.Contains(point));
        _dragOrigin = point;
        _dragging = false;
    }

    private void OnMoved(object? sender, PointerEventArgs e)
    {
        if (_dragFrom < 0) return;
        var point = e.GetPosition(_list);
        if (!_dragging && Math.Abs(point.Y - _dragOrigin.Y) < DragThreshold) return;
        _dragging = true;
        _dropIndex = RowIndexAt(point);
        var y = _dropIndex < _rows.Count ? _rows[_dropIndex].Bounds.Y - 1 : (_rows.Count > 0 ? _rows[^1].Bounds.Bottom : 0);
        _dropMarker.Width = _list.Bounds.Width;
        Canvas.SetTop(_dropMarker, y);
        _dropMarker.IsVisible = true;
    }

    private void OnReleased(object? sender, PointerReleasedEventArgs e)
    {
        var from = _dragFrom;
        var dragged = _dragging;
        _dragFrom = -1;
        _dropMarker.IsVisible = false;
        if (!dragged || from < 0) return;
        var to = _dropIndex > from ? _dropIndex - 1 : _dropIndex;
        Later(() => _dragging = false);
        Move(from, to);
        e.Handled = true;
    }

    private void Later(Action run) => Avalonia.Threading.Dispatcher.UIThread.Post(run);

    internal Control Icon(string key, string? colorKey = null, double scale = 0.8)
    {
        if (_services.Icons.Find(key) is not { } geometry) return new Border().Sized(Border.WidthProperty, m => m.IconSize * scale);
        return new IconView(geometry, m => m.IconSize * scale) { VerticalAlignment = VerticalAlignment.Center }
            .Themed(IconView.ForegroundProperty, colorKey ?? Palette.Keys.TextPrimary);
    }

    private Control IconLabel(string icon, string label)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        row.Children.Add(Icon(icon, "PulseAccent"));
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        return row;
    }

    private string EffectTarget(AnimationEffect effect) =>
        effect.Paragraph is { } paragraph
        && _context.Slide.Find(effect.TargetId) is TextElement text
        && paragraph >= 0 && paragraph < text.Text.Paragraphs.Count
        && text.Text.Paragraphs[paragraph].Text.Trim() is { Length: > 0 } line
            ? line[..Math.Min(ParagraphNameLength, line.Length)]
            : _context.TargetName(effect.TargetId);

    private const int ParagraphNameLength = 32;
}
