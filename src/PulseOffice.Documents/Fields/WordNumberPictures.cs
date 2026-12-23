using System.Globalization;
using System.Text;

namespace PulseOffice.Documents.Fields;

public interface IWordNumberPictures
{
    string Format(decimal number, string picture, CultureInfo culture);
}

public sealed class WordNumberPictures : IWordNumberPictures
{
    private sealed record Token(char Placeholder, string Literal)
    {
        public bool IsDigit => Placeholder is '0' or '#' or 'x';
    }

    private sealed record Section(List<Token> Whole, List<Token> Fraction, bool Grouped, bool HasDecimal, bool Signed);

    public string Format(decimal number, string picture, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(picture);
        ArgumentNullException.ThrowIfNull(culture);
        var format = culture.NumberFormat;
        var sections = Sections(picture);
        var chosen = number < 0 && sections.Count > 1 ? sections[1] : number == 0 && sections.Count > 2 ? sections[2] : sections[0];
        var parsed = Parse(chosen, format.NumberDecimalSeparator, format.NumberGroupSeparator);
        var explicitNegative = number < 0 && sections.Count > 1;
        var magnitude = Math.Abs(number);
        var places = parsed.Fraction.Count(token => token.IsDigit);
        magnitude = Math.Round(magnitude, places, MidpointRounding.AwayFromZero);
        var digits = magnitude.ToString("F" + places.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        var point = digits.IndexOf('.');
        var whole = point < 0 ? digits : digits[..point];
        var fraction = point < 0 ? string.Empty : digits[(point + 1)..];
        var builder = new StringBuilder();
        var negative = number < 0 && magnitude != 0 && !explicitNegative;
        if (negative && !parsed.Signed) builder.Append(format.NegativeSign);
        AppendWhole(builder, parsed, whole, format, negative);
        if (parsed.HasDecimal && (fraction.Length > 0 || parsed.Fraction.Count > 0))
            AppendFraction(builder, parsed, fraction, format.NumberDecimalSeparator, negative);
        return builder.ToString();
    }

    private static List<string> Sections(string picture)
    {
        var sections = new List<string>();
        var current = new StringBuilder();
        var quoted = false;
        foreach (var character in picture)
        {
            if (character == '\'') quoted = !quoted;
            if (character == ';' && !quoted)
            {
                sections.Add(current.ToString());
                current.Clear();
                continue;
            }
            current.Append(character);
        }
        sections.Add(current.ToString());
        return sections;
    }

    private static Section Parse(string picture, string decimalSeparator, string groupSeparator)
    {
        var whole = new List<Token>();
        var fraction = new List<Token>();
        var grouped = false;
        var hasDecimal = false;
        var signed = false;
        var index = 0;
        while (index < picture.Length)
        {
            var target = hasDecimal ? fraction : whole;
            var character = picture[index];
            if (character == '\'')
            {
                var end = picture.IndexOf('\'', index + 1);
                if (end < 0) end = picture.Length;
                target.Add(new Token('\0', picture[(index + 1)..end]));
                index = end + 1;
                continue;
            }
            if (!hasDecimal && picture.AsSpan(index).StartsWith(decimalSeparator, StringComparison.Ordinal))
            {
                hasDecimal = true;
                index += decimalSeparator.Length;
                continue;
            }
            if (!hasDecimal && groupSeparator.Length > 0 && picture.AsSpan(index).StartsWith(groupSeparator, StringComparison.Ordinal)
                && whole.Any(token => token.IsDigit))
            {
                grouped = true;
                index += groupSeparator.Length;
                continue;
            }
            if (character is '0' or '#' or 'x' or '-' or '+') target.Add(new Token(character, string.Empty));
            else target.Add(new Token('\0', character.ToString()));
            if (character is '-' or '+') signed = true;
            index++;
        }
        return new Section(whole, fraction, grouped, hasDecimal, signed);
    }

    private static void AppendWhole(StringBuilder builder, Section section, string digits, NumberFormatInfo format, bool negative)
    {
        var slots = section.Whole.Count(token => token.IsDigit);
        var first = section.Whole.FindIndex(token => token.IsDigit);
        if (first >= 0 && section.Whole[first].Placeholder == 'x' && digits.Length > slots) digits = digits[^slots..];
        var required = section.Whole.Count(token => token.Placeholder == '0');
        var shown = digits.TrimStart('0');
        if (shown.Length < required) shown = shown.PadLeft(required, '0');
        if (section.Grouped) shown = Grouped(shown, format);
        var placed = false;
        foreach (var token in section.Whole)
        {
            if (token.IsDigit)
            {
                if (!placed) builder.Append(shown);
                placed = true;
                continue;
            }
            AppendLiteral(builder, token, negative);
        }
        if (!placed && slots == 0 && section.Whole.Count == 0 && section.Fraction.Count == 0) builder.Append(shown);
    }

    private static void AppendFraction(StringBuilder builder, Section section, string digits, string separator, bool negative)
    {
        var lastShown = -1;
        var digitIndex = 0;
        foreach (var token in section.Fraction)
        {
            if (!token.IsDigit) continue;
            if (token.Placeholder != '#' || (digitIndex < digits.Length && digits[digitIndex] != '0')) lastShown = digitIndex;
            digitIndex++;
        }
        var fraction = new StringBuilder();
        digitIndex = 0;
        foreach (var token in section.Fraction)
        {
            if (token.IsDigit)
            {
                if (digitIndex <= lastShown && digitIndex < digits.Length) fraction.Append(digits[digitIndex]);
                digitIndex++;
                continue;
            }
            AppendLiteral(fraction, token, negative);
        }
        if (lastShown >= 0) builder.Append(separator);
        builder.Append(fraction);
    }

    private static void AppendLiteral(StringBuilder builder, Token token, bool negative)
    {
        if (token.Placeholder == '-') builder.Append(negative ? "-" : string.Empty);
        else if (token.Placeholder == '+') builder.Append(negative ? '-' : '+');
        else builder.Append(token.Literal);
    }

    private static string Grouped(string digits, NumberFormatInfo format)
    {
        var builder = new StringBuilder(digits.Length + digits.Length / 3);
        for (var index = 0; index < digits.Length; index++)
        {
            if (index > 0 && (digits.Length - index) % 3 == 0) builder.Append(format.NumberGroupSeparator);
            builder.Append(digits[index]);
        }
        return builder.ToString();
    }
}
