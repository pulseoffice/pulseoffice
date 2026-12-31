using System.Text.RegularExpressions;

namespace PulseOffice.Formats.Odf;

public sealed class OdfFormulaSyntax : FormulaDialect
{
    private readonly OdfFunctionNames _functions = new();
    private readonly OdfBookUris _uris = new();
    private readonly SingleValueOperatorSyntax _single = new();

    protected override FunctionNameTable? Functions => _functions;

    private const string OdfPrefix = "of:=";

    private static readonly Regex OdfReference = new(
        @"\[(?<sheet>\$?(?:'(?:[^']|'')*'|[^\].':]*))\.(?<start>\$?[A-Z]+\$?[0-9]+)(?::(?<endSheet>\$?(?:'(?:[^']|'')*'|[^\].':]*))\.(?<end>\$?[A-Z]+\$?[0-9]+))?\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex OurReference = new(
        @"(?<![A-Za-z0-9_.$!'])(?:(?<sheet>'(?:[^']|'')+'|[A-Za-z_][A-Za-z0-9_]*)[.!])?(?<start>\$?[A-Z]{1,3}\$?[0-9]{1,7})(?::(?:(?<endSheet>'(?:[^']|'')+'|[A-Za-z_][A-Za-z0-9_]*)[.!])?(?<end>\$?[A-Z]{1,3}\$?[0-9]{1,7}))?(?![A-Za-z0-9_(])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex OdfWhole = new(
        @"\[(?<sheet>\$?(?:'(?:[^']|'')*'|[^\].':]*))\.(?<start>\$?[A-Z]+|\$?[0-9]+):(?<endSheet>\$?(?:'(?:[^']|'')*'|[^\].':]*))\.(?<end>\$?[A-Z]+|\$?[0-9]+)\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex OurWhole = new(
        @"(?<![A-Za-z0-9_.$!'\[])(?:(?<sheet>'(?:[^']|'')+'|[A-Za-z_][A-Za-z0-9_]*)[.!])?(?<start>\$?[A-Z]{1,3}|\$?[0-9]{1,7}):(?<end>\$?[A-Z]{1,3}|\$?[0-9]{1,7})(?![A-Za-z0-9_(.!])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex OdfSpill = new(
        @"_xlfn\.ANCHORARRAY\(\s*(?<reference>\[[^\]]+\])\s*\)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromSeconds(1));

    private static readonly Regex DeletedReference = new(
        @"\[[^\[\]]*#REF![^\[\]]*\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex ExportedSpill = new(
        @"(?<reference>\[[^\]]+\])#",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private const string Cell = @"\$?[A-Z]{1,3}\$?[0-9]{1,7}";

    private static readonly Regex OdfExternal = new(
        $@"\[\$?'(?<book>(?:[^']|'')+)'#\$?(?<sheet>'(?:[^']|'')+'|[^.\]]+)\.(?<start>{Cell})(?::(?:\$?(?:'(?:[^']|'')+'|[^.\]]+))?\.(?<end>{Cell}))?\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private const string Line = @"\$?[A-Z]{1,3}|\$?[0-9]{1,7}";

    private static readonly Regex OdfExternalLines = new(
        $@"\[\$?'(?<book>(?:[^']|'')+)'#\$?(?<sheet>'(?:[^']|'')+'|[^.\]]+)\.(?<start>{Line}):(?:\$?(?:'(?:[^']|'')+'|[^.\]]+))?\.(?<end>{Line})\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex OdfBracketedName = new(
        @"\[\$?'(?<book>(?:[^']|'')+)'#(?:\$?(?<sheet>'(?:[^']|'')+'|[^.\]$']+)\.)?\$\$(?:'(?<name>(?:[^']|'')+)'|(?<name>[^\]']+))\]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex OdfExternalName = new(
        @"(?<!\[\$?)'(?<book>(?:[^']|'')+)'#(?:\$?(?<sheet>'(?:[^']|'')+'|[^.\]$;()'""\s]+)\.)?(?:\$\$)?(?<name>[\p{L}_\\][\p{L}\p{M}\p{Nd}_\\]*)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex OurExternalName = new(
        @"'\[(?<book>[^\]']*(?:''[^\]']*)*)\](?<sheet>(?:[^']|'')*)'[.!](?<name>[\p{L}_\\][\p{L}\p{M}\p{Nd}_.\\]*)(?![\p{L}\p{Nd}_$:(])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    private static readonly Regex OurExternal = new(
        $@"'\[(?<book>[^\]']*(?:''[^\]']*)*)\](?<sheet>(?:[^']|'')+)'[.!](?:(?<start>{Cell})(?::(?<end>{Cell}))?(?![\p{{L}}\p{{Nd}}_.])|(?<start>{Line}):(?<end>{Line}))",
        RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    protected override string Prefix => OdfPrefix;

    protected override bool ImportsOutsideQuotes => false;

    public string ToOdf(string internalFormula) => FromInternal(internalFormula);

    public string ToOdfExpression(string internalFormula) => ToOdf(internalFormula)[OdfPrefix.Length..];

    public string ToInternalExpression(string odfExpression) =>
        ToInternal(OdfPrefix + odfExpression)?.TrimStart('=') ?? string.Empty;

    protected override string Prepare(string formula) => _single.Export(formula);

    protected override string Export(string segment) => ExportedSpill.Replace(ExportExternal(segment), match =>
        $"_xlfn.ANCHORARRAY({match.Groups["reference"].Value})");

    private string ExportExternal(string segment)
    {
        var books = new List<string>();
        string Kept(string text)
        {
            books.Add(text);
            return $"\u0001{books.Count - 1}\u0001";
        }
        var marked = OurExternal.Replace(segment, match =>
        {
            var book = _uris.Of(match.Groups["book"].Value.Replace("''", "'", StringComparison.Ordinal));
            var sheet = match.Groups["sheet"].Value.Replace("''", "'", StringComparison.Ordinal);
            var end = match.Groups["end"].Success ? $":.{match.Groups["end"].Value}" : string.Empty;
            return Kept($"['{book.Replace("'", "''", StringComparison.Ordinal)}'#${Quote(sheet)}.{match.Groups["start"].Value}{end}]");
        });
        marked = OurExternalName.Replace(marked, match =>
        {
            var book = _uris.Of(match.Groups["book"].Value.Replace("''", "'", StringComparison.Ordinal));
            var sheet = match.Groups["sheet"].Value.Replace("''", "'", StringComparison.Ordinal);
            return Kept($"['{book.Replace("'", "''", StringComparison.Ordinal)}'#{(sheet.Length > 0 ? $"${Quote(sheet)}." : string.Empty)}$$'{match.Groups["name"].Value}']");
        });
        var exported = ExportReferences(marked);
        for (var index = 0; index < books.Count; index++) exported = exported.Replace($"\u0001{index}\u0001", books[index], StringComparison.Ordinal);
        return exported;
    }

    private string ExportReferences(string segment) => OurReference.Replace(OurWhole.Replace(segment, match =>
        SameKind(match.Groups["start"].Value, match.Groups["end"].Value)
            ? $"[{Exported(match.Groups["sheet"].Value)}.{match.Groups["start"].Value}:.{match.Groups["end"].Value}]"
            : match.Value), match =>
    {
        var reference = $"[{Exported(match.Groups["sheet"].Value)}.{match.Groups["start"].Value}";
        if (match.Groups["endSheet"].Success) reference += $":{Exported(match.Groups["endSheet"].Value)}.{match.Groups["end"].Value}";
        else if (match.Groups["end"].Success) reference += $":.{match.Groups["end"].Value}";
        return reference + "]";
    });

    protected override string Import(string segment) => OdfWhole.Replace(ImportCells(DeletedReference.Replace(OdfSpill.Replace(ImportExternal(_single.Import(segment)), match => match.Groups["reference"].Value + "#"), "#REF!")), match =>
    {
        if (!SameKind(match.Groups["start"].Value, match.Groups["end"].Value)) return match.Value;
        var sheet = Unquote(match.Groups["sheet"].Value.TrimStart('$'));
        var qualifier = string.IsNullOrEmpty(sheet) ? string.Empty : Quote(sheet) + ".";
        return qualifier + match.Groups["start"].Value + ":" + match.Groups["end"].Value;
    });

    private string ImportExternal(string segment) => OdfExternal.Replace(ImportLines(ImportNames(segment)), match =>
    {
        var sheet = Unquote(match.Groups["sheet"].Value);
        var book = match.Groups["book"].Value;
        var end = match.Groups["end"].Success ? ":" + match.Groups["end"].Value : string.Empty;
        return $"'[{book}]{sheet.Replace("'", "''", StringComparison.Ordinal)}'.{match.Groups["start"].Value}{end}";
    });

    private string ImportLines(string segment) => OdfExternalLines.Replace(segment, match =>
        SameKind(match.Groups["start"].Value, match.Groups["end"].Value)
            ? $"'[{match.Groups["book"].Value}]{Unquote(match.Groups["sheet"].Value).Replace("'", "''", StringComparison.Ordinal)}'.{match.Groups["start"].Value}:{match.Groups["end"].Value}"
            : match.Value);

    private string ImportNames(string segment) => !segment.Contains("'#", StringComparison.Ordinal) ? segment : OdfExternalName.Replace(OdfBracketedName.Replace(segment, OurName), OurName);

    private string OurName(Match match) =>
        $"'[{match.Groups["book"].Value}]{Unquote(match.Groups["sheet"].Value).Replace("'", "''", StringComparison.Ordinal)}'.{match.Groups["name"].Value}";

    private bool SameKind(string start, string end) =>
        char.IsAsciiDigit(start.TrimStart('$')[0]) == char.IsAsciiDigit(end.TrimStart('$')[0]);

    private string ImportCells(string segment) => OdfReference.Replace(segment, match =>
    {
        var sheet = Unquote(match.Groups["sheet"].Value.TrimStart('$'));
        var endSheet = Unquote(match.Groups["endSheet"].Value.TrimStart('$'));
        var endQualifier = endSheet.Length > 0 && !string.Equals(endSheet, sheet, StringComparison.Ordinal) ? Quote(endSheet) + "." : string.Empty;
        var end = match.Groups["end"].Success ? ":" + endQualifier + match.Groups["end"].Value : string.Empty;
        var qualifier = string.IsNullOrEmpty(sheet) ? string.Empty : Quote(sheet) + ".";
        return qualifier + match.Groups["start"].Value + end;
    });

    private string Exported(string sheet) =>
        sheet.Length == 0 || sheet.StartsWith('\'') ? sheet : Quote(sheet);

    private string Unquote(string sheet) =>
        sheet.Length >= 2 && sheet[0] == '\'' && sheet[^1] == '\'' ? sheet[1..^1].Replace("''", "'", StringComparison.Ordinal) : sheet;

    private string Quote(string sheetName) =>
        sheetName.Any(c => !char.IsLetterOrDigit(c) && c != '_') || sheetName.Length == 0 || char.IsAsciiDigit(sheetName[0]) || CellLike.IsMatch(sheetName)
            ? $"'{sheetName.Replace("'", "''", StringComparison.Ordinal)}'"
            : sheetName;

    private static readonly Regex CellLike = new(@"^[A-Za-z]{1,3}[0-9]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
}

internal sealed class OdfBookUris
{
    public string Of(string book)
    {
        if (book.Contains("://", StringComparison.Ordinal)) return book;
        if (book.StartsWith('/')) return "file://" + book;
        if (book.Length > 2 && book[1] == ':') return "file:///" + book.Replace('\\', '/');
        return book;
    }
}
