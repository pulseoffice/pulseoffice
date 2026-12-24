using System.Numerics;
using PulseOffice.Sheets.Engine.Evaluation.Functions.Numerics;
using PulseOffice.Sheets.Values;
using M = System.Math;
using F = PulseOffice.Sheets.Engine.Evaluation.Functions.FunctionBuilder;

namespace PulseOffice.Sheets.Engine.Evaluation.Functions.Providers;

internal static class ComplexFunctionBodies
{
    private static readonly Dictionary<string, Func<Complex, double>> Scalars = new(StringComparer.Ordinal)
    {
        ["IMREAL"] = z => z.Real,
        ["IMAGINARY"] = z => z.Imaginary,
        ["IMABS"] = Complex.Abs,
        ["IMARGUMENT"] = z => z == Complex.Zero ? double.NaN : z.Phase,
    };

    private static readonly Dictionary<string, Func<Complex, Complex>> Transforms = new(StringComparer.Ordinal)
    {
        ["IMCONJUGATE"] = Complex.Conjugate,
        ["IMEXP"] = Complex.Exp,
        ["IMLN"] = Complex.Log,
        ["IMLOG10"] = z => new Complex(M.Log10(Complex.Abs(z)), z.Phase / M.Log(10)),
        ["IMLOG2"] = z => new Complex(M.Log2(Complex.Abs(z)), z.Phase / M.Log(2)),
        ["IMSQRT"] = Complex.Sqrt,
        ["IMSIN"] = Complex.Sin,
        ["IMCOS"] = Complex.Cos,
        ["IMTAN"] = Complex.Tan,
        ["IMSINH"] = Complex.Sinh,
        ["IMCOSH"] = Complex.Cosh,
        ["IMCOT"] = z => Complex.Cos(z) / Complex.Sin(z),
        ["IMSEC"] = z => Complex.One / Complex.Cos(z),
        ["IMCSC"] = z => Complex.One / Complex.Sin(z),
        ["IMSECH"] = z => Complex.One / Complex.Cosh(z),
        ["IMCSCH"] = z => Complex.One / Complex.Sinh(z),
    };

    public static CellValue Invoke(string name, ArgumentReader r) => name switch
    {
        "COMPLEX" => Compose(r),
        "IMSUM" => Accumulate(r, (a, b) => a + b, Complex.Zero),
        "IMPRODUCT" => Accumulate(r, (a, b) => a * b, Complex.One),
        "IMSUB" => Binary(r, (a, b) => a - b),
        "IMDIV" => Binary(r, (a, b) => b == Complex.Zero ? Complex.NaN : a / b),
        "IMPOWER" => Power(r),
        _ when Scalars.TryGetValue(name, out var scalar) => Scalar(r, scalar),
        _ when Transforms.TryGetValue(name, out var transform) => Transform(r, transform),
        _ => F.Invalid(),
    };

    private static CellValue Compose(ArgumentReader r)
    {
        var real = r.Number(0);
        var imaginary = r.Number(1);
        var suffix = r.Text(2, "i");
        if (r.HasError) return r.Error;
        if (suffix is not ("i" or "j")) return F.Invalid();
        return CellValue.Text(ComplexNotation.Format(new Complex(real, imaginary), suffix));
    }

    private static CellValue Power(ArgumentReader r)
    {
        var value = ParseArgument(r, 0);
        var exponent = r.Number(1);
        if (r.HasError || value is null) return r.HasError ? r.Error : F.Invalid();
        if (value.Value.Value == Complex.Zero && exponent <= 0) return F.OutOfDomain();
        return Shown(Complex.Pow(value.Value.Value, exponent), value.Value.Suffix);
    }

    private static CellValue Scalar(ArgumentReader r, Func<Complex, double> body)
    {
        var value = ParseArgument(r, 0);
        if (r.HasError) return r.Error;
        return value is null ? F.OutOfDomain() : F.Number(body(value.Value.Value));
    }

    private static CellValue Transform(ArgumentReader r, Func<Complex, Complex> body)
    {
        var value = ParseArgument(r, 0);
        if (r.HasError) return r.Error;
        if (value is null) return F.OutOfDomain();
        return Shown(body(value.Value.Value), value.Value.Suffix);
    }

    private static ComplexText? ParseArgument(ArgumentReader r, int index)
    {
        var text = r.Text(index);
        return r.HasError ? null : ComplexNotation.Parse(text);
    }

    private static CellValue Accumulate(ArgumentReader r, Func<Complex, Complex, Complex> combine, Complex seed)
    {
        var result = seed;
        char? suffix = null;
        for (var i = 0; i < r.Count; i++)
            foreach (var item in r.Values(i))
            {
                if (item.IsError) return item;
                if (item.IsEmpty) continue;
                if (ComplexNotation.Parse(r.TextOf(item)) is not { } value) return F.OutOfDomain();
                if (!Agree(ref suffix, value.Suffix)) return F.Invalid();
                result = combine(result, value.Value);
            }
        return Shown(result, suffix);
    }

    private static bool Agree(ref char? suffix, char? other)
    {
        if (other is null) return true;
        if (suffix is not null && suffix != other) return false;
        suffix = other;
        return true;
    }

    private static CellValue Shown(Complex value, char? suffix) =>
        double.IsFinite(value.Real) && double.IsFinite(value.Imaginary)
            ? CellValue.Text(ComplexNotation.Format(value, suffix == 'j' ? "j" : "i"))
            : F.OutOfDomain();

    private static CellValue Binary(ArgumentReader r, Func<Complex, Complex, Complex> combine)
    {
        var left = ParseArgument(r, 0);
        var right = ParseArgument(r, 1);
        if (r.HasError) return r.Error;
        if (left is null || right is null) return F.OutOfDomain();

        char? suffix = null;
        if (!Agree(ref suffix, left.Value.Suffix) || !Agree(ref suffix, right.Value.Suffix)) return F.Invalid();
        return Shown(combine(left.Value.Value, right.Value.Value), suffix);
    }
}
