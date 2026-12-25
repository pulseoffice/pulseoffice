using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Foundation.Text;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed record StatisticsRow(string Label, string Whole, string? Selected = null);

public sealed record StatisticsOption(string Label, Func<bool, IReadOnlyList<StatisticsRow>> Rows);

public sealed class StatisticsView : UserControl, IDialogContent, IDialogFooterOwner
{
    public StatisticsView(IReadOnlyList<StatisticsRow> rows, string wholeHeader, string? selectedHeader, ITextCatalog texts, StatisticsOption? option = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(texts);
        Footer = new DialogFooter().WithAction(texts["prompt.close"], () => Completed?.Invoke(this, null), primary: true);
        var table = new Border { Child = Table(rows, wholeHeader, selectedHeader) }.Sized(Border.PaddingProperty, m => new Thickness(0, m.SpacingSmall));
        if (option is null)
        {
            Content = table;
            return;
        }
        var box = new CheckBox { Content = option.Label };
        box.IsCheckedChanged += (_, _) => table.Child = Table(option.Rows(box.IsChecked == true), wholeHeader, selectedHeader);
        Content = new StackPanel { Children = { table, box } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
    }

    private Grid Table(IReadOnlyList<StatisticsRow> rows, string wholeHeader, string? selectedHeader)
    {
        var withSelection = selectedHeader is not null;
        var grid = new Grid
        {
            ColumnDefinitions = withSelection ? new ColumnDefinitions("*,Auto,Auto") : new ColumnDefinitions("*,Auto"),
            RowDefinitions = new RowDefinitions(string.Join(',', Enumerable.Repeat("Auto", rows.Count + 1))),
        };
        Header(grid, wholeHeader, withSelection ? 2 : 1);
        if (selectedHeader is not null) Header(grid, selectedHeader, 1);
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index];
            var line = index + 1;
            var band = new Border().Sized(Border.CornerRadiusProperty, m => new CornerRadius(m.RadiusTight));
            if (index % 2 == 0) band.Themed(Border.BackgroundProperty, Palette.Keys.SurfaceSunken);
            Grid.SetRow(band, line);
            Grid.SetColumnSpan(band, withSelection ? 3 : 2);
            grid.Children.Add(band);
            Cell(grid, row.Label, line, 0, HorizontalAlignment.Left, Palette.Keys.TextSecondary);
            Cell(grid, row.Whole, line, withSelection ? 2 : 1, HorizontalAlignment.Right, Palette.Keys.TextPrimary);
            if (withSelection) Cell(grid, row.Selected ?? string.Empty, line, 1, HorizontalAlignment.Right, Palette.Keys.TextPrimary);
        }
        return grid;
    }

    public event EventHandler<object?>? Completed;

    public Control? Footer { get; }

    private void Header(Grid grid, string text, int column)
    {
        var block = new TextBlock
        {
            Text = HeadingCase.Capitals(text),
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 0.6,
            HorizontalAlignment = HorizontalAlignment.Right,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSize - 2)
            .Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingLarge, 0, m.SpacingSmall, m.SpacingSmall))
            .Themed(TextBlock.ForegroundProperty, Palette.Keys.TextSecondary);
        Grid.SetColumn(block, column);
        grid.Children.Add(block);
    }

    private void Cell(Grid grid, string text, int row, int column, HorizontalAlignment alignment, string brush)
    {
        var block = new TextBlock
        {
            Text = text,
            HorizontalAlignment = alignment,
            FontFeatures = alignment == HorizontalAlignment.Right ? FontFeatureCollection.Parse("tnum") : null,
        }
            .Sized(TextBlock.FontSizeProperty, m => m.FontSize)
            .Sized(TextBlock.MarginProperty, m => new Thickness(m.SpacingSmall + (column == 0 ? 2 : m.SpacingLarge), m.SpacingSmall, m.SpacingSmall, m.SpacingSmall))
            .Themed(TextBlock.ForegroundProperty, brush);
        Grid.SetRow(block, row);
        Grid.SetColumn(block, column);
        grid.Children.Add(block);
    }
}
