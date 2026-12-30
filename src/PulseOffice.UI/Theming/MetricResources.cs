using Avalonia;
using Avalonia.Controls;

namespace PulseOffice.UI.Theming;

public sealed class MetricResources : ResourceDictionary
{
    public const string MetricsKey = "PulseMetrics";
    public const string FontSizeKey = "PulseFontSize";
    public const string ChoicePaddingKey = "PulseChoicePadding";
    public const string HintFontSizeKey = "PulseHintFontSize";
    public const string SectionFontSizeKey = "PulseSectionFontSize";
    public const string FieldHeightKey = "PulseFieldHeight";
    public const string ButtonHeightKey = "PulseButtonHeight";
    public const string TargetHeightKey = "PulseTargetHeight";
    public const string CheckHeightKey = "PulseCheckHeight";
    public const string PlainButtonPaddingKey = "ButtonPadding";
    public const string CheckPaddingKey = "PulseCheckPadding";
    public const string MenuBarHeightKey = "MenuBarHeight";
    public const string FieldPaddingKey = "PulseFieldPadding";
    public const string ButtonPaddingKey = "PulseButtonPadding";
    public const string MenuItemPaddingKey = "PulseMenuItemPadding";
    public const string DenseItemPaddingKey = "PulseDenseItemPadding";
    public const string ChecklistItemPaddingKey = "PulseChecklistItemPadding";

    private const double CheckGlyphHeight = 32;

    public MetricResources(DesignTokens.Metrics metrics)
    {
        ArgumentNullException.ThrowIfNull(metrics);

        this[MetricsKey] = metrics;
        this[FontSizeKey] = metrics.FontSize;
        this[ChoicePaddingKey] = new Thickness(metrics.SpacingMedium, 0);
        this[HintFontSizeKey] = metrics.FontSize - 1;
        this[SectionFontSizeKey] = metrics.FontSize + 2;
        this[FieldHeightKey] = metrics.ControlHeight;
        this[ButtonHeightKey] = metrics.ControlHeight;
        this[TargetHeightKey] = metrics.TargetHeight;
        this[CheckHeightKey] = Math.Min(metrics.ControlHeight - 2, CheckGlyphHeight);
        this[MenuBarHeightKey] = metrics.ControlHeight + 6;
        this[FieldPaddingKey] = new Thickness(metrics.SpacingMedium, Math.Min(metrics.ControlHeight - 20, metrics.ControlHeight - metrics.IconSize - 2) / 2);
        this[ButtonPaddingKey] = new Thickness(metrics.SpacingMedium * 1.5, (metrics.ControlHeight - metrics.IconSize - 2) / 2);
        this[PlainButtonPaddingKey] = new Thickness(metrics.SpacingMedium, (metrics.ControlHeight - 16) / 2, metrics.SpacingMedium, (metrics.ControlHeight - 14) / 2);
        this[CheckPaddingKey] = new Thickness(metrics.SpacingMedium, 4);
        this[MenuItemPaddingKey] = new Thickness(metrics.SpacingMedium, (metrics.ControlHeight - 18) / 2);
        this[DenseItemPaddingKey] = new Thickness(metrics.SpacingMedium - 2, (metrics.RowHeight - 18) / 2);
        this[ChecklistItemPaddingKey] = new Thickness(metrics.SpacingSmall, (metrics.RowHeight - 20) / 2);
    }
}
