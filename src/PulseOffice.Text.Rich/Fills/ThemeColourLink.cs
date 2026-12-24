using System.Globalization;
using PulseOffice.Text.Rich;

namespace PulseOffice.Drawing.Shapes;

public readonly record struct ColourModifier(string Name, int Value);

public sealed record ThemeColourLink(ColorRole Role, string ResolvedHex)
{
    public IReadOnlyList<ColourModifier> Modifiers { get; init; } = [];

    public bool Describes(string? hex) => string.Equals(hex, ResolvedHex, StringComparison.OrdinalIgnoreCase);

    public string Token => string.Join(' ', new[] { Role.ToString() }.Concat(Modifiers.Select(modifier => string.Create(CultureInfo.InvariantCulture, $"{modifier.Name}={modifier.Value}"))));

    public static ThemeColourLink? Parse(string? token, string resolvedHex)
    {
        var parts = (token ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !Enum.TryParse<ColorRole>(parts[0], out var role) || !Enum.IsDefined(role)) return null;
        var modifiers = new List<ColourModifier>();
        foreach (var part in parts.Skip(1))
            if (part.Split('=') is [var name, var text] && name.Length > 0 && name.All(char.IsAsciiLetter) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                modifiers.Add(new ColourModifier(name, value));
        return new ThemeColourLink(role, resolvedHex) { Modifiers = modifiers };
    }

    public bool Equals(ThemeColourLink? other) =>
        other is not null && Role == other.Role && Describes(other.ResolvedHex) && Modifiers.SequenceEqual(other.Modifiers);

    public override int GetHashCode() => HashCode.Combine(Role, Modifiers.Count);
}

public interface IColourModifiers
{
    uint Apply(uint argb, IEnumerable<ColourModifier> modifiers);
}

public sealed class ColourModifiers : IColourModifiers
{
    private const double Whole = 100000.0;

    public uint Apply(uint argb, IEnumerable<ColourModifier> modifiers)
    {
        ArgumentNullException.ThrowIfNull(modifiers);
        var (r, g, b) = (((argb >> 16) & 0xFF) / 255.0, ((argb >> 8) & 0xFF) / 255.0, (argb & 0xFF) / 255.0);
        var alpha = (argb >> 24) / 255.0;

        foreach (var modifier in modifiers)
        {
            var amount = modifier.Value / Whole;
            switch (modifier.Name)
            {
                case "tint":
                    (r, g, b) = (Tint(r, amount), Tint(g, amount), Tint(b, amount));
                    break;
                case "shade":
                    (r, g, b) = (r * amount, g * amount, b * amount);
                    break;
                case "lumMod":
                    (r, g, b) = Luminance(r, g, b, amount, 0);
                    break;
                case "lumOff":
                    (r, g, b) = Luminance(r, g, b, 1, amount);
                    break;
                case "alpha":
                    alpha = amount;
                    break;
            }
        }

        return Channel(alpha) << 24 | Channel(r) << 16 | Channel(g) << 8 | Channel(b);
    }

    private uint Channel(double value) => (uint)Math.Round(Math.Clamp(value, 0, 1) * 255);

    private double Tint(double channel, double amount) => 1 - (1 - channel) * amount;

    private (double, double, double) Luminance(double r, double g, double b, double factor, double offset)
    {
        var max = Math.Max(r, Math.Max(g, b));
        var min = Math.Min(r, Math.Min(g, b));
        var lightness = (max + min) / 2;
        var delta = max - min;
        var saturation = delta == 0 ? 0 : delta / (1 - Math.Abs(2 * lightness - 1));
        var hue = delta == 0 ? 0
            : max == r ? 60 * (((g - b) / delta % 6 + 6) % 6)
            : max == g ? 60 * ((b - r) / delta + 2)
            : 60 * ((r - g) / delta + 4);

        lightness = Math.Clamp(lightness * factor + offset, 0, 1);
        var chroma = (1 - Math.Abs(2 * lightness - 1)) * saturation;
        var x = chroma * (1 - Math.Abs(hue / 60 % 2 - 1));
        var m = lightness - chroma / 2;
        var (red, green, blue) = hue switch
        {
            < 60 => (chroma, x, 0.0),
            < 120 => (x, chroma, 0.0),
            < 180 => (0.0, chroma, x),
            < 240 => (0.0, x, chroma),
            < 300 => (x, 0.0, chroma),
            _ => (chroma, 0.0, x),
        };
        return (red + m, green + m, blue + m);
    }
}

public interface IThemeColours
{
    ThemeColourLink Linked(ITextTheme theme, ColorRole role, params ColourModifier[] modifiers);

    bool Holds(ThemeColourLink? link, string hex, ITextTheme theme);

    ThemeColourLink Followed(ThemeColourLink link, ITextTheme theme);

    ShapeFill Recoloured(ShapeFill fill, ITextTheme theme);
}

public sealed class ThemeColours(IColourModifiers modifiers) : IThemeColours
{
    private const int RoundingStep = 1;

    public ThemeColours() : this(new ColourModifiers())
    {
    }

    public ThemeColourLink Linked(ITextTheme theme, ColorRole role, params ColourModifier[] changes) =>
        new(role, Resolve(theme, role, changes)) { Modifiers = changes };

    public ThemeColourLink Followed(ThemeColourLink link, ITextTheme theme)
    {
        ArgumentNullException.ThrowIfNull(link);
        return link with { ResolvedHex = Resolve(theme, link.Role, link.Modifiers) };
    }

    public bool Holds(ThemeColourLink? link, string hex, ITextTheme theme) =>
        link is not null && link.Describes(hex) && Near(hex, Resolve(theme, link.Role, link.Modifiers));

    public ShapeFill Recoloured(ShapeFill fill, ITextTheme theme)
    {
        ArgumentNullException.ThrowIfNull(fill);
        if (fill.Theme is { } link && link.Describes(fill.ColorHex) && Followed(link, theme) is var followed && !followed.Describes(fill.ColorHex))
            fill = fill with { ColorHex = followed.ResolvedHex, Theme = followed };
        if (fill.Gradient.Stops.Any(stop => stop.Theme is { } own && own.Describes(stop.ColorHex) && !Followed(own, theme).Describes(stop.ColorHex)))
            fill = fill with
            {
                Gradient = fill.Gradient with
                {
                    Stops = [.. fill.Gradient.Stops.Select(stop => stop.Theme is { } own && own.Describes(stop.ColorHex) && Followed(own, theme) is var moved
                        ? stop with { ColorHex = moved.ResolvedHex, Theme = moved } : stop)],
                },
            };
        return fill;
    }

    private string Resolve(ITextTheme theme, ColorRole role, IEnumerable<ColourModifier> changes)
    {
        ArgumentNullException.ThrowIfNull(theme);
        return $"#{modifiers.Apply(theme.Resolve(role) | 0xFF000000u, changes.Where(change => change.Name != "alpha")) & 0xFFFFFF:X6}";
    }

    private bool Near(string left, string right) =>
        Rgb(left) is { } one && Rgb(right) is { } other
        && Enumerable.Range(0, 3).All(channel => Math.Abs((one >> channel * 8 & 0xFF) - (other >> channel * 8 & 0xFF)) <= RoundingStep);

    private int? Rgb(string hex) =>
        int.TryParse(hex.TrimStart('#'), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var value) ? value & 0xFFFFFF : null;
}
