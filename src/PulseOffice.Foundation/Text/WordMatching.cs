using System.Diagnostics.CodeAnalysis;

namespace PulseOffice.Foundation.Text;

public interface IWordMatch : IEqualityComparer<string>
{
    bool IsCaseOnly { get; }

    bool StartsAt(string text, int index, string word);
}

public interface IWordMatching
{
    IWordMatch For(string? language);
}

public sealed class WordMatching(ILanguageCultures cultures) : IWordMatching
{
    private readonly CaseOnlyMatch _caseOnly = new();
    private readonly FoldedLetterMatch _anyI = new(new DottedLetters());
    private readonly FoldedLetterMatch _anyAccent = new(new GreekLetters());

    public WordMatching() : this(new LanguageCultures())
    {
    }

    public IWordMatch For(string? language) => cultures.DistinguishesDottedI(language) ? _anyI : IsGreek(language) ? _anyAccent : _caseOnly;

    private static bool IsGreek(string? language) =>
        language is not null && (language.Equals("el", StringComparison.OrdinalIgnoreCase) || language.StartsWith("el-", StringComparison.OrdinalIgnoreCase));

    private sealed class CaseOnlyMatch : IWordMatch
    {
        public bool IsCaseOnly => true;

        public bool Equals(string? x, string? y) => string.Equals(x, y, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode([DisallowNull] string obj) => StringComparer.OrdinalIgnoreCase.GetHashCode(obj);

        public bool StartsAt(string text, int index, string word) =>
            index + word.Length <= text.Length && string.Compare(text, index, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0;
    }

    private interface ILetterFolding
    {
        char Fold(char letter);
    }

    private sealed class DottedLetters : ILetterFolding
    {
        public char Fold(char letter) => letter is 'i' or '\u0130' or '\u0131' ? 'I' : char.ToUpperInvariant(letter);
    }

    private sealed class GreekLetters : ILetterFolding
    {
        private const string Marked = "ΆΈΉΊΌΎΏΪΫΐΰς";
        private const string Plain = "ΑΕΗΙΟΥΩΙΥΙΥΣ";

        public char Fold(char letter)
        {
            var capital = char.ToUpperInvariant(letter);
            var at = Marked.IndexOf(capital, StringComparison.Ordinal);
            return at < 0 ? capital : Plain[at];
        }
    }

    private sealed class FoldedLetterMatch(ILetterFolding letters) : IWordMatch
    {
        public bool IsCaseOnly => false;

        public bool Equals(string? x, string? y) =>
            ReferenceEquals(x, y) || x is not null && y is not null && x.Length == y.Length && StartsAt(x, 0, y);

        public int GetHashCode([DisallowNull] string obj)
        {
            var hash = new HashCode();
            foreach (var letter in obj) hash.Add(letters.Fold(letter));
            return hash.ToHashCode();
        }

        public bool StartsAt(string text, int index, string word)
        {
            if (index + word.Length > text.Length) return false;
            for (var at = 0; at < word.Length; at++)
                if (letters.Fold(text[index + at]) != letters.Fold(word[at])) return false;
            return true;
        }
    }
}
