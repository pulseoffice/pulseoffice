using System.Text;

namespace PulseOffice.Sheets.Engine.Parsing;

public interface IReferenceUnionText
{
    IReadOnlyList<string> Parts(string text);

    string ToOperator(string formula, char separator = ';');

    string ToList(string formula, char separator = ';');
}

public sealed class ReferenceUnionText : IReferenceUnionText
{
    private const char Union = '~';

    public IReadOnlyList<string> Parts(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var inner = Unwrapped(text.Trim().TrimStart('=').Trim());
        var parts = new List<string>();
        var start = 0;
        var depth = 0;
        for (var index = 0; index < inner.Length; index++)
        {
            if (Skipped(inner, index) is var end && end > index)
            {
                index = end - 1;
                continue;
            }
            if (inner[index] is '(' or '{') depth++;
            else if (inner[index] is ')' or '}') depth--;
            else if (depth == 0 && inner[index] is Union or ';' or ',')
            {
                parts.Add(inner[start..index].Trim());
                start = index + 1;
            }
        }
        parts.Add(inner[start..].Trim());
        return parts;
    }

    public string ToOperator(string formula, char separator = ';')
    {
        ArgumentNullException.ThrowIfNull(formula);
        if (!formula.Contains(separator, StringComparison.Ordinal) || !formula.Contains('(', StringComparison.Ordinal)) return formula;

        var groups = new Stack<Group>();
        var marks = new List<int>();
        var dropped = new HashSet<int>();
        for (var index = 0; index < formula.Length; index++)
        {
            if (Skipped(formula, index) is var end && end > index)
            {
                index = end - 1;
                continue;
            }
            var character = formula[index];
            if (character is '(' or '{') groups.Push(new Group(index, character == '(' && !Calls(formula, index)));
            else if (character is ')' or '}' && groups.TryPop(out var closed))
            {
                if (!closed.IsUnion) continue;
                marks.AddRange(closed.Separators);
                if (!closed.HoldsOperators) dropped.UnionWith([closed.Opening, index]);
            }
            else if (groups.TryPeek(out var current))
            {
                if (character == separator) current.Separators.Add(index);
                else if (character != ' ' && Separates(character)) current.HoldsOperators = true;
            }
        }
        if (marks.Count == 0) return formula;

        var result = new StringBuilder(formula);
        foreach (var mark in marks) result[mark] = Union;
        foreach (var index in dropped.OrderDescending()) result.Remove(index, 1);
        return result.ToString();
    }

    private sealed class Group(int opening, bool isPlain)
    {
        public int Opening => opening;

        public List<int> Separators { get; } = [];

        public bool HoldsOperators { get; set; }

        public bool IsUnion => isPlain && Separators.Count > 0;
    }

    public string ToList(string formula, char separator = ';')
    {
        ArgumentNullException.ThrowIfNull(formula);
        while (Operator(formula, 0) is var at and >= 0)
        {
            var start = OperandStart(formula, at);
            var end = OperandEnd(formula, at + 1);
            var marks = new List<int> { at };
            while (end < formula.Length && formula[end] == Union)
            {
                marks.Add(end);
                end = OperandEnd(formula, end + 1);
            }

            var list = new StringBuilder(formula);
            foreach (var mark in marks) list[mark] = separator;
            var enclosed = start > 0 && formula[start - 1] == '(' && !Calls(formula, start - 1) && end < formula.Length && formula[end] == ')';
            if (!enclosed) list.Insert(end, ')').Insert(start, '(');
            formula = list.ToString();
        }
        return formula;
    }

    private string Unwrapped(string text)
    {
        while (text.Length > 1 && text[0] == '(' && Closing(text, 0) == text.Length - 1) text = text[1..^1].Trim();
        return text;
    }

    private int Operator(string text, int from)
    {
        for (var index = from; index < text.Length; index++)
        {
            if (Skipped(text, index) is var end && end > index) index = end - 1;
            else if (text[index] == Union) return index;
        }
        return -1;
    }

    private int OperandStart(string text, int end)
    {
        var start = 0;
        var openings = new Stack<int>();
        for (var index = 0; index < end; index++)
        {
            if (Skipped(text, index) is var after && after > index)
            {
                index = after - 1;
                continue;
            }
            if (text[index] is '(' or '{')
            {
                openings.Push(start);
                start = index + 1;
            }
            else if (text[index] is ')' or '}' && openings.Count > 0) start = openings.Pop();
            else if (Separates(text[index])) start = index + 1;
        }
        return start;
    }

    private int OperandEnd(string text, int start)
    {
        var index = start;
        while (index < text.Length)
        {
            if (Skipped(text, index) is var after && after > index) index = after;
            else if (text[index] is '(' or '{') index = Closing(text, index) is var closing and >= 0 ? closing + 1 : text.Length;
            else if (text[index] is ')' or '}' or Union || Separates(text[index])) return index;
            else index++;
        }
        return index;
    }

    private int Closing(string text, int opening)
    {
        var depth = 0;
        for (var index = opening; index < text.Length; index++)
        {
            if (Skipped(text, index) is var after && after > index)
            {
                index = after - 1;
                continue;
            }
            if (text[index] is '(' or '{') depth++;
            else if (text[index] is ')' or '}' && --depth == 0) return index;
        }
        return -1;
    }

    private bool Separates(char character) =>
        character is ';' or ',' or '|' or '=' or '<' or '>' or '&' or '+' or '-' or '*' or '/' or '^' or '%' or '@' || char.IsWhiteSpace(character);

    private bool Calls(string text, int opening) =>
        opening > 0 && (char.IsLetterOrDigit(text[opening - 1]) || text[opening - 1] is '_' or '.' or ')');

    private int Skipped(string text, int index)
    {
        if (text[index] is '"' or '\'')
        {
            var quote = text[index];
            for (var at = index + 1; at < text.Length; at++)
            {
                if (text[at] != quote) continue;
                if (at + 1 < text.Length && text[at + 1] == quote) at++;
                else return at + 1;
            }
            return text.Length;
        }
        if (text[index] != '[') return index;
        var depth = 0;
        for (var at = index; at < text.Length; at++)
        {
            if (text[at] == '[') depth++;
            else if (text[at] == ']' && --depth == 0) return at + 1;
        }
        return text.Length;
    }
}
