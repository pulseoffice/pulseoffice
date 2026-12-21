using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Lists;

public interface IChoiceListPopup
{
    bool IsOpen { get; }

    bool HasFocusWithin => false;

    void Show(Control host, Rect anchor, IReadOnlyList<string> choices, string? current, Action<string> chosen, Action? closed = null);

    void Close();

    bool HandleKey(Key key);
}

public interface IChoiceListFilter
{
    IReadOnlyList<string> Filter(IReadOnlyList<string> choices, string query);
}

public sealed class ContainsChoiceListFilter : IChoiceListFilter
{
    public IReadOnlyList<string> Filter(IReadOnlyList<string> choices, string query)
    {
        ArgumentNullException.ThrowIfNull(choices);
        var trimmed = query?.Trim() ?? string.Empty;
        if (trimmed.Length == 0) return choices;
        var starting = choices.Where(choice => choice.StartsWith(trimmed, StringComparison.CurrentCultureIgnoreCase));
        var containing = choices.Where(choice => !choice.StartsWith(trimmed, StringComparison.CurrentCultureIgnoreCase)
            && choice.Contains(trimmed, StringComparison.CurrentCultureIgnoreCase));
        return [.. starting, .. containing];
    }
}

public sealed class ChoiceListPopup(IChoiceListFilter? searchFilter = null, string? searchPlaceholder = null, bool acceptsTyped = false, bool takesKeyboard = false) : IChoiceListPopup
{
    private const double MaximumHeight = 260;
    private const double MinimumWidth = 140;

    private Popup? _popup;
    private ListBox? _list;
    private Action? _commit;
    private TextBox? _search;

    public TextBox? SearchBox => _search;

    public IReadOnlyList<string> Shown => _list?.ItemsSource as IReadOnlyList<string> ?? [];

    public bool IsOpen => _popup?.IsOpen == true;

    public bool HasFocusWithin => _popup?.Child?.IsKeyboardFocusWithin == true || _list?.IsPointerOver == true;

    public void Show(Control host, Rect anchor, IReadOnlyList<string> choices, string? current, Action<string> chosen, Action? closed = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(choices);
        ArgumentNullException.ThrowIfNull(chosen);
        Close();
        if (choices.Count == 0 && !(acceptsTyped && searchFilter is not null)) return;

        var list = new ListBox
        {
            ItemsSource = choices,
            SelectedIndex = choices.Count == 0 ? -1 : current is null ? 0 : Math.Max(0, IndexOf(choices, current)),
            MaxHeight = MaximumHeight,
            MinWidth = Math.Max(MinimumWidth, anchor.Width),
            Background = Brushes.Transparent,
        }.Sized(ListBox.FontSizeProperty, m => m.FontSize);
        list.Classes.Add("choiceList");
        var search = SearchBoxFor(list, choices);
        var typingOnly = choices.Count == 0;
        if (typingOnly && search is not null)
        {
            list.IsVisible = false;
            search.Margin = new Thickness(0);
            search.MinWidth = Math.Max(MinimumWidth, anchor.Width);
            search.MinHeight = Math.Min(anchor.Height, MaximumHeight);
        }

        var surface = new Border
        {
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            BoxShadow = BoxShadows.Parse("0 8 22 -6 #40101828"),
            Child = search is null ? list : new DockPanel { Children = { search, list } },
        }.Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusSoft));
        surface.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceOverlay);
        surface.Themed(Border.BorderBrushProperty, Palette.Keys.Border);

        if (takesKeyboard)
        {
            list.Focusable = true;
            list.AddHandler(InputElement.KeyDownEvent, (_, e) => e.Handled |= e.KeyModifiers == KeyModifiers.None && HandleKey(e.Key), Avalonia.Interactivity.RoutingStrategies.Tunnel);
        }

        var popup = new Popup
        {
            PlacementTarget = host,
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = typingOnly
                ? Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.TopLeft
                : Avalonia.Controls.Primitives.PopupPositioning.PopupAnchor.BottomLeft,
            PlacementGravity = Avalonia.Controls.Primitives.PopupPositioning.PopupGravity.BottomRight,
            PlacementRect = anchor,
            IsLightDismissEnabled = true,
            Child = surface,
        };

        void Commit()
        {
            if ((typingOnly ? search?.Text?.Trim() : list.SelectedItem as string ?? Typed(search)) is not { } value) return;
            Close();
            chosen(value);
        }

        list.Tapped += (_, _) => Commit();
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_popup, popup))
            {
                _popup = null;
                _list = null;
                _commit = null;
                _search = null;
            }
            ((ISetLogicalParent)popup).SetParent(null);
            closed?.Invoke();
        };

        ((ISetLogicalParent)popup).SetParent(host);
        _popup = popup;
        _list = list;
        _commit = Commit;
        _search = search;
        popup.IsOpen = true;
        if (list.SelectedItem is { } selected) list.ScrollIntoView(selected);
        search?.Focus();
        if (takesKeyboard) list.Focus();
    }

    private TextBox? SearchBoxFor(ListBox list, IReadOnlyList<string> choices)
    {
        if (searchFilter is not { } filter) return null;
        var box = new TextBox
        {
            PlaceholderText = searchPlaceholder,
            Margin = new Thickness(0, 0, 0, 2),
        }.Sized(TextBox.FontSizeProperty, m => m.FontSize);
        DockPanel.SetDock(box, Dock.Top);
        if (searchPlaceholder is not null) Avalonia.Automation.AutomationProperties.SetName(box, searchPlaceholder);
        box.TextChanged += (_, _) =>
        {
            var shown = filter.Filter(choices, box.Text ?? string.Empty);
            list.ItemsSource = shown;
            list.SelectedIndex = acceptsTyped ? IndexOf(shown, (box.Text ?? string.Empty).Trim()) : shown.Count > 0 ? 0 : -1;
        };
        box.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Home or Key.End || e.KeyModifiers != KeyModifiers.None) return;
            if (HandleKey(e.Key)) e.Handled = true;
        };
        return box;
    }

    private string? Typed(TextBox? search) =>
        acceptsTyped && search?.Text?.Trim() is { Length: > 0 } typed ? typed : null;

    public void Close()
    {
        if (_popup is { } popup) popup.IsOpen = false;
    }

    public bool HandleKey(Key key)
    {
        if (!IsOpen || _list is not { } list) return false;

        switch (key)
        {
            case Key.Down:
                list.SelectedIndex = Math.Min(list.SelectedIndex + 1, list.ItemCount - 1);
                break;
            case Key.Up:
                list.SelectedIndex = Math.Max(list.SelectedIndex - 1, 0);
                break;
            case Key.PageDown:
                list.SelectedIndex = Math.Min(list.SelectedIndex + 8, list.ItemCount - 1);
                break;
            case Key.PageUp:
                list.SelectedIndex = Math.Max(list.SelectedIndex - 8, 0);
                break;
            case Key.Home:
                list.SelectedIndex = 0;
                break;
            case Key.End:
                list.SelectedIndex = list.ItemCount - 1;
                break;
            case Key.Enter or Key.Tab:
                _commit?.Invoke();
                return true;
            case Key.Escape:
                Close();
                return true;
            default:
                return false;
        }

        if (list.SelectedItem is { } selected) list.ScrollIntoView(selected);
        return true;
    }

    private int IndexOf(IReadOnlyList<string> choices, string value)
    {
        for (var index = 0; index < choices.Count; index++)
            if (string.Equals(choices[index], value, StringComparison.CurrentCultureIgnoreCase)) return index;
        return -1;
    }
}
