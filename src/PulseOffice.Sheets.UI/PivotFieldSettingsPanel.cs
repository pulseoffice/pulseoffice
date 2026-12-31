using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Sheets.UI.DataDialogs;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI;

public sealed class PivotFieldSettingsPanel : UserControl
{
    private static readonly ValueDisplayMode[] DisplayModes = Enum.GetValues<ValueDisplayMode>();
    private static readonly DateGrouping[] Groupings = Enum.GetValues<DateGrouping>();
    private static readonly PivotLayout[] Layouts = Enum.GetValues<PivotLayout>();
    private static readonly HashSet<ValueDisplayMode> BasedModes =
    [
        ValueDisplayMode.DifferenceFrom, ValueDisplayMode.PercentDifferenceFrom, ValueDisplayMode.RunningTotal,
        ValueDisplayMode.PercentRunningTotal, ValueDisplayMode.PercentOfParent,
    ];
    private static readonly HashSet<ValueDisplayMode> ItemModes =
    [
        ValueDisplayMode.DifferenceFrom, ValueDisplayMode.PercentDifferenceFrom,
    ];

    private readonly PivotLayoutModel _model;
    private readonly LedgerDialogKit _kit;
    private readonly IPivotPreviewer _previewer;
    private readonly ComboBox _field = new ComboBox().Sized(ComboBox.MinWidthProperty, m => m.Scaled(220));
    private readonly StackPanel _editor = new();
    private readonly List<int> _choices = [];
    private string _signature = string.Empty;
    private bool _filling;
    private readonly PulseOffice.UI.Controls.Text.FittedTextTemplates _fitted = new();

    public PivotFieldSettingsPanel(PivotLayoutModel model, LedgerDialogKit kit, IPivotPreviewer previewer)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        _field.ItemTemplate = _fitted.Trimmed;
        _kit = kit ?? throw new ArgumentNullException(nameof(kit));
        _previewer = previewer ?? throw new ArgumentNullException(nameof(previewer));
        _editor.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        AutomationProperties.SetName(_field, kit["pivot.settings.field"]);
        _field.SelectionChanged += (_, _) =>
        {
            if (_filling) return;
            _signature = string.Empty;
            Refresh();
        };

        var options = TableOptions();
        var fieldColumn = new StackPanel
        {
            Children = { kit.Caption("pivot.settings.title"), Row("pivot.settings.field", _field), _editor },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        _field.MinWidth = 0;
        Content = new StackPanel { Children = { fieldColumn, options } }.Sized(StackPanel.SpacingProperty, m => m.SpacingLarge);

        _model.Changed += (_, _) => Refresh();
        Refresh();
    }

    public int? SelectedColumn => _field.SelectedIndex is var index and >= 0 && index < _choices.Count ? _choices[index] : null;

    public ComboBox FieldChoice => _field;

    public void Select(int column)
    {
        var index = _choices.IndexOf(column);
        if (index >= 0) _field.SelectedIndex = index;
    }

    private void Refresh()
    {
        var selected = SelectedColumn;
        var used = _model.Areas.SelectMany(area => _model.In(area)).ToList();
        _filling = true;
        _choices.Clear();
        _choices.AddRange(used);
        _field.ItemsSource = used.Select(column => _kit.Texts.Format("pivot.settings.fieldInArea",
            _model.NameOf(column), _kit["pivot.zone." + Camel(_model.AreaOf(column).ToString())])).ToList();
        _field.SelectedIndex = selected is { } kept && used.Contains(kept) ? used.IndexOf(kept) : used.Count > 0 ? 0 : -1;
        _filling = false;

        var signature = Signature();
        if (signature == _signature) return;
        _signature = signature;
        BuildEditor();
    }

    private string Signature()
    {
        var values = string.Join(",", _model.In(PivotArea.Value));
        var rowsAndColumns = string.Join(",", _model.In(PivotArea.Row).Concat(_model.In(PivotArea.Column)));
        if (SelectedColumn is not { } column) return "none|" + values;
        var field = _model.SettingsOf(column);
        return string.Join("|", column, _model.AreaOf(column), values, rowsAndColumns, field.DateGrouping,
            field.NumericGroupInterval?.ToString(CultureInfo.InvariantCulture), field.TopFilter?.Count, field.GroupBounds);
    }

    private void BuildEditor()
    {
        _editor.Children.Clear();
        if (SelectedColumn is not { } column)
        {
            _editor.Children.Add(_kit.Note(_kit["pivot.settings.none"]));
            return;
        }

        var field = _model.SettingsOf(column);
        if (_model.AreaOf(column) == PivotArea.Value)
        {
            BuildValueEditor(column, field);
            return;
        }

        BuildGrouping(column, field);
        if (_model.AreaOf(column) is PivotArea.Row or PivotArea.Column) BuildSorting(column, field);
        BuildItems(column, field);
    }

    private void BuildValueEditor(int column, PivotField field)
    {
        var mode = Choice("pivot.settings.showAs", DisplayModes.Select(item => _kit["pivot.showAs." + Camel(item.ToString())]), Array.IndexOf(DisplayModes, field.DisplayMode));
        var baseColumns = _model.In(PivotArea.Row).Concat(_model.In(PivotArea.Column)).Where(index => !_model.IsCalculated(index)).ToList();
        var bases = baseColumns.Select(_model.NameOf).ToList();
        var baseField = Choice("pivot.settings.baseField", bases, Math.Max(0, bases.IndexOf(field.BaseField ?? string.Empty)));
        var baseItem = Choice("pivot.settings.baseItem", [], 0);
        var itemKeys = new List<string>();

        void FillBaseItems(PivotField current)
        {
            itemKeys.Clear();
            var labels = new List<string> { _kit["pivot.baseItem.previous"], _kit["pivot.baseItem.next"] };
            var chosenBase = baseField.Box.SelectedIndex;
            if (chosenBase >= 0 && chosenBase < baseColumns.Count)
            {
                var source = _model.SettingsOf(baseColumns[chosenBase]);
                foreach (var key in _previewer.Items(source).Take(MaximumItems))
                {
                    itemKeys.Add(key);
                    labels.Add(key.Length == 0 ? _kit["pivot.blank"] : _previewer.ItemLabel(source, key));
                }
            }

            var selected = current.BaseItem.Kind switch
            {
                PivotBaseItemKind.Next => 1,
                PivotBaseItemKind.Named => itemKeys.IndexOf(current.BaseItem.Key ?? string.Empty) is var at and >= 0 ? 2 + at : 0,
                _ => 0,
            };
            _filling = true;
            baseItem.Box.ItemsSource = labels;
            baseItem.Box.SelectedIndex = selected;
            _filling = false;
            baseItem.Box.IsEnabled = ItemModes.Contains(current.DisplayMode) && bases.Count > 0;
        }

        PivotBaseItem ChosenBaseItem() => baseItem.Box.SelectedIndex switch
        {
            1 => PivotBaseItem.Next,
            var index and >= 2 when index - 2 < itemKeys.Count => PivotBaseItem.Named(itemKeys[index - 2]),
            _ => PivotBaseItem.Previous,
        };

        baseField.Box.IsEnabled = BasedModes.Contains(field.DisplayMode) && bases.Count > 0;
        FillBaseItems(field);
        mode.Box.SelectionChanged += (_, _) =>
        {
            if (mode.Box.SelectedIndex < 0) return;
            var chosen = DisplayModes[mode.Box.SelectedIndex];
            baseField.Box.IsEnabled = BasedModes.Contains(chosen) && bases.Count > 0;
            baseItem.Box.IsEnabled = ItemModes.Contains(chosen) && bases.Count > 0;
            _model.Configure(column, current => current with
            {
                DisplayMode = chosen,
                BaseField = BasedModes.Contains(chosen) && baseField.Box.SelectedIndex >= 0 && bases.Count > 0 ? bases[baseField.Box.SelectedIndex] : null,
                BaseItem = ItemModes.Contains(chosen) ? ChosenBaseItem() : PivotBaseItem.Previous,
            });
        };
        baseField.Box.SelectionChanged += (_, _) =>
        {
            if (baseField.Box.SelectedIndex < 0 || bases.Count == 0) return;
            _model.Configure(column, current => current with { BaseField = bases[baseField.Box.SelectedIndex], BaseItem = PivotBaseItem.Previous });
            FillBaseItems(_model.SettingsOf(column));
        };
        baseItem.Box.SelectionChanged += (_, _) =>
        {
            if (_filling || baseItem.Box.SelectedIndex < 0) return;
            _model.Configure(column, current => current with { BaseItem = ChosenBaseItem() });
        };

        if (field.IsCalculated) BuildCalculation(column, field);

        var format = Text("pivot.settings.numberFormat", field.NumberFormat, text =>
            _model.Configure(column, current => current with { NumberFormat = string.IsNullOrWhiteSpace(text) ? null : text.Trim() }));
        _editor.Children.Add(mode.Row);
        _editor.Children.Add(baseField.Row);
        _editor.Children.Add(baseItem.Row);
        _editor.Children.Add(format);
    }

    private void BuildCalculation(int column, PivotField field)
    {
        var problem = _kit.Note().Themed(TextBlock.ForegroundProperty, Palette.Keys.Danger);
        problem.IsVisible = false;
        CalculationProblem = problem;
        void Report(string? key)
        {
            problem.Text = key is null ? string.Empty : _kit[key];
            problem.IsVisible = key is not null;
        }

        _editor.Children.Add(Text("pivot.calculated.name", field.SourceName, text =>
        {
            var name = text.Trim();
            if (name.Length == 0 || _model.NameTaken(name, column))
            {
                Report("pivot.calculated.badName");
                return;
            }
            Report(null);
            _model.Configure(column, current => current with { SourceName = name });
        }));
        _editor.Children.Add(Text("pivot.calculated.formula", field.Formula, text =>
        {
            var formula = text.Trim();
            if (formula.Length == 0 || !_previewer.IsFormulaValid(formula))
            {
                Report("pivot.calculated.badFormula");
                return;
            }
            Report(null);
            _model.Configure(column, current => current with { Formula = formula.StartsWith('=') ? formula : "=" + formula });
        }));
        _editor.Children.Add(problem);
    }

    public TextBlock? CalculationProblem { get; private set; }

    private void BuildGrouping(int column, PivotField field)
    {
        var grouping = Choice("pivot.settings.group", Groupings.Select(item => _kit["pivot.group." + Camel(item.ToString())]), Array.IndexOf(Groupings, field.DateGrouping));
        grouping.Box.SelectionChanged += (_, _) =>
        {
            if (grouping.Box.SelectedIndex < 0) return;
            var chosen = Groupings[grouping.Box.SelectedIndex];
            _model.Configure(column, current => current with
            {
                DateGrouping = chosen,
                DatePartOnly = chosen != DateGrouping.None && current.DatePartOnly,
                NumericGroupInterval = chosen == DateGrouping.None ? current.NumericGroupInterval : null,
                GroupBounds = chosen == current.DateGrouping ? current.GroupBounds : null,
                ExcludedValues = [],
            });
        };
        var interval = Text("pivot.settings.interval", field.NumericGroupInterval?.ToString(CultureInfo.CurrentCulture), text =>
        {
            double? size = double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed) && parsed > 0 ? parsed : null;
            _model.Configure(column, current => current with
            {
                NumericGroupInterval = size,
                DateGrouping = size is null ? current.DateGrouping : DateGrouping.None,
                GroupBounds = size is null || current.DateGrouping != DateGrouping.None ? null : current.GroupBounds,
                ExcludedValues = size == current.NumericGroupInterval ? current.ExcludedValues : [],
            });
        });
        _editor.Children.Add(grouping.Row);
        _editor.Children.Add(interval);
        if (field.NumericGroupInterval is null) return;
        _editor.Children.Add(Bound("pivot.settings.groupStart", field.GroupBounds?.Start, (bounds, value) => bounds with { Start = value }));
        _editor.Children.Add(Bound("pivot.settings.groupEnd", field.GroupBounds?.End, (bounds, value) => bounds with { End = value }));

        Control Bound(string key, double? shown, Func<PivotGroupBounds, double?, PivotGroupBounds> change) =>
            Text(key, shown?.ToString(CultureInfo.CurrentCulture), text =>
            {
                double? value = double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed) && double.IsFinite(parsed) ? parsed : null;
                _model.Configure(column, current =>
                {
                    var bounds = change(current.GroupBounds ?? new PivotGroupBounds(null, null), value);
                    return current with
                    {
                        GroupBounds = bounds is { Start: null, End: null } ? null : bounds,
                        ExcludedValues = bounds == current.GroupBounds ? current.ExcludedValues : [],
                    };
                });
            });
    }

    private void BuildSorting(int column, PivotField field)
    {
        var values = _model.In(PivotArea.Value).Select(_model.NameOf).ToList();
        var sorts = new List<string> { _kit["pivot.sort.labelAscending"], _kit["pivot.sort.labelDescending"] };
        foreach (var value in values)
        {
            sorts.Add(_kit.Texts.Format("pivot.sort.valueAscending", value));
            sorts.Add(_kit.Texts.Format("pivot.sort.valueDescending", value));
        }

        var current = field.SortByValue is { } byValue && byValue >= 0 && byValue < values.Count
            ? 2 + byValue * 2 + (field.SortDescending ? 1 : 0)
            : field.SortDescending ? 1 : 0;
        var sort = Choice("pivot.settings.sort", sorts, current);
        sort.Box.SelectionChanged += (_, _) =>
        {
            var index = sort.Box.SelectedIndex;
            if (index < 0) return;
            _model.Configure(column, settings => settings with
            {
                SortByValue = index < 2 ? null : (index - 2) / 2,
                SortDescending = index % 2 == 1,
            });
        };
        _editor.Children.Add(sort.Row);

        var subtotals = _kit.Check("pivot.settings.subtotals", field.ShowSubtotals);
        subtotals.IsCheckedChanged += (_, _) => _model.Configure(column, settings => settings with { ShowSubtotals = subtotals.IsChecked == true });
        _editor.Children.Add(subtotals);

        if (values.Count == 0) return;
        var top = field.TopFilter;
        var count = Text("pivot.settings.topCount", top is { Count: > 0 } ? top.Count.ToString(CultureInfo.CurrentCulture) : string.Empty, text =>
            _model.Configure(column, settings => settings with
            {
                TopFilter = int.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var n) && n > 0
                    ? new PivotTopFilter(n, settings.TopFilter?.ValueField ?? 0, settings.TopFilter?.FromBottom ?? false)
                    : null,
            }));
        var direction = Choice("pivot.settings.topDirection", [_kit["pivot.top.top"], _kit["pivot.top.bottom"]], top?.FromBottom == true ? 1 : 0);
        var by = Choice("pivot.settings.topBy", values, Math.Clamp(top?.ValueField ?? 0, 0, values.Count - 1));
        direction.Box.IsEnabled = by.Box.IsEnabled = top is { Count: > 0 };
        void Retop() => _model.Configure(column, settings => settings.TopFilter is { } filter
            ? settings with { TopFilter = filter with { FromBottom = direction.Box.SelectedIndex == 1, ValueField = Math.Max(0, by.Box.SelectedIndex) } }
            : settings);
        direction.Box.SelectionChanged += (_, _) => Retop();
        by.Box.SelectionChanged += (_, _) => Retop();
        _editor.Children.Add(count);
        _editor.Children.Add(direction.Row);
        _editor.Children.Add(by.Row);
        BuildItemFilters(column, field, values);
    }

    private static readonly PivotLabelFilterKind[] LabelKinds = Enum.GetValues<PivotLabelFilterKind>();
    private static readonly PivotValueFilterKind[] ValueKinds = Enum.GetValues<PivotValueFilterKind>();

    private void BuildItemFilters(int column, PivotField field, IReadOnlyList<string> values)
    {
        var labelKind = Choice("pivot.settings.labelFilter",
            LabelKinds.Select(kind => _kit["pivot.filter." + Camel(kind.ToString())]).Prepend(_kit["pivot.filter.none"]),
            field.LabelFilter is { } label ? Array.IndexOf(LabelKinds, label.Kind) + 1 : 0);
        var labelValue = new TextBox { Text = field.LabelFilter?.Value ?? string.Empty };
        var labelSecond = new TextBox { Text = field.LabelFilter?.Second ?? string.Empty };
        AutomationProperties.SetName(labelValue, _kit["pivot.settings.filterValue"]);
        AutomationProperties.SetName(labelSecond, _kit["pivot.settings.filterSecond"]);
        void Relabel() => _model.Configure(column, settings => settings with
        {
            LabelFilter = labelKind.Box.SelectedIndex <= 0 ? null
                : new PivotLabelFilter(LabelKinds[labelKind.Box.SelectedIndex - 1], labelValue.Text ?? string.Empty,
                    LabelKinds[labelKind.Box.SelectedIndex - 1] is PivotLabelFilterKind.Between or PivotLabelFilterKind.NotBetween ? labelSecond.Text ?? string.Empty : null),
        });
        labelKind.Box.SelectionChanged += (_, _) => Relabel();
        Committed(labelValue, Relabel);
        Committed(labelSecond, Relabel);
        _editor.Children.Add(labelKind.Row);
        _editor.Children.Add(Row("pivot.settings.filterValue", labelValue));
        _editor.Children.Add(Row("pivot.settings.filterSecond", labelSecond));

        var valueKind = Choice("pivot.settings.valueFilter",
            ValueKinds.Select(kind => _kit["pivot.filter." + Camel(kind.ToString())]).Prepend(_kit["pivot.filter.none"]),
            field.ValueFilter is { } byValue ? Array.IndexOf(ValueKinds, byValue.Kind) + 1 : 0);
        var valueBy = Choice("pivot.settings.valueBy", values, Math.Clamp(field.ValueFilter?.ValueField ?? 0, 0, values.Count - 1));
        var valueFirst = new TextBox { Text = field.ValueFilter?.Value.ToString(CultureInfo.CurrentCulture) ?? string.Empty };
        var valueSecond = new TextBox { Text = field.ValueFilter?.Second?.ToString(CultureInfo.CurrentCulture) ?? string.Empty };
        AutomationProperties.SetName(valueFirst, _kit["pivot.settings.filterValue"]);
        AutomationProperties.SetName(valueSecond, _kit["pivot.settings.filterSecond"]);
        void Revalue() => _model.Configure(column, settings => settings with
        {
            ValueFilter = valueKind.Box.SelectedIndex > 0
                && double.TryParse(valueFirst.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var first)
                ? new PivotValueFilter(ValueKinds[valueKind.Box.SelectedIndex - 1], Math.Max(0, valueBy.Box.SelectedIndex), first,
                    double.TryParse(valueSecond.Text, NumberStyles.Float, CultureInfo.CurrentCulture, out var second) ? second : null)
                : null,
        });
        valueKind.Box.SelectionChanged += (_, _) => Revalue();
        valueBy.Box.SelectionChanged += (_, _) => Revalue();
        Committed(valueFirst, Revalue);
        Committed(valueSecond, Revalue);
        _editor.Children.Add(valueKind.Row);
        _editor.Children.Add(valueBy.Row);
        _editor.Children.Add(Row("pivot.settings.filterValue", valueFirst));
        _editor.Children.Add(Row("pivot.settings.filterSecond", valueSecond));
    }

    private void Committed(TextBox box, Action commit)
    {
        var committed = box.Text;
        void Commit()
        {
            if (box.Text == committed) return;
            committed = box.Text;
            commit();
        }

        box.LostFocus += (_, _) => Commit();
        box.AddHandler(InputElement.KeyDownEvent, (_, args) =>
        {
            if (args.Key != Key.Enter) return;
            Commit();
            args.Handled = true;
        }, RoutingStrategies.Tunnel);
    }

    private void BuildItems(int column, PivotField field)
    {
        var items = _previewer.Items(field);
        if (items.Count == 0) return;
        var list = new StackPanel { Spacing = 0 };
        foreach (var item in items.Take(MaximumItems))
        {
            var key = item;
            var box = new CheckBox { Content = key.Length == 0 ? _kit["pivot.blank"] : _previewer.ItemLabel(field, key), IsChecked = !field.ExcludedValues.Contains(key) };
            box.IsCheckedChanged += (_, _) => _model.Configure(column, settings => settings with
            {
                ExcludedValues = box.IsChecked == true
                    ? [.. settings.ExcludedValues.Where(excluded => excluded != key)]
                    : [.. settings.ExcludedValues.Append(key).Distinct(StringComparer.Ordinal)],
            });
            list.Children.Add(box);
        }

        _editor.Children.Add(_kit.Caption("pivot.settings.items"));
        AutomationProperties.SetName(list, _kit["pivot.settings.items"]);
        _editor.Children.Add(new PanelListFrame(new ScrollViewer { MaxHeight = 140, Content = list, Padding = new Thickness(6, 4) }));
    }

    private Control TableOptions()
    {
        var options = _model.Options;
        var layout = Choice("pivot.settings.layout", Layouts.Select(item => _kit["pivot.layout." + Camel(item.ToString())]), Array.IndexOf(Layouts, options.Layout));
        layout.Box.SelectionChanged += (_, _) =>
        {
            if (layout.Box.SelectedIndex >= 0) _model.Options = _model.Options with { Layout = Layouts[layout.Box.SelectedIndex] };
        };
        var rows = _kit.Check("pivot.settings.grandRows", options.GrandTotalRows);
        rows.IsCheckedChanged += (_, _) => _model.Options = _model.Options with { GrandTotalRows = rows.IsChecked == true };
        var columns = _kit.Check("pivot.settings.grandColumns", options.GrandTotalColumns);
        columns.IsCheckedChanged += (_, _) => _model.Options = _model.Options with { GrandTotalColumns = columns.IsChecked == true };
        var repeat = _kit.Check("pivot.settings.repeatLabels", options.RepeatLabels);
        repeat.IsCheckedChanged += (_, _) => _model.Options = _model.Options with { RepeatLabels = repeat.IsChecked == true };
        var blank = _kit.Check("pivot.settings.blankRows", options.BlankRows);
        blank.IsCheckedChanged += (_, _) => _model.Options = _model.Options with { BlankRows = blank.IsChecked == true };
        var panel = new StackPanel
        {
            Children = { _kit.Caption("pivot.settings.table") },
        }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
        panel.Children.AddRange([layout.Row, rows, columns, repeat, blank]);
        return panel;
    }

    private (Control Row, ComboBox Box) Choice(string labelKey, IEnumerable<string> items, int selected)
    {
        var list = items.ToList();
        var box = new ComboBox { ItemsSource = list, SelectedIndex = list.Count == 0 ? -1 : Math.Clamp(selected, 0, list.Count - 1), ItemTemplate = _fitted.Trimmed };
        AutomationProperties.SetName(box, _kit[labelKey]);
        return (Row(labelKey, box), box);
    }

    private Control Text(string labelKey, string? initial, Action<string> commit)
    {
        var box = new TextBox { Text = initial ?? string.Empty };
        AutomationProperties.SetName(box, _kit[labelKey]);
        var committed = box.Text;
        void Commit()
        {
            if (box.Text == committed) return;
            committed = box.Text;
            commit(box.Text ?? string.Empty);
        }

        box.LostFocus += (_, _) => Commit();
        box.AddHandler(InputElement.KeyDownEvent, (_, args) =>
        {
            if (args.Key != Key.Enter) return;
            Commit();
            args.Handled = true;
        }, RoutingStrategies.Tunnel);
        return Row(labelKey, box);
    }

    private Control Row(string labelKey, Control editor)
    {
        editor.MinWidth = 0;
        editor.HorizontalAlignment = HorizontalAlignment.Stretch;
        return new StackPanel
        {
            Spacing = 2,
            Children =
            {
                new TextBlock { Text = _kit[labelKey], TextWrapping = Avalonia.Media.TextWrapping.Wrap }.Sized(TextBlock.FontSizeProperty, m => m.FontSizeSmall),
                editor,
            },
        };
    }

    private const int MaximumItems = 200;

    private static string Camel(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
