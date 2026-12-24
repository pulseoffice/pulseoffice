namespace PulseOffice.Formulas;

public interface IFormulaBaseline
{
    double DescentShare(string expression, double fontSize);
}

public sealed class FormulaBaseline(IFormulaParser parser, IFormulaLayout layout) : IFormulaBaseline
{
    public double DescentShare(string expression, double fontSize)
    {
        var box = layout.Measure(parser.Parse(expression).Root, fontSize);
        if (box.Height <= 0) return 0;
        var inset = FormulaFrame.Inset(fontSize);
        return Math.Clamp((box.Depth + inset) / (box.Height + (inset * 2)), 0, 1);
    }
}
