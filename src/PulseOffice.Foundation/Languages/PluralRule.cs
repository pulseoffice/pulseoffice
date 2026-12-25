using System.Globalization;

namespace PulseOffice.Foundation.Languages;

public enum PluralForm
{
    Other,
    Zero,
    One,
    Two,
    Few,
    Many,
}

public interface IPluralRule
{
    IReadOnlyCollection<PluralForm> Forms { get; }

    PluralForm FormOf(object? count);
}

public sealed class PluralRule : IPluralRule
{
    private readonly IReadOnlyList<(PluralForm Form, IReadOnlyList<IReadOnlyList<Relation>> Alternatives)> _conditions;

    public PluralRule(IEnumerable<KeyValuePair<string, string>> conditions)
    {
        ArgumentNullException.ThrowIfNull(conditions);
        _conditions = [.. conditions.Select(condition => (Enum.Parse<PluralForm>(condition.Key, ignoreCase: true), Alternatives(condition.Value)))];
        Forms = [.. _conditions.Select(condition => condition.Form), PluralForm.Other];
    }

    public IReadOnlyCollection<PluralForm> Forms { get; }

    public PluralForm FormOf(object? count)
    {
        if (Operands.Of(count) is not { } operands) return PluralForm.Other;
        foreach (var (form, alternatives) in _conditions)
        {
            if (alternatives.Any(relations => relations.All(relation => relation.Holds(operands)))) return form;
        }
        return PluralForm.Other;
    }

    private static IReadOnlyList<IReadOnlyList<Relation>> Alternatives(string condition) =>
        [.. condition.Split(" or ").Select(alternative => (IReadOnlyList<Relation>)[.. alternative.Split(" and ").Select(Relation.Read)])];

    private sealed record Operands(decimal Number, decimal Integer, int Digits, decimal Fraction, decimal TrimmedFraction)
    {
        public static Operands? Of(object? count)
        {
            if (count is not (int or long or short or byte or uint or ulong or ushort or sbyte or double or float or decimal)) return null;
            if (count is double and (> 1e15 or < -1e15 or double.NaN) || count is float and (> 1e15f or < -1e15f or float.NaN)) return null;
            var number = Math.Abs(Convert.ToDecimal(count, CultureInfo.InvariantCulture));
            var written = number.ToString(CultureInfo.InvariantCulture);
            var point = written.IndexOf('.', StringComparison.Ordinal);
            if (point < 0) return new Operands(number, number, 0, 0, 0);
            var fraction = written[(point + 1)..];
            return new Operands(number, decimal.Truncate(number), fraction.Length, Whole(fraction), Whole(fraction.TrimEnd('0')));
        }

        public decimal Value(char operand) => operand switch
        {
            'n' => Number,
            'i' => Integer,
            'v' => Digits,
            'f' => Fraction,
            't' => TrimmedFraction,
            _ => 0,
        };

        private static decimal Whole(string digits) => digits.Length == 0 ? 0 : decimal.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
    }

    private sealed record Relation(char Operand, decimal? Modulus, bool Negated, IReadOnlyList<(decimal From, decimal To)> Ranges)
    {
        public static Relation Read(string written)
        {
            var parts = written.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var modulus = parts[1] == "%" ? decimal.Parse(parts[2], CultureInfo.InvariantCulture) : (decimal?)null;
            return new Relation(parts[0][0], modulus, parts[^2] == "!=", [.. parts[^1].Split(',').Select(Range)]);
        }

        public bool Holds(Operands operands)
        {
            var value = operands.Value(Operand);
            if (Modulus is { } modulus) value %= modulus;
            return Negated != Ranges.Any(range => range.From == range.To ? value == range.From : decimal.IsInteger(value) && value >= range.From && value <= range.To);
        }

        private static (decimal From, decimal To) Range(string written)
        {
            var bounds = written.Split("..");
            return (decimal.Parse(bounds[0], CultureInfo.InvariantCulture), decimal.Parse(bounds[^1], CultureInfo.InvariantCulture));
        }
    }
}
