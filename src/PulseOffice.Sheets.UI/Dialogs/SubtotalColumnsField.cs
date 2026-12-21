using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.Dialogs;

public sealed record SubtotalColumnChoice(int Offset, int Function);

public sealed record SubtotalColumnsField(
    string Key, string Label, IReadOnlyList<string> Columns, IReadOnlyList<string> Functions, IReadOnlyList<SubtotalColumnChoice> Initial)
    : CustomFormField(Key, Label)
{
    public override FormFieldEditor Create(ITextCatalog texts)
    {
        var editor = new SubtotalColumnsEditor(this);
        return new FormFieldEditor(editor, () => editor.Chosen) { Observe = touched => editor.Changed += (_, _) => touched() };
    }
}

public sealed class SubtotalColumnsEditor : UserControl
{
    private const double ListHeight = 200;

    private readonly List<(CheckBox Use, ComboBox Function)> _rows = [];

    public SubtotalColumnsEditor(SubtotalColumnsField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
        }
            .Sized(Grid.ColumnSpacingProperty, m => m.SpacingMedium)
            .Sized(Grid.RowSpacingProperty, m => m.SpacingSmall);

        for (var index = 0; index < field.Columns.Count; index++)
        {
            var initial = field.Initial.FirstOrDefault(choice => choice.Offset == index);
            var use = new CheckBox
            {
                Content = field.Columns[index],
                IsChecked = initial is not null,
                VerticalAlignment = VerticalAlignment.Center,
            }.Sized(CheckBox.FontSizeProperty, m => m.FontSize);
            var function = new ComboBox
            {
                ItemsSource = field.Functions,
                SelectedIndex = Math.Clamp(initial?.Function ?? 0, 0, Math.Max(0, field.Functions.Count - 1)),
                IsEnabled = initial is not null,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            }
                .Sized(ComboBox.MinWidthProperty, m => m.FontSize * 11)
                .Sized(ComboBox.FontSizeProperty, m => m.FontSize);
            use.IsCheckedChanged += (_, _) =>
            {
                function.IsEnabled = use.IsChecked == true;
                Changed?.Invoke(this, EventArgs.Empty);
            };
            function.SelectionChanged += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            Grid.SetRow(use, index);
            Grid.SetRow(function, index);
            Grid.SetColumn(function, 1);
            grid.Children.Add(use);
            grid.Children.Add(function);
            _rows.Add((use, function));
        }

        Content = new ScrollViewer
        {
            MaxHeight = ListHeight,
            Content = grid,
        }.Sized(ScrollViewer.PaddingProperty, m => new Thickness(0, 0, m.SpacingSmall, 0));
    }

    public event EventHandler? Changed;

    public IReadOnlyList<SubtotalColumnChoice> Chosen =>
        [.. _rows
            .Select((row, index) => (row, index))
            .Where(pair => pair.row.Use.IsChecked == true)
            .Select(pair => new SubtotalColumnChoice(pair.index, Math.Max(0, pair.row.Function.SelectedIndex)))];
}
