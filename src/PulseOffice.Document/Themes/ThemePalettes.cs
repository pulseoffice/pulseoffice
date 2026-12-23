namespace PulseOffice.Document.Themes;

public sealed record ThemePalette(
    string Key,
    string FontFamily,
    string HeadingColor,
    string Accent1,
    string Accent2,
    string Accent3,
    string NoteBackground)
{
    public string? Accent4 { get; init; }

    public string? Accent5 { get; init; }

    public string? Accent6 { get; init; }

    public IReadOnlyList<string> Accents => [Accent1, Accent2, Accent3, Accent4 ?? Accent1, Accent5 ?? Accent2, Accent6 ?? Accent3];

    public bool IsNeutral => string.Equals(Key, ThemePalettes.NeutralKey, StringComparison.OrdinalIgnoreCase);
}

public interface IThemePalettes
{
    IReadOnlyList<ThemePalette> All { get; }

    ThemePalette? Find(string key);
}

public sealed class ThemePalettes : IThemePalettes
{
    public const string NeutralKey = "neutral";

    public IReadOnlyList<ThemePalette> All { get; } =
    [
        new(NeutralKey, "Calibri", "#1F2937", "#2563EB", "#16A34A", "#DC2626", "#FFF7CC") { Accent4 = "#9333EA", Accent5 = "#0891B2", Accent6 = "#CA8A04" },
        new("warm", "Georgia", "#7C2D12", "#C2410C", "#B45309", "#9F1239", "#FDF0E1") { Accent4 = "#CA8A04", Accent5 = "#9A3412", Accent6 = "#E11D48" },
        new("cool", "Verdana", "#0C4A6E", "#0369A1", "#0F766E", "#4338CA", "#E0F2FE") { Accent4 = "#0E7490", Accent5 = "#1E40AF", Accent6 = "#7C3AED" },
        new("forest", "Trebuchet MS", "#14532D", "#15803D", "#4D7C0F", "#A16207", "#ECFCCB") { Accent4 = "#166534", Accent5 = "#65A30D", Accent6 = "#854D0E" },
        new("graphite", "Arial", "#111827", "#374151", "#6B7280", "#0F172A", "#F3F4F6") { Accent4 = "#4B5563", Accent5 = "#9CA3AF", Accent6 = "#1F2937" },
        new("orchid", "Garamond", "#581C87", "#7E22CE", "#BE185D", "#6D28D9", "#FAE8FF") { Accent4 = "#A21CAF", Accent5 = "#DB2777", Accent6 = "#4C1D95" },
    ];

    public ThemePalette? Find(string key) =>
        All.FirstOrDefault(theme => string.Equals(theme.Key, key, StringComparison.OrdinalIgnoreCase));
}
