using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Document.Slicers;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.UI.Controls.Slicers;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.Slicers;

public sealed class LedgerSlicerPanel : UserControl
{
    private const int MaximumColumns = 20;
    private const double SmallestButton = 0.4;
    private const double LargestButton = 5;

    private readonly LedgerDialogKit _kit;
    private readonly Action<Func<DataFilterObject, DataFilterObject>> _apply;
    private readonly StackPanel _rows;
    private DataFilterObject _content;

    public LedgerSlicerPanel(DataFilterObject content, LedgerDialogKit kit, ISlicerStyles styles, Action<Func<DataFilterObject, DataFilterObject>> apply)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _kit = kit ?? throw new ArgumentNullException(nameof(kit));
        ArgumentNullException.ThrowIfNull(styles);
        _apply = apply ?? throw new ArgumentNullException(nameof(apply));
        _rows = new StackPanel().Sized(StackPanel.SpacingProperty, m => m.SpacingSmall).Sized(StackPanel.MarginProperty, m => new Thickness(0, 0, m.SpacingSmall, 0));
        AutomationProperties.SetName(this, kit["panel.slicerOptions.title"]);

        Text("slicer.caption", content.Caption, caption => Set(known => known with { Caption = caption }));
        Check("slicer.showCaption", content.ShowCaption, on => Set(known => known with { ShowCaption = on }));
        var names = content is TimelineObject ? styles.TimelineNames : styles.SlicerNames;
        Choice("slicer.style", [.. names.Select(StyleLabel)], Math.Max(0, names.ToList().IndexOf(content.StyleName)), at => Set(known => known with { StyleName = names[at] }));
        if (content is SlicerObject slicer) Build(slicer);
        else if (content is TimelineObject timeline) Build(timeline);
        Content = _rows;
    }

    public bool Reflects(DataFilterObject content) => Settings(content).Equals(Settings(_content));

    private DataFilterObject Settings(DataFilterObject content) => content switch
    {
        SlicerObject slicer => slicer with { Items = [], FirstLine = 0 },
        TimelineObject timeline => timeline with { SelectedFirst = null, SelectedLast = null, Scroll = null },
        _ => content,
    };

    private void Build(SlicerObject slicer)
    {
        Number("slicer.columns", slicer.Columns, 1, MaximumColumns, 1, columns => Slicer(known => known with { Columns = (int)columns, FirstLine = 0 }));
        Number("slicer.buttonHeight", Math.Round(slicer.ButtonHeight.ToCentimeters(), 2), SmallestButton, LargestButton, 0.1, height => Slicer(known => known with { ButtonHeight = Twip.FromCentimeters(height) }));
        Choice("slicer.order", [_kit["slicer.order.ascending"], _kit["slicer.order.descending"]], slicer.SortDescending ? 1 : 0, at => Slicer(known => known with { SortDescending = at == 1 }));
        Check("slicer.multiSelect", slicer.MultiSelect, on => Slicer(known => known with { MultiSelect = on }));
        Check("slicer.hideEmpty", slicer.HideItemsWithoutData, on => Slicer(known => known with { HideItemsWithoutData = on }));
        Check("slicer.dimEmpty", slicer.DimItemsWithoutData, on => Slicer(known => known with { DimItemsWithoutData = on }));
        Check("slicer.emptyLast", slicer.ItemsWithoutDataLast, on => Slicer(known => known with { ItemsWithoutDataLast = on }));
    }

    private void Build(TimelineObject timeline)
    {
        var levels = Enum.GetValues<TimelineLevel>();
        Choice("slicer.level", [.. levels.Select(level => _kit["slicer.level." + level])], Array.IndexOf(levels, timeline.Level), at => Timeline(known => known with { Level = levels[at] }));
        Check("slicer.showSelection", timeline.ShowSelection, on => Timeline(known => known with { ShowSelection = on }));
        Check("slicer.showLevels", timeline.ShowLevels, on => Timeline(known => known with { ShowLevels = on }));
        Check("slicer.showScrollbar", timeline.ShowScrollbar, on => Timeline(known => known with { ShowScrollbar = on }));
    }

    private string StyleLabel(string name) => _kit.Texts.Format(
        name.Contains("Dark", StringComparison.Ordinal) ? "slicer.style.dark" : "slicer.style.light", name[^1].ToString(CultureInfo.InvariantCulture));

    private void Slicer(Func<SlicerObject, SlicerObject> change) => Set(known => known is SlicerObject slicer ? change(slicer) : known);

    private void Timeline(Func<TimelineObject, TimelineObject> change) => Set(known => known is TimelineObject timeline ? change(timeline) : known);

    private void Set(Func<DataFilterObject, DataFilterObject> change)
    {
        _content = change(_content);
        _apply(change);
    }

    private void Text(string key, string initial, Action<string> changed)
    {
        var box = new TextBox { Text = initial };
        var known = initial;
        void Commit()
        {
            if (box.Text is not { } text || text == known) return;
            known = text;
            changed(text);
        }
        box.LostFocus += (_, _) => Commit();
        box.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Commit();
        };
        Row(key, box);
    }

    private void Number(string key, double initial, double minimum, double maximum, double step, Action<double> changed)
    {
        var box = new NumericUpDown { Value = (decimal)initial, Minimum = (decimal)minimum, Maximum = (decimal)maximum, Increment = (decimal)step, FormatString = step < 1 ? "0.##" : "0" };
        box.ValueChanged += (_, e) =>
        {
            if (e.NewValue is { } value) changed((double)value);
        };
        Row(key, box);
    }

    private void Choice(string key, IReadOnlyList<string> options, int initial, Action<int> changed)
    {
        var box = new ComboBox { ItemsSource = options, SelectedIndex = initial, HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch };
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0) changed(box.SelectedIndex);
        };
        Row(key, box);
    }

    private void Check(string key, bool initial, Action<bool> changed)
    {
        var box = _kit.Check(key, initial);
        box.IsCheckedChanged += (_, _) => changed(box.IsChecked == true);
        _rows.Children.Add(box);
    }

    private void Row(string key, Control editor)
    {
        AutomationProperties.SetName(editor, _kit[key]);
        _rows.Children.Add(_kit.Caption(key));
        _rows.Children.Add(editor);
    }
}
