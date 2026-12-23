namespace PulseOffice.UI.Theming;

public enum InterfaceDensity { Compact, Comfortable, Touch }

public static class DesignTokens
{
    public const string ShellAccent = "#5D5FEF";

    public const string SplashNight = "#0A0E1A";

    public const double DisabledRibbonOpacity = 0.55;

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
        InterfaceDensity.Comfortable => Comfortable,
        InterfaceDensity.Touch => Touch,
        _ => Compact,
    };

    private static readonly Metrics Comfortable = new(
        TitleBarHeight: 40, StatusBarHeight: 26,
        RowHeight: 30, ControlHeight: 30, IconSize: 18,
        SpacingSmall: 6, SpacingMedium: 12, SpacingLarge: 20,
        FontSize: 13, RadiusTight: 5, RadiusSoft: 14, DialogScale: 1.1);

    private static readonly Metrics Touch = new(
        TitleBarHeight: 48, StatusBarHeight: 32,
        RowHeight: 40, ControlHeight: 40, IconSize: 22,
        SpacingSmall: 8, SpacingMedium: 16, SpacingLarge: 24,
        FontSize: 14, RadiusTight: 6, RadiusSoft: 16, DialogScale: 1.25);

    private static readonly Metrics Compact = new(
        TitleBarHeight: 36, StatusBarHeight: 24,
        RowHeight: 22, ControlHeight: 26, IconSize: 16,
        SpacingSmall: 4, SpacingMedium: 8, SpacingLarge: 16,
        FontSize: 12, RadiusTight: 4, RadiusSoft: 12, DialogScale: 1);

    public sealed record Metrics(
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
        double RadiusSoft,
        double DialogScale)
    {
        public double Radius => RadiusTight;

        public double FontSizeSmall => FontSize - 2;

        public double FontSizeTiny => Math.Max(9, FontSizeSmall - 1);

        public double FontSizeHeading => FontSize + 4;

        public double FontSizeDisplay => FontSize + 14;

        public double TargetHeight => this == Compact ? 0 : ControlHeight;

        public double Scaled(double compactLength) => Math.Round(compactLength * DialogScale);

        public double IconOf(double compactSize) => Math.Round(compactSize * IconSize / For(InterfaceDensity.Compact).IconSize);

        public double LineHeight => Math.Round(FontSize * 1.45);

        public bool PrefersMenuDrawer => this == Touch;

        public bool RevealsActionsOnHover => this != Touch;

        public double DrawerRowHeight => Math.Max(48, ControlHeight + 8);

        public double DrawerWidth => Scaled(288);
    }
}
