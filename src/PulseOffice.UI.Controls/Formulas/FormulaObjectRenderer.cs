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
    private const double RendererInset = 2;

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
        var inset = FormulaFrame.Inset(size);
        var fit = measured.Width <= 0 || measured.Height <= 0
            ? 1
            : Math.Max(0, Math.Min(bounds.Width / (measured.Width + inset * 2), bounds.Height / (measured.Height + inset * 2)));
        var inner = bounds.Deflate(Math.Max(0, (inset * fit) - RendererInset));
        formulas.Render(context, parsed, inner, Glyph(size * fit),
            new SolidColorBrush(Color.TryParse(formula.ColorHex, out var colour) ? colour : Colors.Black));
    }

    public PulseOffice.Foundation.Units.DocumentSize NaturalSize(FormulaObject formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var size = Glyph(formula.FontSize);
        var measured = formulas.Measure(Parsed(formula.Expression), size);
        var inset = FormulaFrame.Inset(size);
        return new PulseOffice.Foundation.Units.DocumentSize(
            PulseOffice.Foundation.Units.Twip.FromPoints(Math.Ceiling(measured.Width + inset * 2)),
            PulseOffice.Foundation.Units.Twip.FromPoints(Math.Ceiling(measured.Height + inset * 2)));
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
