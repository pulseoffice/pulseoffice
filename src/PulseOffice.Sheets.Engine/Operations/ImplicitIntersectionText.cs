using System.Text;
using PulseOffice.Sheets.Engine.Parsing;

namespace PulseOffice.Sheets.Engine.Operations;

public interface IImplicitIntersectionText
{
    string Explicit(string formula);
}

public sealed class ImplicitIntersectionText : IImplicitIntersectionText
{
    private readonly BinaryOperators _operators = new();

    public string Explicit(string formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        try
        {
            var marker = new Marker();
            var root = new FormulaParser().Parse(formula);
            var marked = marker.Mark(root);
            if (!marker.Changed) return formula;
            var builder = new StringBuilder("=");
            marked.Accept(new CanonicalFormulaPrinter(builder, _operators));
            return builder.ToString();
        }
        catch (FormulaSyntaxException)
        {
            return formula;
        }
    }

    private sealed class Marker : FormulaRewriter
    {
        public bool Changed { get; private set; }

        public FormulaNode Mark(FormulaNode node)
        {
            if (node is RangeNode { Range.IsSingleCell: false } or TableReferenceNode { Area: not TableArea.ThisRow })
            {
                Changed = true;
                return new UnaryNode(UnaryOperator.Single, node);
            }
            return node.Accept(this);
        }

        public override FormulaNode VisitReference(ReferenceNode node) => node;

        public override FormulaNode VisitRange(RangeNode node) => node;

        public override FormulaNode VisitUnary(UnaryNode node) =>
            node.Operator == UnaryOperator.Single ? node : node with { Operand = Mark(node.Operand) };

        public override FormulaNode VisitBinary(BinaryNode node) => node.Operator == BinaryOperator.ReferenceConcat
            ? node
            : node with { Left = Mark(node.Left), Right = Mark(node.Right) };
    }
}
