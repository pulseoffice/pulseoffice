using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Formulas;

namespace PulseOffice.Documents.Layout.Flow;

public interface IInlineObjectBaseline
{
    double Descent(AnchoredObject item);
}

public sealed class FormulaInlineBaseline(IFormulaBaseline baseline) : IInlineObjectBaseline
{
    public double Descent(AnchoredObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Content is not EmbeddedContent { Value: FormulaObject formula }) return 0;
        return Math.Max(0, item.Size.Height.ToPoints()) * baseline.DescentShare(formula.Expression, formula.FontSize);
    }
}
