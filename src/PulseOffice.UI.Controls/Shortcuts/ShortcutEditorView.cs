using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Commands.Shortcuts;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Shortcuts;

public sealed record ShortcutEditorServices(
    IShortcutCatalog Catalog,
    IShortcutCategories Categories,
    IShortcutSearch Search,
    IShortcutDraftFactory Drafts,
    IGestureNotation Notation,
    IShortcutCapture Capture,
    IIconCatalog Icons,
    ITextCatalog Texts,
    IShortcutFile Files,
    PulseOffice.Platform.IFileDialogService FileDialogs);

public sealed class ShortcutEditorView : UserControl, IDialogContent, IDialogFooterOwner
{
    private const double CategoryListWidth = 210;
    private const double RowIconSize = 16;

    private readonly ShortcutEditorServices _services;
    private DialogChrome? _chrome;
    private readonly ShortcutDraft _draft;
    private readonly IReadOnlyList<ShortcutCategory> _categories;
    private readonly List<Button> _categoryButtons = [];
    private readonly TextBox _search = new();
    private readonly ToggleButton _byKey = new();
    private readonly KeyCaptureBox _keySearch;
    private readonly ListBox _list = new();
    private readonly TextBlock _empty = new();
    private readonly TextBlock _heading = new();
    private readonly TextBlock _detailTitle = new();
    private readonly TextBlock _detailTrail = new();
    private readonly TextBlock _factory = new();
    private readonly KeyCaptureBox _capture;
    private readonly Button _remove = new();
    private readonly Button _restore = new();
    private readonly Border _message = new();
    private readonly TextBlock _messageText = new();
    private readonly Button _reassign = new();
    private readonly Button _keep = new();
    private readonly StackPanel _detail = new();
    private readonly TextBlock _detailHint = new();

    private int _category;
    private GestureChord? _keyQuery;
    private GestureChord? _pending;
    private string? _selectedId;

    public ShortcutEditorView(ModuleKind activeModule, ShortcutEditorServices services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _draft = services.Drafts.Create(services.Catalog.Entries());
        _categories = services.Categories.Build(_draft.Entries);
        _category = Math.Max(0, _categories.ToList().FindIndex(category =>
            category is ModuleShortcutCategory module && module.Module == activeModule));

        _keySearch = new KeyCaptureBox(services.Capture, services.Notation,
            Texts["shortcuts.editor.keySearch"], Texts["shortcuts.editor.capturing"]) { IsVisible = false };
        _capture = new KeyCaptureBox(services.Capture, services.Notation,
            Texts["shortcuts.editor.capture"], Texts["shortcuts.editor.capturing"]);

        _keySearch.Captured += (_, chord) =>
        {
            _keyQuery = chord;
            _keySearch.Show(chord.Canonical());
            Refill();
        };
        _capture.Captured += (_, chord) => Propose(chord);
        _capture.CaptureCancelled += (_, _) => FocusList();
        _keySearch.CaptureCancelled += (_, _) => _search.Focus();
        _draft.Changed += (_, _) =>
        {
            Refill();
            ShowDetail();
        };

        Content = Layout();

        Footer = new DialogFooter()
            .WithCancel(Texts["prompt.cancel"], () => Completed?.Invoke(this, null))
            .WithAction(Texts["shortcuts.editor.export"], () => _ = ObserveAsync(ExportAsync()))
            .WithAction(Texts["shortcuts.editor.import"], () => _ = ObserveAsync(ImportAsync()))
            .WithAction(Texts["shortcuts.editor.restoreAll"], () =>
            {
                ClearMessage();
                _draft.RestoreAll();
            })
            .WithAction(Texts["shortcuts.editor.apply"], () => Completed?.Invoke(this, _draft.Edits()), primary: true);

        SelectCategory(_category);
        AttachedToVisualTree += (_, _) => _search.Focus();
    }

    public event EventHandler<object?>? Completed;

    public bool KeepsEscape(object? source) =>
        source is Visual visual && visual.GetSelfAndVisualAncestors().Any(ancestor => ancestor is KeyCaptureBox);

    public Control? Footer { get; }

    private ITextCatalog Texts => _services.Texts;

    private Control Layout()
    {
        var layout = new Grid().SizedColumns($"{CategoryListWidth},Auto,*");
        var divider = new Border { Width = 1 }.Sized(Border.MarginProperty, m => new Thickness(m.SpacingLarge, 0))
            .Themed(Border.BackgroundProperty, Palette.Keys.Border);
        var main = Main();

        Grid.SetColumn(divider, 1);
        Grid.SetColumn(main, 2);
        layout.Children.Add(CategoryList());
        layout.Children.Add(divider);
        layout.Children.Add(main);

        return layout;
    }

    private Control CategoryList()
    {
        var stack = new StackPanel { Spacing = 2 };

        for (var i = 0; i < _categories.Count; i++)
        {
            var category = _categories[i];

            if (category is ModuleShortcutCategory && (i == 0 || _categories[i - 1] is not ModuleShortcutCategory))
                stack.Children.Add(Caption(Texts["shortcuts.editor.modules"]));
            if (category is MenuShortcutCategory && (i == 0 || _categories[i - 1] is not MenuShortcutCategory))
                stack.Children.Add(Caption(Texts["shortcuts.editor.menus"]));

            var index = i;
            var count = _draft.Entries.Count(category.Contains);
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            var title = new TextBlock
            {
                Text = category.Title,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var number = new TextBlock
            {
                Text = count.ToString(System.Globalization.CultureInfo.CurrentCulture),
                VerticalAlignment = VerticalAlignment.Center,
            }
                .Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall)
                .Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0))
                .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

            Grid.SetColumn(number, 1);
            row.Children.Add(title);
            row.Children.Add(number);

            var button = new Button
            {
                Content = row,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                BorderThickness = default,
            }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, 6)).Sized(Button.MinHeightProperty, m => m.TargetHeight);

            button.Classes.Add("ribbon");
            button.Click += (_, _) => SelectCategory(index);
            _categoryButtons.Add(button);
            stack.Children.Add(button);
        }

        return new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = stack,
        };
    }

    private Control Main()
    {
        _heading.Sized(TextBlock.FontSizeProperty, m => m.FontSizeHeading);
        _heading.FontWeight = FontWeight.SemiBold;
        _heading.Sized(TextBlock.MarginProperty, m => new Thickness(0, 0, 0, m.SpacingMedium));

        _search.PlaceholderText = Texts["shortcuts.editor.search"];
        _search.TextChanged += (_, _) => Refill();
        Avalonia.Automation.AutomationProperties.SetName(_search, Texts["shortcuts.editor.search"]);

        _byKey.Content = Icon("ui.keyboard");
        _byKey.Sized(ToggleButton.PaddingProperty, m => new Thickness(m.SpacingSmall, 0));
        _byKey.Margin = new Thickness(0, 2, 2, 2);
        _byKey.VerticalAlignment = VerticalAlignment.Stretch;
        _byKey.Background = Brushes.Transparent;
        _byKey.BorderThickness = new Thickness(0);
        _byKey.Sized(ToggleButton.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _byKey.Classes.Add("keySearch");
        ToolTip.SetTip(_byKey, Texts["shortcuts.editor.byKey"]);
        Avalonia.Automation.AutomationProperties.SetName(_byKey, Texts["shortcuts.editor.byKey"]);
        _byKey.IsCheckedChanged += (_, _) => ToggleKeySearch();
        _byKey.HorizontalAlignment = HorizontalAlignment.Right;
        _search.Sized(TextBox.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall, m.IconOf(34), m.SpacingSmall));

        var searchHost = new Panel { Children = { _search, _keySearch, _byKey } };
        var searchRow = new Grid();
        searchRow.Children.Add(searchHost);

        _list.Classes.Add("compact");
        _list.SelectionMode = SelectionMode.Single;
        _list.ItemTemplate = new FuncDataTemplate<ShortcutEntry>((entry, _) => entry is null ? new Border() : Row(entry), supportsRecycling: false);
        _list.SelectionChanged += (_, _) =>
        {
            if (_list.SelectedItem is ShortcutEntry entry && entry.Id != _selectedId)
            {
                _selectedId = entry.Id;
                ClearMessage();
                ShowDetail();
            }
        };

        _empty.Text = Texts["shortcuts.editor.none"];
        _empty.IsVisible = false;
        _empty.HorizontalAlignment = HorizontalAlignment.Center;
        _empty.Sized(TextBlock.MarginProperty, m => new Thickness(0, m.SpacingLarge * 2));
        _empty.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var listFrame = new RoundedFrame(new Panel { Children = { _list, _empty } }, m => m.RadiusSoft)
            .Sized(RoundedFrame.MarginProperty, m => new Thickness(0, m.SpacingMedium));

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto,Auto") };
        Place(grid, _heading, 0);
        Place(grid, searchRow, 1);
        Place(grid, listFrame, 2);
        Place(grid, Detail(), 3);
        _message.Sized(Border.MarginProperty, m => new Thickness(0, m.SpacingSmall, 0, 0));
        Place(grid, _message, 4);

        return grid;
    }

    private Control Detail()
    {
        _detailTitle.FontWeight = FontWeight.SemiBold;
        _detailTitle.Sized(TextBlock.FontSizeProperty, m => m.FontSize + 1);
        _detailTitle.TextTrimming = TextTrimming.CharacterEllipsis;
        _detailTrail.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _detailTrail.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        _factory.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall);
        _factory.VerticalAlignment = VerticalAlignment.Center;
        _factory.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        Quiet(_remove, Texts["shortcuts.editor.remove"], () =>
        {
            ClearMessage();
            if (_selectedId is { } id) _draft.Remove(id);
        });
        Quiet(_restore, Texts["shortcuts.editor.restore"], () =>
        {
            ClearMessage();
            if (_selectedId is { } id) _draft.RestoreDefault(id);
        });

        var captureRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        var actions = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall).Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
        actions.Children.Add(_remove);
        actions.Children.Add(_restore);
        Grid.SetColumn(actions, 1);
        captureRow.Children.Add(_capture);
        captureRow.Children.Add(actions);

        _messageText.TextWrapping = TextWrapping.Wrap;
        _messageText.VerticalAlignment = VerticalAlignment.Center;
        _messageText.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall + 1);

        Quiet(_keep, Texts["shortcuts.editor.keep"], ClearMessage);
        Quiet(_reassign, Texts["shortcuts.editor.reassign"], Reassign);
        _reassign.Classes.Add("dialogPrimary");

        var messageRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        var messageActions = new StackPanel { Orientation = Orientation.Horizontal }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall).Sized(StackPanel.MarginProperty, m => new Thickness(m.SpacingSmall, 0, 0, 0));
        messageActions.Children.Add(_keep);
        messageActions.Children.Add(_reassign);
        Grid.SetColumn(messageActions, 1);
        messageRow.Children.Add(_messageText);
        messageRow.Children.Add(messageActions);

        _message.Child = messageRow;
        _message.Sized(Border.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall));
        _message.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        _message.BorderThickness = new Thickness(1);
        _message.IsVisible = false;

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var names = new StackPanel { Spacing = 1, Children = { _detailTitle, _detailTrail } };
        Grid.SetColumn(_factory, 1);
        header.Children.Add(names);
        header.Children.Add(_factory);

        _detail.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _detail.Children.Add(header);
        _detail.Children.Add(Caption(Texts["shortcuts.editor.shortcut"]));
        _detail.Children.Add(captureRow);

        _detail.IsVisible = false;
        _detailHint.Text = Texts["shortcuts.editor.selectHint"];
        _detailHint.VerticalAlignment = VerticalAlignment.Center;
        _detailHint.HorizontalAlignment = HorizontalAlignment.Center;
        _detailHint.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        return new Border
        {
            BorderThickness = new Thickness(1),
            MinHeight = 150,
            Child = new Panel { Children = { _detail, _detailHint } },
        }
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingLarge, m.SpacingMedium))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceRaised)
         .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
    }

    private Control Row(ShortcutEntry entry)
    {
        var gesture = _draft.GestureOf(entry.Id);
        var conflicts = _draft.ConflictsOf(entry.Id);

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
        }.Sized(Grid.MarginProperty, m => new Thickness(m.SpacingSmall, 3));

        var icon = Icon(entry.Id);
        icon.Sized(Control.MarginProperty, m => new Thickness(0, 0, m.SpacingMedium, 0));

        var names = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        names.Children.Add(new TextBlock
        {
            Text = entry.Title,
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary));
        names.Children.Add(new TextBlock
        {
            Text = Trail(entry),
            TextTrimming = TextTrimming.CharacterEllipsis,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary));

        var marker = new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = conflicts.Count > 0 || _draft.IsCustomized(entry.Id),
        }.Sized(Border.MarginProperty, m => new Thickness(m.SpacingSmall, 0)).Themed(Border.BackgroundProperty, conflicts.Count > 0 ? Palette.Keys.Warning : "PulseAccent");

        ToolTip.SetTip(marker, conflicts.Count > 0
            ? Texts.Format("shortcuts.editor.conflictBadge", conflicts[0].Title)
            : Texts["shortcuts.editor.customized"]);

        var cap = Keycap(gesture);

        Grid.SetColumn(names, 1);
        Grid.SetColumn(marker, 2);
        Grid.SetColumn(cap, 3);
        grid.Children.Add(icon);
        grid.Children.Add(names);
        grid.Children.Add(marker);
        grid.Children.Add(cap);

        return grid;
    }

    private Control Keycap(string? gesture)
    {
        if (gesture is not { Length: > 0 })
            return new TextBlock
            {
                Text = "—",
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingMedium, 0)).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextDisabled);

        return new Border
        {
            BorderThickness = new Thickness(1, 1, 1, 2),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = _services.Notation.Display(gesture),
                FontWeight = FontWeight.Medium,
                HorizontalAlignment = HorizontalAlignment.Center,
            }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall + 1).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary).HoldsCode(),
        }.Sized(Border.MinWidthProperty, m => m.Scaled(28))
            .Sized(Border.PaddingProperty, m => new Thickness(m.SpacingSmall + 2, 2))
            .Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight))
            .Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken)
         .Themed(Border.BorderBrushProperty, Palette.Keys.Border);
    }

    private Control Icon(string id) =>
        _services.Icons.Find(id) is { } geometry
            ? new IconView(geometry, m => m.IconOf(RowIconSize)) { VerticalAlignment = VerticalAlignment.Center }
            : new Border().Sized(Border.HeightProperty, m => m.Scaled(RowIconSize)).Sized(Border.WidthProperty, m => m.Scaled(RowIconSize));

    private string Trail(ShortcutEntry entry)
    {
        var module = _services.Categories.ModuleTitle(entry.Module);
        return entry.Trail is { Length: > 0 } trail ? $"{module} · {trail}" : module;
    }

    private void SelectCategory(int index)
    {
        _category = index;
        for (var i = 0; i < _categoryButtons.Count; i++) _categoryButtons[i].Classes.Set("checked", i == _category);
        _heading.Text = _categories[_category].Title;
        Refill();
    }

    private void ToggleKeySearch()
    {
        var byKey = _byKey.IsChecked == true;
        _search.IsVisible = !byKey;
        _keySearch.IsVisible = byKey;
        _keyQuery = null;
        _keySearch.Show(null);
        if (byKey) _keySearch.Focus();
        else _search.Focus();
        Refill();
    }

    private void Refill()
    {
        var category = _categories[_category];
        var query = _search.Text;
        var byKey = _byKey.IsChecked == true;

        var visible = _draft.Entries
            .Where(category.Contains)
            .Where(entry => byKey
                ? _keyQuery is null || _services.Search.Matches(_draft.GestureOf(entry.Id), _keyQuery)
                : _services.Search.Matches(entry, _draft.GestureOf(entry.Id), query))
            .ToList();

        _list.ItemsSource = visible;
        _list.SelectedItem = visible.FirstOrDefault(entry => entry.Id == _selectedId);
        _empty.IsVisible = visible.Count == 0;
    }

    private void ShowDetail()
    {
        var entry = _draft.Entries.FirstOrDefault(candidate => candidate.Id == _selectedId);

        _detail.IsVisible = entry is not null;
        _detailHint.IsVisible = entry is null;
        if (entry is null) return;

        var gesture = _draft.GestureOf(entry.Id);

        _detailTitle.Text = entry.Title;
        _detailTrail.Text = Trail(entry);
        _factory.Text = entry.FactoryGesture is { Length: > 0 } factory
            ? Texts.Format("shortcuts.editor.factory", _services.Notation.Display(factory))
            : Texts["shortcuts.editor.factoryNone"];
        _capture.Show(gesture);
        _remove.IsEnabled = gesture is not null;
        _restore.IsEnabled = _draft.IsCustomized(entry.Id);

        if (!_message.IsVisible && _draft.ConflictsOf(entry.Id) is { Count: > 0 } conflicts)
            Warn(Texts.Format("shortcuts.editor.conflictExisting", _services.Notation.Display(gesture), Describe(conflicts)), offerReassign: false);
    }

    private void FocusList()
    {
        if (_list.ContainerFromIndex(Math.Max(0, _list.SelectedIndex)) is not { } row || !row.Focus()) _list.Focus();
    }

    private void Propose(GestureChord chord)
    {
        if (_selectedId is not { } id) return;

        var check = _draft.Check(id, chord);
        var shown = _services.Notation.Display(chord);

        switch (check.Problem)
        {
            case ChordProblem.NeedsModifier:
                Fail(Texts.Format("shortcuts.editor.needsModifier", shown));
                return;
            case ChordProblem.Reserved:
                Fail(Texts.Format("shortcuts.editor.reserved", shown));
                return;
        }

        if (check.Conflicts.Count > 0)
        {
            _pending = chord;
            Warn(Texts.Format("shortcuts.editor.conflict", shown, Describe(check.Conflicts)), offerReassign: true);
            return;
        }

        ClearMessage();
        _draft.Assign(id, chord, reassign: false);
        if (check.Shadowed.Count > 0)
            ShowMessage(Texts.Format("shortcuts.editor.shadows", shown, Describe(check.Shadowed)), Palette.Keys.Info, offerReassign: false);
        _capture.Focus();
    }

    private IReadOnlyList<PulseOffice.Platform.FileFilter> FileFilters =>
        [new PulseOffice.Platform.FileFilter(Texts["shortcuts.editor.fileType"], ["json"])];

    private async Task ExportAsync()
    {
        var text = _services.Files.Write(_draft.Customizations());
        await using var file = await _services.FileDialogs.SaveFileAsync(
            Texts["shortcuts.editor.export"], "shortcuts.json", FileFilters).ConfigureAwait(true);
        if (file is null) return;

        try
        {
            await using var stream = await file.OpenWrite(CancellationToken.None).ConfigureAwait(true);
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(text).ConfigureAwait(true);
            Warn(Texts.Format("shortcuts.editor.exported", file.Name), offerReassign: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Fail(Texts.Format("shortcuts.editor.fileFailed", file.Name));
        }
    }

    private async Task ImportAsync()
    {
        await using var file = await _services.FileDialogs.OpenFileAsync(Texts["shortcuts.editor.import"], FileFilters).ConfigureAwait(true);
        if (file is null) return;

        string text;
        try
        {
            await using var stream = await file.OpenRead(CancellationToken.None).ConfigureAwait(true);
            using var reader = new StreamReader(stream);
            text = await reader.ReadToEndAsync().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Fail(Texts.Format("shortcuts.editor.fileFailed", file.Name));
            return;
        }

        if (_services.Files.Read(text) is not { } customizations)
        {
            Fail(Texts.Format("shortcuts.editor.importInvalid", file.Name));
            return;
        }

        var applied = _draft.Load(customizations);
        var summary = Texts.Format("shortcuts.editor.imported", applied, customizations.Count);
        var clashing = _draft.Entries.Where(entry => customizations.ContainsKey(entry.Id) && _draft.ConflictsOf(entry.Id).Count > 0).ToList();
        Warn(clashing.Count == 0 ? summary : summary + " " + Texts.Format("shortcuts.editor.importConflicts", Describe(clashing)), offerReassign: false);
    }

    private async Task ObserveAsync(Task operation)
    {
        try
        {
            await operation.ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            Fail(Texts.Format("shortcuts.editor.fileFailed", exception.Message));
        }
    }

    private void Reassign()
    {
        if (_selectedId is { } id && _pending is { } chord)
        {
            ClearMessage();
            _draft.Assign(id, chord, reassign: true);
        }
    }

    private string Describe(IReadOnlyList<ShortcutEntry> entries) =>
        string.Join(", ", entries.Select(entry => $"«{entry.Title}» ({_services.Categories.ModuleTitle(entry.Module)})"));

    private void Fail(string text)
    {
        _pending = null;
        ShowMessage(text, Palette.Keys.Danger, offerReassign: false);
    }

    private void Warn(string text, bool offerReassign) => ShowMessage(text, Palette.Keys.Warning, offerReassign);

    private void ShowMessage(string text, string colour, bool offerReassign)
    {
        _messageText.Text = text;
        _messageText.Themed(TextBlock.ForegroundProperty, Palette.Keys.TextPrimary);
        _message.Themed(Border.BorderBrushProperty, colour);
        _message.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
        _reassign.IsVisible = offerReassign;
        _keep.IsVisible = offerReassign;
        _message.IsVisible = true;
    }

    private void ClearMessage()
    {
        _pending = null;
        _message.IsVisible = false;
    }

    private void Quiet(Button button, string label, Action run)
    {
        button.Content = label;
        button.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingMedium, m.SpacingSmall));
        button.Sized(Button.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
        button.VerticalAlignment = VerticalAlignment.Center;
        button.VerticalContentAlignment = VerticalAlignment.Center;
        button.Click += (_, _) => run();
    }

    private void Place(Grid grid, Control control, int row)
    {
        Grid.SetRow(control, row);
        grid.Children.Add(control);
    }

    private DialogChrome Chrome => _chrome ??= new DialogChrome(_services.Icons);

    private TextBlock Caption(string text) =>
        Chrome.Caption(text, m => new Thickness(0, m.SpacingSmall, 0, 2));
}
