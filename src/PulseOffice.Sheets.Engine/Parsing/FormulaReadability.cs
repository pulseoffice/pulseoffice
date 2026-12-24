namespace PulseOffice.Sheets.Engine.Parsing;

public interface IFormulaReadability
{
    bool Reads(string formula);
}

public sealed class FormulaReadability(IFormulaExpressionParser parser) : IFormulaReadability
{
    public FormulaReadability()
        : this(new FormulaParser())
    {
    }

    public bool Reads(string formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        try
        {
            parser.Parse(formula);
            return true;
        }
        catch (FormulaSyntaxException)
        {
            return false;
        }
    }
}
