using System.Globalization;

namespace PulseOffice.Presentations.UI.Scripting;

public interface IDeckScriptArguments
{
    string Number(double value);

    int Whole(double value, string name, int count);

    T Parse<T>(string value, string name) where T : struct, Enum;

    uint? Colour(string hex, string name);

    string Required(string value, string name, string message);
}

public sealed class DeckScriptArguments : IDeckScriptArguments
{
    public string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

    public int Whole(double value, string name, int count)
    {
        var whole = double.IsFinite(value) ? (int)Math.Round(value) : 0;
        return whole >= 1 && whole <= count
            ? whole
            : throw new ArgumentOutOfRangeException(name, $"There is no {name} {Number(value)}: there are {count}, numbered from 1.");
    }

    public T Parse<T>(string value, string name) where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) && !int.TryParse(value, out _)
            ? parsed
            : throw new ArgumentException($"'{value}' is not valid for {name}. Use one of: {string.Join(", ", Enum.GetNames<T>())}.", name);

    public uint? Colour(string hex, string name) =>
        string.IsNullOrEmpty(hex) ? null
            : hex is { Length: 7 } && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit) ? Convert.ToUInt32(hex[1..], 16)
            : throw new ArgumentException($"'{hex}' is not a colour: use #RRGGBB, or an empty text for none.", name);

    public string Required(string value, string name, string message) =>
        (value ?? string.Empty).Trim() is { Length: > 0 } trimmed ? trimmed : throw new ArgumentException(message, name);
}
