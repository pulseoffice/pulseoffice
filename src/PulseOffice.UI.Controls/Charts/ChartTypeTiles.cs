using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Charts;
using PulseOffice.Localization;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Charts;

public interface IChartTypeTiles
{
    Button Tile(ChartType type, System.Globalization.CultureInfo culture, DesignTokens.Metrics metrics, double width, double thumbnailHeight);

    string Name(ChartType type);
}

public sealed class ChartTypeTiles(ChartRenderer renderer, IChartSampleData samples, IChartFamilyCatalog families, ITextCatalog texts) : IChartTypeTiles
{
    public string Name(ChartType type)
    {
        var name = type.ToString();
        return texts[$"chart.type.{char.ToLowerInvariant(name[0])}{name[1..]}"];
    }

    public Button Tile(ChartType type, System.Globalization.CultureInfo culture, DesignTokens.Metrics metrics, double width, double thumbnailHeight)
    {
        var thumbnail = new ChartPreview(renderer, culture, ChartRenderMode.Thumbnail) { Height = thumbnailHeight };
        thumbnail.Show(new ChartDefinition
        {
            Id = "preview",
            Type = type,
            SourceSheet = string.Empty,
            SourceRange = string.Empty,
            Legend = LegendPosition.None,
            ShowGridLines = false,
        }, samples.For(families.FamilyOf(type)));
        var name = Name(type);
        var button = new Button
        {
            Content = new StackPanel
            {
                Spacing = metrics.SpacingSmall / 2,
                Children =
                {
                    new Border { CornerRadius = new CornerRadius(metrics.Radius), ClipToBounds = true, Child = thumbnail },
                    new TextBlock
                    {
                        Text = name,
                        FontSize = metrics.FontSizeSmall,
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        TextAlignment = TextAlignment.Center,
                    },
                },
            },
            Width = width,
            Padding = new Thickness(4),
            BorderThickness = default,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Tag = type,
        };
        button.Classes.Add("ribbon");
        button.Classes.Add("tile");
        ToolTip.SetTip(button, name);
        Avalonia.Automation.AutomationProperties.SetName(button, name);
        return button;
    }
}
