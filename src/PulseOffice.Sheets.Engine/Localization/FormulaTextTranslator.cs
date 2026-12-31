using System.Globalization;
using System.Text;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.Engine.Localization;

public interface IFormulaTextTranslator
{
    string ToLocal(string canonical, FormulaPunctuation local, Func<string, string> functionName, Func<string, string> bareName, IErrorNames errors);

    string ToCanonical(string typed, FormulaPunctuation local, Func<string, string> functionName, Func<string, string> bareName, IErrorNames errors);
}

public sealed class FormulaTextTranslator : IFormulaTextTranslator
{
    private const char CanonicalSeparator = ';';
    private const char CanonicalArrayRow = '|';
    private const string ParameterPrefix = "_xlpm.";

    private readonly Parsing.TableReferenceSyntax _tableReferences = new();
    private readonly Parsing.ReferenceUnionText _unions = new();

    private readonly CultureErrorNames _canonicalErrors = new(CultureInfo.InvariantCulture);

    public string ToLocal(string canonical, FormulaPunctuation local, Func<string, string> functionName, Func<string, string> bareName, IErrorNames errors)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        ArgumentNullException.ThrowIfNull(local);
        return Translate(_unions.ToList(canonical), local.Sheet, functionName, name => bareName(Parameter(name)), _tableReferences.Display, (_canonicalErrors, errors), (text, index, inArray) => text[index] switch
        {
            CanonicalSeparator => inArray ? local.ArrayColumn : local.Argument,
            CanonicalArrayRow when inArray => local.ArrayRow,
            '.' when IsDecimalPoint(text, index) => local.Decimal,
            _ => text[index],
        });
    }

    public string ToCanonical(string typed, FormulaPunctuation local, Func<string, string> functionName, Func<string, string> bareName, IErrorNames errors)
    {
        ArgumentNullException.ThrowIfNull(typed);
        ArgumentNullException.ThrowIfNull(local);
        return _unions.ToOperator(CanonicalSheets(Translate(typed, '.', functionName, bareName, reference => reference, (errors, _canonicalErrors), (text, index, inArray) =>
        {
            var character = text[index];
            if (local.Decimal != '.' && character == local.Decimal && IsDecimalPoint(text, index)) return '.';
            if (inArray && character == local.ArrayRow) return CanonicalArrayRow;
            if (character == CanonicalArrayRow && inArray) return CanonicalArrayRow;
            if (inArray && character == local.ArrayColumn) return CanonicalSeparator;
            if (!inArray && character == local.Argument) return CanonicalSeparator;
            if (character is ',' or ';') return CanonicalSeparator;
            return character;
        })));
    }

    private string CanonicalSheets(string text)
    {
        var builder = new StringBuilder(text.Length);
        var index = 0;
        while (index < text.Length)
        {
            var character = text[index];
            if (character == '"')
            {
                var end = QuotedEnd(text, index, '"');
                builder.Append(text, index, end - index);
                index = end;
                continue;
            }
            if (character == '\'')
            {
                var end = QuotedEnd(text, index, '\'');
                if (end < text.Length && text[end] is '!' or '.' && StartsReference(text, end + 1))
                {
                    builder.Append('\'').Append(BookNamed(_owners.BookFirst(text[(index + 1)..(end - 1)]), text, end + 1)).Append("'.");
                    index = end + 1;
                }
                else
                {
                    builder.Append(text, index, end - index);
                    index = end;
                }
                continue;
            }
            if (character == '#')
            {
                var end = index + 1;
                while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '/' or '!' or '?' or '_')) end++;
                builder.Append(text, index, end - index);
                index = end;
                continue;
            }
            if (character == '[')
            {
                if (IsNamePart(Previous(text, index)) || Previous(text, index) == '.')
                {
                    var close = _tableReferences.End(text, index);
                    builder.Append(text, index, close - index);
                    index = close;
                    continue;
                }
                if (BracketedBook(text, index) is { } book)
                {
                    builder.Append('\'').Append(book.Name.Replace("'", "''", StringComparison.Ordinal)).Append("'.");
                    index = book.Reference;
                    continue;
                }
            }
            if (IsNameStart(character) && !IsNamePart(Previous(text, index)) && Previous(text, index) != '.')
            {
                var end = index + 1;
                while (end < text.Length && (IsNamePart(text[end]) || text[end] == '.')) end++;
                if (end < text.Length && text[end] == '!' && StartsReference(text, end + 1))
                {
                    var owner = text[index..end];
                    if (BookNamed(owner, text, end + 1) is var book && book != owner) builder.Append('\'').Append(book).Append("'.");
                    else builder.Append(owner).Append('.');
                    index = end + 1;
                    continue;
                }
                builder.Append(text, index, end - index);
                index = end;
                continue;
            }
            builder.Append(character);
            index++;
        }
        return builder.ToString();
    }

    private (string Name, int Reference)? BracketedBook(string text, int open)
    {
        var close = text.IndexOf(']', open);
        if (close < open + 2) return null;
        var sheetEnd = close + 1;
        while (sheetEnd < text.Length && (IsNamePart(text[sheetEnd]) || text[sheetEnd] == ' ')) sheetEnd++;
        if (sheetEnd >= text.Length || text[sheetEnd] is not ('!' or '.') || !StartsReference(text, sheetEnd + 1)) return null;
        if (sheetEnd == close + 1 && (text[sheetEnd] != '!' || Cells.IsMatch(text, sheetEnd + 1))) return null;
        return (text[open..sheetEnd], sheetEnd + 1);
    }

    private static readonly System.Text.RegularExpressions.Regex Cells = new(@"\G\$?[A-Za-z]{1,3}(?:\$?[0-9]{1,7}|:)(?![\p{L}\p{Nd}_.])|\G\$?[A-Za-z]{1,3}:",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant | System.Text.RegularExpressions.RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    private readonly Parsing.ExternalSheetOwner _owners = new();

    private string BookNamed(string owner, string text, int reference) =>
        Cells.IsMatch(text, reference) ? owner : _owners.Bracketed(owner);

    private bool StartsReference(string text, int index) =>
        index < text.Length && (char.IsAsciiLetterOrDigit(text[index]) || text[index] == '$');

    private string Parameter(string name) =>
        name.StartsWith(ParameterPrefix, StringComparison.OrdinalIgnoreCase) ? name[ParameterPrefix.Length..] : name;

    private string Translate(string text, char sheet, Func<string, string> functionName, Func<string, string> otherName, Func<string, string> tableReference, (IErrorNames From, IErrorNames To) errors, Func<string, int, bool, char> punctuation)
    {
        var builder = new StringBuilder(text.Length);
        var arrayDepth = 0;
        var index = 0;
        while (index < text.Length)
        {
            var character = text[index];
            if (character is '"' or '\'')
            {
                var end = QuotedEnd(text, index, character);
                builder.Append(text, index, end - index);
                index = end;
                if (character == '\'' && sheet != '.' && end < text.Length && text[end] == '.')
                {
                    builder.Append(sheet);
                    index++;
                }
                continue;
            }
            if (character == '#')
            {
                if (errors.From.At(text, index) is { } error)
                {
                    builder.Append(errors.To.Name(error.Error));
                    index += error.Length;
                    continue;
                }
                var end = index + 1;
                while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] is '/' or '!' or '?' or '_' or '.')) end++;
                builder.Append(text, index, end - index);
                index = end;
                continue;
            }
            if (IsNameStart(character) && !IsNamePart(Previous(text, index)))
            {
                var end = index + 1;
                while (end < text.Length && (IsNamePart(text[end]) || text[end] == '.')) end++;
                var name = text[index..end];
                if (end < text.Length && text[end] == '[')
                {
                    var close = _tableReferences.End(text, end);
                    builder.Append(tableReference(text[index..close]));
                    index = close;
                    continue;
                }
                if (end < text.Length && text[end] == '!' && StartsReference(text, end + 1))
                {
                    builder.Append(name);
                    index = end;
                    continue;
                }
                var called = end < text.Length && text[end] == '(';
                if (!called && sheet != '.' && SheetQualified(name, end < text.Length && text[end] == ':') is { } dot)
                    builder.Append(name, 0, dot).Append(sheet).Append(name, dot + 1, name.Length - dot - 1);
                else builder.Append(called ? functionName(name.ToUpperInvariant()) : otherName(name));
                index = end;
                continue;
            }
            if (character == '{') arrayDepth++;
            if (character == '}' && arrayDepth > 0) arrayDepth--;
            builder.Append(punctuation(text, index, arrayDepth > 0));
            index++;
        }
        return builder.ToString();
    }

    private int QuotedEnd(string text, int start, char quote)
    {
        var index = start + 1;
        while (index < text.Length)
        {
            if (text[index] == quote)
            {
                if (index + 1 < text.Length && text[index + 1] == quote) { index += 2; continue; }
                return index + 1;
            }
            index++;
        }
        return text.Length;
    }

    private bool IsDecimalPoint(string text, int index)
    {
        if (index + 1 >= text.Length || !char.IsAsciiDigit(text[index + 1])) return false;
        var start = index;
        while (start > 0 && char.IsAsciiDigit(text[start - 1])) start--;
        return start < index && !IsNamePart(Previous(text, start)) && Previous(text, start) != '.';
    }

    private int? SheetQualified(string name, bool startsRange)
    {
        var dot = name.LastIndexOf('.');
        if (dot <= 0) return null;
        var rest = name[(dot + 1)..].Replace("$", string.Empty, StringComparison.Ordinal);
        var letters = rest.TakeWhile(char.IsAsciiLetter).Count();
        var digits = rest.Length - letters;
        var cell = letters is >= 1 and <= 3 && digits > 0 && rest[letters..].All(char.IsAsciiDigit);
        var line = startsRange && rest.Length > 0 && (letters == rest.Length && letters <= 3 || letters == 0 && rest.All(char.IsAsciiDigit));
        return cell || line ? dot : null;
    }

    private char Previous(string text, int index) => index > 0 ? text[index - 1] : ' ';

    private bool IsNameStart(char character) => char.IsLetter(character) || character is '_' or '$';

    private bool IsNamePart(char character) => NameLetters.Holds(character) || character is '_' or '$';
}
