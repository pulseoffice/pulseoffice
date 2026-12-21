using Avalonia;
using Avalonia.Layout;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Tests;

public sealed class MetricResourcesTests
{
    [Fact]
    public void Compact_resources_keep_the_measures_the_theme_always_had()
    {
        var resources = new MetricResources(DesignTokens.For(InterfaceDensity.Compact));

        Assert.Equal(12.0, resources[MetricResources.FontSizeKey]);
        Assert.Equal(11.0, resources[MetricResources.HintFontSizeKey]);
        Assert.Equal(26.0, resources[MetricResources.FieldHeightKey]);
        Assert.Equal(28.0, resources[MetricResources.ButtonHeightKey]);
        Assert.Equal(24.0, resources[MetricResources.CheckHeightKey]);
        Assert.Equal(32.0, resources[MetricResources.MenuBarHeightKey]);
        Assert.Equal(new Thickness(8, 3), resources[MetricResources.FieldPaddingKey]);
        Assert.Equal(new Thickness(12, 5), resources[MetricResources.ButtonPaddingKey]);
        Assert.Equal(new Thickness(8, 5, 8, 6), resources[MetricResources.PlainButtonPaddingKey]);
        Assert.Equal(new Thickness(8, 4), resources[MetricResources.CheckPaddingKey]);
        Assert.Equal(new Thickness(8, 4), resources[MetricResources.MenuItemPaddingKey]);
        Assert.Equal(new Thickness(6, 2), resources[MetricResources.DenseItemPaddingKey]);
        Assert.Equal(new Thickness(4, 1), resources[MetricResources.ChecklistItemPaddingKey]);
        Assert.Equal(1, DesignTokens.For(InterfaceDensity.Compact).DialogScale);
    }

    [Fact]
    public void Sized_values_follow_the_inherited_metrics()
    {
        var child = new Avalonia.Controls.Border().Sized(Layoutable.HeightProperty, m => m.ControlHeight + 1);
        var parent = new Avalonia.Controls.Panel { Children = { child } };
        Assert.Equal(27, child.Height);

        InterfaceMetrics.SetCurrent(parent, DesignTokens.For(InterfaceDensity.Touch));
        Assert.Equal(39, child.Height);

        parent.Children.Clear();
        Assert.Equal(27, child.Height);
    }
}
