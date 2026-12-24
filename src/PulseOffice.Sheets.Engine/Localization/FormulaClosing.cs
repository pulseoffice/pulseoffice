using System.Text;

namespace PulseOffice.Sheets.Engine.Localization;

public interface IFormulaClosing
{
    string MissingAtEnd(string formula);
}

public sealed class FormulaClosing : IFormulaClosing
{
    public string MissingAtEnd(string formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var open = new Stack<char>();
        var quote = '\0';
        foreach (var character in formula)
        {
            if (quote != '\0')
            {
                if (character == quote) quote = '\0';
                continue;
            }

            switch (character)
            {
                case '"' or '\'':
                    quote = character;
                    break;
                case '(':
                    open.Push(')');
                    break;
                case '{':
                    open.Push('}');
                    break;
                case ')' or '}' when open.Count > 0 && open.Peek() == character:
                    open.Pop();
                    break;
            }
        }

        var missing = new StringBuilder();
        if (quote == '"') missing.Append(quote);
        while (open.Count > 0) missing.Append(open.Pop());
        return missing.ToString();
    }
}
