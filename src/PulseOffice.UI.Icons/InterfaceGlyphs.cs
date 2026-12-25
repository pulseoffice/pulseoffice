namespace PulseOffice.UI.Icons;

public static class InterfaceGlyphs
{
    public static IconGeometry ChevronUp { get; } = new("M6 15l6-6 6 6");

    public static IconGeometry ChevronDown { get; } = new("M6 9l6 6 6-6");

    public static IconGeometry ChevronLeft { get; } = new("M15 6l-6 6 6 6") { Mirrors = true };

    public static IconGeometry ChevronRight { get; } = new("M9 6l6 6-6 6") { Mirrors = true };

    public static IconGeometry ArrowLeft { get; } = new("M19 12H5 M11 6l-6 6 6 6") { Mirrors = true };

    public static IconGeometry ArrowRight { get; } = new("M5 12h14 M13 6l6 6-6 6") { Mirrors = true };

    public static IconGeometry First { get; } = new("M18 6l-6 6 6 6 M7 6v12") { Mirrors = true };

    public static IconGeometry Last { get; } = new("M6 6l6 6-6 6 M17 6v12") { Mirrors = true };

    public static IconGeometry Play { get; } = new("M8 5v14l11-7z");

    public static IconGeometry Pause { get; } = new("M7 5h3v14H7z M14 5h3v14h-3z");

    public static IconGeometry Restart { get; } = new("M4 12a8 8 0 1 0 2.3-5.7 M4 4v5h5");

    public static IconGeometry WhiteScreen { get; } = new("M3 4h18v12H3z M9 20h6 M12 16v4");

    public static IconGeometry Film { get; } = new("M3 5h18v14H3z M7 5v14 M17 5v14 M3 9h4 M3 15h4 M17 9h4 M17 15h4");

    public static IconGeometry Note { get; } = new("M9 18V5l10-2v13 M9 18a3 3 0 1 1-6 0 3 3 0 0 1 6 0z M19 16a3 3 0 1 1-6 0 3 3 0 0 1 6 0z");

    public static IconGeometry MergeCells { get; } = new("M3 5h18v14H3z M3 12h6 M21 12h-6 M7 10l2 2-2 2 M17 10l-2 2 2 2");

    public static IconGeometry SplitCells { get; } = new("M3 5h18v14H3z M12 5v14 M9 12H5 M15 12h4 M7 10l-2 2 2 2 M17 10l2 2-2 2");

    public static IconGeometry AlignTop { get; } = new("M4 4h16 M12 20V9 M8 13l4-4 4 4");

    public static IconGeometry AlignMiddle { get; } = new("M4 12h16 M12 2v6 M9 6l3 3 3-3 M12 22v-6 M9 18l3-3 3 3");

    public static IconGeometry AlignBottom { get; } = new("M4 20h16 M12 4v11 M8 11l4 4 4-4");

    public static IconGeometry Undo { get; } = new("M8 5L4 9l4 4 M4 9h10a5 5 0 0 1 0 10h-4") { Mirrors = true };

    public static IconGeometry Redo { get; } = new("M16 5l4 4-4 4 M20 9H10a5 5 0 0 0 0 10h4") { Mirrors = true };

    public static IconGeometry Pen { get; } = new("M4 20l1-4L16 5l3 3L8 19z M14 7l3 3");

    public static IconGeometry Highlighter { get; } = new("M9 11l6-6 4 4-6 6z M9 11l-3 3v3h3l4-2 M4 21h12");

    public static IconGeometry Pointer { get; } = new("M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6z M12 3v3 M12 18v3 M3 12h3 M18 12h3");

    public static IconGeometry Eraser { get; } = new("M4 15l9-9 6 6-7 7H8z M9 10l6 6 M12 20h8");

    public static IconGeometry Slides { get; } = new("M3 5h8v6H3z M13 5h8v6h-8z M3 13h8v6H3z M13 13h8v6h-8z");

    public static IconGeometry BlackScreen { get; } = new("M3 4h18v12H3z M9 20h6 M12 16v4 M7 8l10 4");

    public static IconGeometry Leave { get; } = new("M6 6l12 12 M18 6L6 18");

    public static IconGeometry Plus { get; } = new("M12 5v14 M5 12h14");

    public static IconGeometry Minus { get; } = new("M5 12h14");

    public static IconGeometry Close { get; } = new("M6 6l12 12 M18 6L6 18");
}
