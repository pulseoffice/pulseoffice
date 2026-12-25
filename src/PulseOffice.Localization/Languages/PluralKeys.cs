using System.Globalization;
using PulseOffice.Foundation.Languages;

namespace PulseOffice.Localization.Languages;

public sealed record PluralKey(string Base, PluralForm Form, int Argument);

public interface IPluralKeys
{
    string KeyOf(string baseKey, PluralForm form, int argument);

    PluralKey? Read(string key);
}

public sealed class PluralKeys : IPluralKeys
{
    private static readonly IReadOnlyDictionary<string, PluralForm> Forms =
        Enum.GetValues<PluralForm>().Where(form => form != PluralForm.Other).ToDictionary(form => form.ToString().ToLowerInvariant());

    public string KeyOf(string baseKey, PluralForm form, int argument) =>
        baseKey + "." + form.ToString().ToLowerInvariant() + (argument == 0 ? string.Empty : argument.ToString(CultureInfo.InvariantCulture));

    public PluralKey? Read(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        var dot = key.LastIndexOf('.');
        if (dot <= 0) return null;
        var name = key[(dot + 1)..].TrimEnd("0123456789".ToCharArray());
        if (!Forms.TryGetValue(name, out var form)) return null;
        var digits = key[(dot + 1 + name.Length)..];
        if (digits.Length == 0) return new PluralKey(key[..dot], form, 0);
        return digits.Length <= 2 ? new PluralKey(key[..dot], form, int.Parse(digits, CultureInfo.InvariantCulture)) : null;
    }
}
