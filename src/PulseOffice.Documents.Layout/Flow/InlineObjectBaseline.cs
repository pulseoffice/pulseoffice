using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Formulas;

namespace PulseOffice.Documents.Layout.Flow;

public interface IInlineObjectBaseline
{
    double Descent(AnchoredObject item);
}

public sealed class FormulaInlineBaseline(IFormulaParser parser, IFormulaLayout layout) : IInlineObjectBaseline
{
    public double Descent(AnchoredObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Content is not EmbeddedContent { Value: FormulaObject formula }) return 0;
        var box = layout.Measure(parser.Parse(formula.Expression).Root, formula.FontSize);
        var inset = FormulaFrame.Inset(formula.FontSize);
        var height = item.Size.Height.ToPoints();
        if (box.Height <= 0 || height <= 0) return 0;
        return Math.Clamp(height * (box.Depth + inset) / (box.Height + (inset * 2)), 0, height);
    }
}
