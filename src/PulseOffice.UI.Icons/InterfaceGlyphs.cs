namespace PulseOffice.UI.Icons;

public static class InterfaceGlyphs
{
    public static IconGeometry ChevronUp { get; } = new("M6 15l6-6 6 6");

    public static IconGeometry ChevronDown { get; } = new("M6 9l6 6 6-6");

    public static IconGeometry ChevronLeft { get; } = new("M15 6l-6 6 6 6");

    public static IconGeometry ChevronRight { get; } = new("M9 6l6 6-6 6");

    public static IconGeometry First { get; } = new("M18 6l-6 6 6 6 M7 6v12");

    public static IconGeometry Last { get; } = new("M6 6l6 6-6 6 M17 6v12");

    public static IconGeometry Plus { get; } = new("M12 5v14 M5 12h14");

    public static IconGeometry Minus { get; } = new("M5 12h14");

    public static IconGeometry Close { get; } = new("M6 6l12 12 M18 6L6 18");
}
