using System.Globalization;
using System.Text;
using PulseOffice.Foundation.Text;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record FlashFillRow(IReadOnlyList<string> Sources, string? Example);

public interface IFlashFillInference
{
    IReadOnlyList<string?>? Infer(IReadOnlyList<FlashFillRow> rows);
}

public sealed class FlashFillInference : IFlashFillInference
{
    private const int CandidateLimit = 4000;

    public IReadOnlyList<string?>? Infer(IReadOnlyList<FlashFillRow> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var examples = rows.Where(row => row.Example is { Length: > 0 }).ToList();
        if (examples.Count == 0) return null;

        var candidates = new List<FlashFillProgram>();
        Enumerate(new FlashFillSources(examples[0].Sources), examples[0].Example!, 0, [], candidates);
        var chosen = candidates
            .Where(program => program.UsesSource)
            .OrderBy(program => program.SplitWords)
            .ThenBy(program => program.LiteralLength)
            .ThenBy(program => program.Parts.Count)
            .FirstOrDefault(program => examples.All(example => program.Apply(new FlashFillSources(example.Sources)) == example.Example));
        return chosen is null ? null : [.. rows.Select(row => row.Example is { Length: > 0 } ? null : chosen.Apply(new FlashFillSources(row.Sources)))];
    }

    private void Enumerate(FlashFillSources sources, string output, int position, List<FlashFillPart> parts, List<FlashFillProgram> found)
    {
        if (found.Count >= CandidateLimit) return;
        if (position == output.Length)
        {
            found.Add(new FlashFillProgram([.. parts]));
            return;
        }

        foreach (var piece in sources.Pieces())
        {
            if (piece.Apply(sources) is not { Length: > 0 } value || !output.AsSpan(position).StartsWith(value, StringComparison.Ordinal)) continue;
            parts.Add(piece);
            Enumerate(sources, output, position + value.Length, parts, found);
            parts.RemoveAt(parts.Count - 1);
            if (found.Count >= CandidateLimit) return;
        }

        var character = output[position].ToString();
        if (parts.Count > 0 && parts[^1] is FlashFillLiteral previous)
        {
            parts[^1] = new FlashFillLiteral(previous.Text + character);
            Enumerate(sources, output, position + 1, parts, found);
            parts[^1] = previous;
        }
        else
        {
            parts.Add(new FlashFillLiteral(character));
            Enumerate(sources, output, position + 1, parts, found);
            parts.RemoveAt(parts.Count - 1);
        }
    }
}

public enum FlashFillCase { AsIs, Upper, Lower, Proper }

public abstract record FlashFillPart
{
    public abstract string? Apply(FlashFillSources sources);
}

public sealed record FlashFillLiteral(string Text) : FlashFillPart
{
    public override string? Apply(FlashFillSources sources) => Text;
}

public sealed record FlashFillPiece(int Column, int Word, bool Initial, FlashFillCase Case) : FlashFillPart
{
    private static readonly IDocumentCapitals _capitals = new DocumentCapitals();

    public override string? Apply(FlashFillSources sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Word(Column, Word) is not { Length: > 0 } text) return null;
        if (Initial) text = text[..1];
        return Case switch
        {
            FlashFillCase.Upper => _capitals.Capitals(text, CultureInfo.CurrentCulture),
            FlashFillCase.Lower => text.ToLower(CultureInfo.CurrentCulture),
            FlashFillCase.Proper => _capitals.Initial(text[..1], CultureInfo.CurrentCulture) + text[1..].ToLower(CultureInfo.CurrentCulture),
            _ => text,
        };
    }
}

public sealed class FlashFillProgram(IReadOnlyList<FlashFillPart> parts)
{
    public IReadOnlyList<FlashFillPart> Parts => parts;

    public bool UsesSource => parts.Any(part => part is FlashFillPiece);

    public int SplitWords => Enumerable.Range(0, parts.Count).Count(index => parts[index] is FlashFillPiece
        && ((index > 0 && parts[index - 1] is FlashFillLiteral { Text: var before } && char.IsLetter(before[^1]))
            || (index < parts.Count - 1 && parts[index + 1] is FlashFillLiteral { Text: var after } && char.IsLetter(after[0]))));

    public int LiteralLength => parts.OfType<FlashFillLiteral>().Sum(literal => literal.Text.Length);

    public string? Apply(FlashFillSources sources)
    {
        var builder = new StringBuilder();
        foreach (var part in parts)
        {
            if (part.Apply(sources) is not { } text) return null;
            builder.Append(text);
        }
        return builder.Length == 0 ? null : builder.ToString();
    }
}

public sealed class FlashFillSources
{
    private static readonly FlashFillCase[] Cases = [FlashFillCase.AsIs, FlashFillCase.Proper, FlashFillCase.Upper, FlashFillCase.Lower];

    private readonly IReadOnlyList<string> _texts;
    private readonly List<string>[] _words;

    public FlashFillSources(IReadOnlyList<string> texts)
    {
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        _words = [.. texts.Select(Split)];
    }

    public string? Word(int column, int word)
    {
        if (column < 0 || column >= _texts.Count) return null;
        if (word == 0) return _texts[column];
        var words = _words[column];
        var index = word > 0 ? word - 1 : words.Count + word;
        return index >= 0 && index < words.Count ? words[index] : null;
    }

    public IEnumerable<FlashFillPiece> Pieces()
    {
        for (var column = 0; column < _texts.Count; column++)
        {
            var count = _words[column].Count;
            IEnumerable<int> selectors = [0, .. Enumerable.Range(1, count), .. Enumerable.Range(1, count).Select(index => -index)];
            foreach (var word in selectors)
                foreach (var initial in (bool[])[false, true])
                    foreach (var letterCase in Cases)
                        yield return new FlashFillPiece(column, word, initial, letterCase);
        }
    }

    private List<string> Split(string text)
    {
        var words = new List<string>();
        var start = -1;
        for (var index = 0; index <= text.Length; index++)
        {
            var inWord = index < text.Length && char.IsLetterOrDigit(text[index]);
            if (inWord && start < 0) start = index;
            else if (!inWord && start >= 0)
            {
                words.Add(text[start..index]);
                start = -1;
            }
        }
        return words;
    }
}
