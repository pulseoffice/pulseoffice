using Avalonia.Controls;

namespace PulseOffice.UI.Theming;

public static class SpacedHeading
{
    private const double Usual = 0.6;

    public static TextBlock Spaced(this TextBlock heading, double spacing = Usual)
    {
        ArgumentNullException.ThrowIfNull(heading);
        heading.PropertyChanged += (_, change) =>
        {
            if (change.Property == TextBlock.TextProperty) Settle(heading, spacing);
        };
        Settle(heading, spacing);
        return heading;
    }

    private static void Settle(TextBlock heading, double spacing) => heading.LetterSpacing = HasJoinedLetters(heading.Text) ? 0 : spacing;

    private static bool HasJoinedLetters(string? text) => text is not null && text.Any(IsJoined);

    private static bool IsJoined(char character) =>
        character is (>= '\u0600' and <= '\u08FF') or (>= '\u0900' and <= '\u0DFF') or (>= '\u0E00' and <= '\u0EFF')
            or (>= '\u1000' and <= '\u109F') or (>= '\u1780' and <= '\u17FF') or (>= '\uFB50' and <= '\uFDFF') or (>= '\uFE70' and <= '\uFEFC');
}
