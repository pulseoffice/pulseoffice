using PulseOffice.Foundation.Text;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.VisualTree;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Lists;

public sealed class ChecklistItem(string name, bool isChecked)
{
    public string Name { get; } = name;

    public bool IsChecked { get; set; } = isChecked;
}

public sealed class ChecklistModel
{
    private readonly SearchFolding _folding = new();

    private readonly List<ChecklistItem> _items;

    public ChecklistModel(IEnumerable<string> options, IEnumerable<string> checkedOptions)
    {
        ArgumentNullException.ThrowIfNull(options);
        var selected = new HashSet<string>(checkedOptions ?? [], StringComparer.Ordinal);
        _items = [.. options.Select(option => new ChecklistItem(option, selected.Contains(option)))];
        Visible = _items;
    }

    public IReadOnlyList<ChecklistItem> Items => _items;

    public IReadOnlyList<ChecklistItem> Visible { get; private set; }

    public string Query { get; private set; } = string.Empty;

    public int CheckedCount => _items.Count(item => item.IsChecked);

    public IReadOnlyList<string> Checked => [.. _items.Where(item => item.IsChecked).Select(item => item.Name)];

    public void Filter(string? query)
    {
        Query = (query ?? string.Empty).Trim();
        var wanted = _folding.Query(Query);
        Visible = Query.Length == 0
            ? _items
            : [.. _items.Where(item => wanted.Finds(item.Name))];
    }

    public void SetVisible(bool isChecked)
    {
        foreach (var item in Visible) item.IsChecked = isChecked;
    }
}

public sealed record ChecklistField(
    string Key, string Label, IReadOnlyList<string> Options, IReadOnlyCollection<string> Checked)
    : CustomFormField(Key, Label)
{
    public const int SearchThreshold = 8;

    public override FormFieldEditor Create(ITextCatalog texts)
    {
        var control = new ChecklistControl(new ChecklistModel(Options, Checked), texts);
        return new FormFieldEditor(control, () => control.Model.Checked) { Observe = touched => control.Changed += (_, _) => touched() };
    }
}

public sealed class ChecklistControl : UserControl
{
    private const double ListHeight = 240;
    private const double RowHeight = 32;

    private readonly ITextCatalog _texts;
    private readonly ListBox _list;
    private readonly TextBlock _count;
    private readonly TextBlock _empty;

    public ChecklistControl(ChecklistModel model, ITextCatalog texts)
    {
        Model = model ?? throw new ArgumentNullException(nameof(model));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));

        _list = new ListBox
        {
            ItemTemplate = new FuncDataTemplate<ChecklistItem?>((item, _) => item is null ? new Panel() : Row(item), supportsRecycling: false),
            Background = Avalonia.Media.Brushes.Transparent,
            BorderThickness = default,
            SelectionMode = SelectionMode.Single,
        };
        _list.Classes.Add("checklist");
        _list.AddHandler(KeyDownEvent, ToggleFocusedRow, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        _empty = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Text = texts["list.noMatch"],
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsVisible = false,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSize).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        _count = new TextBlock
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            TextAlignment = TextAlignment.Right,
            TextWrapping = TextWrapping.Wrap,
        }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall).Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);

        var toolbar = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*"),
        }
            .Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall)
            .Sized(Grid.MarginProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall / 2));
        toolbar.Children.Add(Quiet(texts["list.selectAll"], () => SetVisible(true)));
        var none = Quiet(texts["list.selectNone"], () => SetVisible(false));
        Grid.SetColumn(none, 1);
        toolbar.Children.Add(none);
        Grid.SetColumn(_count, 2);
        toolbar.Children.Add(_count);

        var layout = new DockPanel();

        if (model.Items.Count > ChecklistField.SearchThreshold)
        {
            var search = new TextBox
            {
                PlaceholderText = texts["list.search"],
            }.Sized(TextBox.MarginProperty, m => new Thickness(m.SpacingSmall, m.SpacingSmall, m.SpacingSmall, 0));
            Avalonia.Automation.AutomationProperties.SetName(search, texts["list.search"]);
            search.TextChanged += (_, _) =>
            {
                Model.Filter(search.Text);
                Show();
            };
            DockPanel.SetDock(search, Dock.Top);
            layout.Children.Add(search);
        }

        var divider = new Border { Height = 1 }.Themed(Border.BackgroundProperty, Palette.Keys.Border);
        DockPanel.SetDock(toolbar, Dock.Top);
        DockPanel.SetDock(divider, Dock.Top);
        layout.Children.Add(toolbar);
        layout.Children.Add(divider);
        layout.Children.Add(new Panel
        {
            ClipToBounds = true,
            VerticalAlignment = VerticalAlignment.Top,
            Children = { _list, _empty },
        }.Sized(Panel.MaxHeightProperty, m => Math.Min(ListHeight, Math.Max(1, model.Items.Count) * RowHeight + m.SpacingMedium)));

        Content = new Border
        {
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Child = layout,
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft)).Themed(Border.BorderBrushProperty, Palette.Keys.Border)
         .Themed(Border.BackgroundProperty, Palette.Keys.Surface);

        Show();
    }

    public ChecklistModel Model { get; }

    public event EventHandler? Changed;

    public int RealizedRows => _list.GetRealizedContainers().Count();

    public bool ToggleSelected() => _list.SelectedItem is ChecklistItem item && Toggle(item);

    private bool Toggle(ChecklistItem item)
    {
        if (_list.ContainerFromItem(item) is { } container && container.FindDescendantOfType<CheckBox>() is { } box)
        {
            box.IsChecked = box.IsChecked != true;
            return true;
        }
        item.IsChecked = !item.IsChecked;
        Count();
        return true;
    }

    private void ToggleFocusedRow(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Space || e.KeyModifiers != KeyModifiers.None || e.Source is TextBox or CheckBox) return;
        var focused = (e.Source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true);
        e.Handled = focused is not null && _list.ItemFromContainer(focused) is ChecklistItem item ? Toggle(item) : ToggleSelected();
    }

    private void SetVisible(bool isChecked)
    {
        Model.SetVisible(isChecked);
        Show();
    }

    private void Show()
    {
        _list.ItemsSource = Model.Visible.ToList();
        _empty.IsVisible = Model.Visible.Count == 0;
        Count();
    }

    private void Count()
    {
        _count.Text = _texts.Format("list.checkedCount", Model.CheckedCount, Model.Items.Count);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private Control Row(ChecklistItem item)
    {
        var box = new CheckBox
        {
            Content = new TextBlock { Text = item.Name },
            IsChecked = item.IsChecked,
            MinHeight = 0,
        }.Sized(CheckBox.MarginProperty, m => new Thickness(m.SpacingSmall, 0));
        box.IsCheckedChanged += (_, _) =>
        {
            item.IsChecked = box.IsChecked == true;
            Count();
        };
        return box;
    }

    private Button Quiet(string text, Action run)
    {
        var button = new Button { Content = text }.Sized(Button.FontSizeProperty, m => m.FontSizeSmall).Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, 2));
        button.Classes.Add("dialogQuiet");
        button.Click += (_, _) => run();
        return button;
    }
}
