using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace PulseOffice.UI.Controls.Tabs;

public sealed class NarrowPageChooser : Panel
{
    private readonly PageTabStrip _tabs;
    private readonly ComboBox _list;
    private bool _syncing;

    public NarrowPageChooser(PageTabStrip tabs)
    {
        _tabs = tabs ?? throw new ArgumentNullException(nameof(tabs));
        _list = new ComboBox
        {
            ItemsSource = tabs.Titles.ToList(),
            SelectedIndex = tabs.Selected,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinWidth = 0,
            IsVisible = false,
        };
        Avalonia.Automation.AutomationProperties.SetName(_list, Avalonia.Automation.AutomationProperties.GetName(tabs));
        _list.SelectionChanged += (_, _) =>
        {
            if (_syncing || _list.SelectedIndex < 0) return;
            _syncing = true;
            _tabs.Select(_list.SelectedIndex);
            _syncing = false;
        };
        _tabs.SelectionChanged += (_, index) =>
        {
            if (_syncing) return;
            _syncing = true;
            _list.SelectedIndex = index;
            _syncing = false;
        };
        Children.Add(_tabs);
        Children.Add(_list);
    }

    public bool ShowsList => _list.IsVisible;

    protected override Size MeasureOverride(Size availableSize)
    {
        var narrow = double.IsFinite(availableSize.Width) && _tabs.NaturalWidth > availableSize.Width;
        _tabs.IsVisible = !narrow;
        _list.IsVisible = narrow;
        return base.MeasureOverride(availableSize);
    }
}
