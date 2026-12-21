namespace PulseOffice.UI.Theming;

public enum InterfaceDensity { Compact, Comfortable, Touch }

public static class DesignTokens
{
    public const string ShellAccent = "#5D5FEF";

    public const string SplashNight = "#0A0E1A";

    public const double SubtleAccentOpacity = 0.14;

    public const double SubtleAccentOpacityOnDark = 0.26;

    public const double HeaderStrongOpacity = 0.20;

    public const double HeaderHueShift = 28;

    public const double HeaderBlueOpacity = 0.25;

    public const double HeaderBlueOpacityOnDark = 0.26;

    public const double HeaderStrongOpacityOnDark = 0.22;

    public const double HeaderSoftOpacity = 0.04;

    public const double HeaderSoftOpacityOnDark = 0.09;

    public const double HeaderLineOpacity = 0.55;

    public static Metrics For(InterfaceDensity density) => density switch
    {
        InterfaceDensity.Comfortable => new Metrics(
            TitleBarHeight: 40, StatusBarHeight: 26,
            RowHeight: 30, ControlHeight: 30, IconSize: 18,
            SpacingSmall: 6, SpacingMedium: 12, SpacingLarge: 20,
            FontSize: 13, RadiusTight: 5, RadiusSoft: 14),

        InterfaceDensity.Touch => new Metrics(
            TitleBarHeight: 48, StatusBarHeight: 32,
            RowHeight: 38, ControlHeight: 38, IconSize: 22,
            SpacingSmall: 8, SpacingMedium: 16, SpacingLarge: 24,
            FontSize: 14, RadiusTight: 6, RadiusSoft: 16),

        _ => new Metrics(
            TitleBarHeight: 36, StatusBarHeight: 24,
            RowHeight: 22, ControlHeight: 26, IconSize: 16,
            SpacingSmall: 4, SpacingMedium: 8, SpacingLarge: 16,
            FontSize: 12, RadiusTight: 4, RadiusSoft: 12),
    };

    public readonly record struct Metrics(
    double TitleBarHeight,
    double StatusBarHeight,
    double RowHeight,
    double ControlHeight,
    double IconSize,
    double SpacingSmall,
    double SpacingMedium,
    double SpacingLarge,
    double FontSize,
    double RadiusTight,
    double RadiusSoft)
    {
        public double Radius => RadiusTight;

        public double FontSizeSmall => FontSize - 2;

        public double FontSizeHeading => FontSize + 4;

        public double FontSizeDisplay => FontSize + 14;

        public double LineHeight => Math.Round(FontSize * 1.45);
    }
}
