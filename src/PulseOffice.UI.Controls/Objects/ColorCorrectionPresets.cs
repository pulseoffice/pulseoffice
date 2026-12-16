using PulseOffice.Drawing.Assets.Filters;

namespace PulseOffice.UI.Controls.Objects;

public sealed record ColorCorrectionPreset(string Key, ColorAdjustment Adjustment);

public interface IColorCorrectionPresets
{
    IReadOnlyList<ColorCorrectionPreset> All { get; }
}

public sealed class ColorCorrectionPresets : IColorCorrectionPresets
{
    public IReadOnlyList<ColorCorrectionPreset> All { get; } =
    [
        new("original", new ColorAdjustment()),
        new("brighter", new ColorAdjustment(Brightness: 20)),
        new("darker", new ColorAdjustment(Brightness: -20)),
        new("contrast", new ColorAdjustment(Contrast: 25)),
        new("soft", new ColorAdjustment(Brightness: 10, Contrast: -25)),
        new("vivid", new ColorAdjustment(Brightness: 5, Contrast: 20, Gamma: 0.9)),
        new("warmer", new ColorAdjustment(Red: 15, Blue: -15)),
        new("cooler", new ColorAdjustment(Red: -15, Blue: 15)),
    ];
}
