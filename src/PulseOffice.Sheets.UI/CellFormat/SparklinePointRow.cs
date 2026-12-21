using Avalonia.Controls;
using Avalonia.Layout;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.CellFormat;

public sealed class SparklinePointRow : Grid, INaturalWidth
{
    private const string CaptionGroup = "SparklinePointCaption";

    public SparklinePointRow(string caption, bool shown, SwatchStrip colour)
    {
        Colour = colour ?? throw new ArgumentNullException(nameof(colour));
        Box = new CheckBox { Content = caption, IsChecked = shown, VerticalAlignment = VerticalAlignment.Center };
        ColumnDefinitions =
        [
            new ColumnDefinition(GridLength.Auto) { SharedSizeGroup = CaptionGroup },
            new ColumnDefinition(GridLength.Star),
        ];
        this.Sized(SparklinePointRow.ColumnSpacingProperty, m => m.SpacingLarge);
        this.Sized(SparklinePointRow.MinHeightProperty, m => m.ControlHeight + 2);
        colour.VerticalAlignment = VerticalAlignment.Center;
        colour.IsVisible = shown;
        Box.IsCheckedChanged += (_, _) => Colour.IsVisible = Box.IsChecked == true;
        SetColumn(colour, 1);
        Children.Add(Box);
        Children.Add(colour);
    }

    public CheckBox Box { get; }

    public SwatchStrip Colour { get; }

    public double NaturalWidth => CaptionRoom + ColumnSpacing + Colour.NaturalWidth;

    private const double CaptionRoom = 170;
}
