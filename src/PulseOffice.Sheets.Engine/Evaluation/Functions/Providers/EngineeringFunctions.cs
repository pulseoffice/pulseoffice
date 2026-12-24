using PulseOffice.Sheets.Engine.Evaluation.Functions.Numerics;
using PulseOffice.Sheets.Values;
using M = System.Math;
using F = PulseOffice.Sheets.Engine.Evaluation.Functions.FunctionBuilder;

namespace PulseOffice.Sheets.Engine.Evaluation.Functions.Providers;

public sealed class EngineeringFunctions : IFunctionProvider
{
    public string Category => "Ingegneria";

    private const int MaxPlaces = 10;

    public IEnumerable<FunctionDefinition> GetFunctions()
    {
        var builder = new FunctionBuilder(Category);

        RegisterBaseConversions(builder);
        RegisterComplex(builder);
        RegisterBessel(builder);

        builder
            .Numeric2Optional("DELTA", 0, (a, b) => CellValue.Number(a == b ? 1 : 0))
            .Numeric2Optional("GESTEP", 0, (value, step) => CellValue.Number(value >= step ? 1 : 0))
            .Aggregate("MULTINOMIAL", numbers =>
            {
                var terms = numbers.Select(System.Math.Truncate).ToList();
                if (terms.Any(n => n < 0)) return F.OutOfDomain();
                var result = 1.0;
                var total = 0.0;
                foreach (var n in terms)
                {
                    total += n;
                    result *= SpreadsheetMath.Combinations(total, n);
                }
                return F.Number(result);
            })
            .Raw("SERIESSUM", 4, 4, r =>
            {
                var x = r.Number(0);
                var start = r.Number(1);
                var step = r.Number(2);
                if (r.HasError) return r.Error;

                var total = 0.0;
                var index = 0;
                foreach (var value in r.Values(3))
                {
                    if (value.IsError) return value;
                    if (value.Kind != ValueKind.Number) continue;
                    total += value.AsNumber() * M.Pow(x, start + index * step);
                    index++;
                }
                return F.Number(total);
            });

        return builder.Build();
    }

    private static void RegisterBaseConversions(FunctionBuilder builder)
    {
        (string Name, int From, int To)[] conversions =
        [
            ("BIN2DEC", 2, 10), ("BIN2OCT", 2, 8), ("BIN2HEX", 2, 16),
            ("OCT2DEC", 8, 10), ("OCT2BIN", 8, 2), ("OCT2HEX", 8, 16),
            ("DEC2BIN", 10, 2), ("DEC2OCT", 10, 8), ("DEC2HEX", 10, 16),
            ("HEX2DEC", 16, 10), ("HEX2BIN", 16, 2), ("HEX2OCT", 16, 8),
        ];

        foreach (var (name, from, to) in conversions)
            builder.Raw(name, 1, to == 10 ? 1 : 2, r =>
            {
                var text = from == 10 ? FormatDecimalInput(r) : r.Text(0).Trim();
                var places = r.Has(1) ? r.Integer(1) : (int?)null;
                if (r.HasError) return r.Error;

                var value = ParseSigned(text, from);
                if (value is null) return F.OutOfDomain();

                if (to == 10) return CellValue.Number(value.Value);
                return FormatSigned(value.Value, to, places);
            });
    }

    private static string FormatDecimalInput(ArgumentReader r) =>
    ((long)M.Truncate(r.Number(0))).ToString(System.Globalization.CultureInfo.InvariantCulture);

    private static long? ParseSigned(string text, int radix)
    {
        if (text.Length == 0) return 0;

        if (radix == 10)
            return long.TryParse(text, out var decimalValue)
                   && decimalValue is >= -549_755_813_888 and <= 549_755_813_887
                ? decimalValue : null;

        if (text.Length > MaxPlaces) return null;

        var magnitude = RadixConverter.FromBase(text, radix);
        if (magnitude is null) return null;

        var limit = (long)M.Pow(radix, MaxPlaces);
        var value = (long)magnitude.Value;

        return value >= limit / 2 ? value - limit : value;
    }

    private static CellValue FormatSigned(long value, int radix, int? places)
    {
        var limit = (long)M.Pow(radix, MaxPlaces);
        var half = limit / 2;

        if (value >= half || value < -half) return F.OutOfDomain();

        if (value < 0)

            return CellValue.Text(RadixConverter.ToBase(value + limit, radix));

        var text = RadixConverter.ToBase(value, radix);
        if (places is null) return CellValue.Text(text);
        if (places < text.Length || places > MaxPlaces) return F.OutOfDomain();

        return CellValue.Text(text.PadLeft(places.Value, '0'));
    }

    private static readonly (string Name, int Minimum, int Maximum)[] ComplexSignatures =
    [
        ("COMPLEX", 2, 3), ("IMSUM", 1, int.MaxValue), ("IMPRODUCT", 1, int.MaxValue), ("IMSUB", 2, 2), ("IMDIV", 2, 2), ("IMPOWER", 2, 2),
        ("IMREAL", 1, 1), ("IMAGINARY", 1, 1), ("IMABS", 1, 1), ("IMARGUMENT", 1, 1),
        ("IMCONJUGATE", 1, 1), ("IMEXP", 1, 1), ("IMLN", 1, 1), ("IMLOG10", 1, 1), ("IMLOG2", 1, 1), ("IMSQRT", 1, 1),
        ("IMSIN", 1, 1), ("IMCOS", 1, 1), ("IMTAN", 1, 1), ("IMSINH", 1, 1), ("IMCOSH", 1, 1),
        ("IMCOT", 1, 1), ("IMSEC", 1, 1), ("IMCSC", 1, 1), ("IMSECH", 1, 1), ("IMCSCH", 1, 1),
    ];

    private static void RegisterComplex(FunctionBuilder builder)
    {
        foreach (var (name, minimum, maximum) in ComplexSignatures)
            builder.Raw(name, minimum, maximum, r => ComplexFunctionBodies.Invoke(name, r));
    }

    private static void RegisterBessel(FunctionBuilder builder)
    {
        (string Name, Func<double, int, double> Body)[] bessel =
        [
            ("BESSELJ", BesselFunctions.J),
            ("BESSELI", BesselFunctions.I),
            ("BESSELY", BesselFunctions.Y),
            ("BESSELK", BesselFunctions.K),
        ];

        foreach (var (name, body) in bessel)
            builder.Numeric2(name, (x, order) =>
            {
                if (order < 0) return F.OutOfDomain();
                return F.Number(body(x, (int)M.Floor(order)));
            });
    }
}
