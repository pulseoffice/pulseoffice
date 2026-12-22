using Avalonia;
using Avalonia.Media;
using PulseOffice.Document.Embedding;
using PulseOffice.Formulas;

namespace PulseOffice.UI.Controls.Formulas;

public interface IFormulaObjectRenderer
{
    void Render(DrawingContext context, FormulaObject formula, Rect bounds);

    PulseOffice.Foundation.Units.DocumentSize NaturalSize(FormulaObject formula);
}

public sealed class FormulaObjectRenderer(IFormulaRenderer formulas, IFormulaParser parser) : IFormulaObjectRenderer
{
    private const double Margin = 2;

    private const double SmallestGlyph = 8;

    private const double LargestGlyph = 1638;

    private const int CachedExpressions = 256;

    private readonly Dictionary<string, MathFormula> _parsed = new(StringComparer.Ordinal);

    public void Render(DrawingContext context, FormulaObject formula, Rect bounds)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(formula);

        var parsed = Parsed(formula.Expression);
        var size = Glyph(formula.FontSize);
        var measured = formulas.Measure(parsed, size);
        var fit = measured.Width <= 0 || measured.Height <= 0
            ? 1
            : Math.Min((bounds.Width - Margin * 2) / measured.Width, (bounds.Height - Margin * 2) / measured.Height);
        formulas.Render(context, parsed, bounds, Glyph(size * Math.Max(0, fit)),
            new SolidColorBrush(Color.TryParse(formula.ColorHex, out var colour) ? colour : Colors.Black));
    }

    public PulseOffice.Foundation.Units.DocumentSize NaturalSize(FormulaObject formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var measured = formulas.Measure(Parsed(formula.Expression), Glyph(formula.FontSize));
        return new PulseOffice.Foundation.Units.DocumentSize(
            PulseOffice.Foundation.Units.Twip.FromPoints(Math.Ceiling(measured.Width + Margin * 2)),
            PulseOffice.Foundation.Units.Twip.FromPoints(Math.Ceiling(measured.Height + Margin * 2)));
    }

    private double Glyph(double size) =>
        double.IsFinite(size) ? Math.Clamp(size, SmallestGlyph, LargestGlyph) : SmallestGlyph;

    private MathFormula Parsed(string expression)
    {
        if (_parsed.TryGetValue(expression, out var known)) return known;
        if (_parsed.Count >= CachedExpressions) _parsed.Clear();
        return _parsed[expression] = parser.Parse(expression);
    }
}
