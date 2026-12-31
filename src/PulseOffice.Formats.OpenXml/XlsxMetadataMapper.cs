using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Addressing;
using Sheet = PulseOffice.Sheets.Worksheet;
using Book = PulseOffice.Sheets.Workbook;
using Rule = PulseOffice.Sheets.DataValidation;
using PulseOffice.Sheets;

namespace PulseOffice.Formats.OpenXml;

public sealed class XlsxMetadataMapper(PulseOffice.Sheets.Engine.Operations.IValidationChoiceOrder? order = null, PulseOffice.Sheets.Engine.Operations.IValidationAnchoring? anchoring = null, PulseOffice.Sheets.Engine.Operations.ISolverNames? solver = null)
{
    private readonly ValidationVocabulary _vocabulary = new();
    private readonly PulseOffice.Sheets.Engine.Operations.IValidationChoiceOrder _order = order ?? new PulseOffice.Sheets.Engine.Operations.ValidationChoiceOrder();
    private readonly XlsxValidationExtension _validationExtension = new(new X14Namespaces());
    private readonly XlsxLongValidationLists _longLists = new();
    private readonly PulseOffice.Sheets.Engine.Operations.IValidationAnchoring _anchoring = anchoring ?? new PulseOffice.Sheets.Engine.Operations.ValidationAnchoring();

    public DataValidations? BuildValidations(IReadOnlyList<Rule> validations) => BuildValidations(validations, new XlsxValidationListSheet());

    internal DataValidations? BuildValidations(IReadOnlyList<Rule> validations, XlsxValidationListSheet lists)
    {
        ArgumentNullException.ThrowIfNull(validations);
        ArgumentNullException.ThrowIfNull(lists);
        if (validations.Count == 0) return null;

        var container = new DataValidations();
        foreach (var validation in validations) container.AppendChild(Element(validation, lists));

        container.Count = (uint)validations.Count;
        return container;
    }

    private string? LiteralList(Rule validation) =>
        validation.Kind == ValidationKind.List && validation.ListValues.Count > 0
            ? "\"" + string.Join(',', _order.Arrange(validation.ListValues, validation.SortDropdown)).Replace("\"", "\"\"", StringComparison.Ordinal) + "\""
            : null;

    private DocumentFormat.OpenXml.Spreadsheet.DataValidation Element(Rule validation, XlsxValidationListSheet lists)
    {
        var element = new DocumentFormat.OpenXml.Spreadsheet.DataValidation
        {
            Type = _vocabulary.Kinds.Sdk(validation.Kind),
            AllowBlank = validation.AllowBlank,
            ShowInputMessage = validation.ShowInputMessage && (validation.InputMessage is { Length: > 0 } || validation.InputTitle is { Length: > 0 }),
            ShowErrorMessage = validation.Kind != ValidationKind.Any && validation.ShowErrorAlert,
            SequenceOfReferences = new ListValue<StringValue> { InnerText = Reference(validation.Range) },
            ErrorStyle = _vocabulary.Alerts.Sdk(validation.Alert),
        };

        if (validation.Kind != ValidationKind.List)
            element.Operator = _vocabulary.Operators.Sdk(validation.Operator);

        if (validation.ErrorMessage is { Length: > 0 } message) element.Error = message;
        if (validation.ErrorTitle is { Length: > 0 } title) element.ErrorTitle = title;
        if (validation.InputMessage is { Length: > 0 } prompt) element.Prompt = prompt;
        if (validation.InputTitle is { Length: > 0 } promptTitle) element.PromptTitle = promptTitle;

        if (validation.Kind == ValidationKind.List)
        {
            if (!validation.ShowDropdown) element.ShowDropDown = true;
            element.AppendChild(new Formula1(ListFormula(validation, lists)));
        }
        else
        {
            if (validation.FirstFormula is { Length: > 0 } first)
                element.AppendChild(new Formula1(ToOpenXml(first)));

            if (validation.SecondFormula is { Length: > 0 } second)
                element.AppendChild(new Formula2(ToOpenXml(second)));
        }

        return element;
    }

    private string ListFormula(Rule validation, XlsxValidationListSheet lists)
    {
        if (LiteralList(validation) is not { } literal) return ToOpenXml(validation.FirstFormula);
        var arranged = _order.Arrange(validation.ListValues, validation.SortDropdown).ToList();
        return lists.Needs(arranged, literal) ? lists.Place(arranged) : literal;
    }

    public void ReadValidations(DocumentFormat.OpenXml.Spreadsheet.Worksheet worksheet, Sheet sheet) => ReadValidations(worksheet, sheet, new XlsxValidationListSheet());

    internal void ReadValidations(DocumentFormat.OpenXml.Spreadsheet.Worksheet worksheet, Sheet sheet, XlsxValidationListSheet lists)
    {
        ArgumentNullException.ThrowIfNull(lists);
        ArgumentNullException.ThrowIfNull(worksheet);
        ArgumentNullException.ThrowIfNull(sheet);

        var elements = worksheet.Elements<DataValidations>().SelectMany(container => container.Elements<DocumentFormat.OpenXml.Spreadsheet.DataValidation>())
            .Concat(_validationExtension.Read(worksheet.GetFirstChild<WorksheetExtensionList>()))
            .Concat(_longLists.Read(worksheet.GetFirstChild<WorksheetExtensionList>()));
        foreach (var element in elements)
        {
            var references = element.SequenceOfReferences?.InnerText ?? string.Empty;
            Rule? anchored = null;

            foreach (var part in references.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!CellRange.TryParseA1(part.Replace("$", string.Empty, StringComparison.Ordinal), out var range))
                    continue;
                if (anchored is not null)
                {
                    sheet.Validations.Add(_anchoring.Reanchored(anchored, range.Start, range));
                    continue;
                }

                var kind = _vocabulary.Kinds.Model(element.Type?.Value);
                var first = element.GetFirstChild<Formula1>()?.Text;
                var second = element.GetFirstChild<Formula2>()?.Text;
                var helperList = kind == ValidationKind.List ? lists.Resolve(first) : null;

                anchored = new Rule
                {
                    Range = range,
                    Kind = kind,
                    Operator = _vocabulary.Operators.Model(element.Operator?.Value),
                    AllowBlank = element.AllowBlank?.Value ?? false,
                    FirstFormula = helperList is not null || kind == ValidationKind.List && IsLiteralList(first) ? null : ToInternal(first),
                    SecondFormula = kind is ValidationKind.List or ValidationKind.Custom
                        || element.Operator?.Value is { } op && op != DataValidationOperatorValues.Between && op != DataValidationOperatorValues.NotBetween
                        ? null
                        : ToInternal(second),
                    ListValues = helperList ?? (kind == ValidationKind.List && IsLiteralList(first) ? Choices(first) : []),
                    ShowDropdown = element.ShowDropDown?.Value != true,
                    Alert = _vocabulary.Alerts.Model(element.ErrorStyle?.Value),
                    ErrorMessage = element.Error?.Value,
                    ErrorTitle = element.ErrorTitle?.Value,
                    InputMessage = element.Prompt?.Value,
                    InputTitle = element.PromptTitle?.Value,
                    ShowInputMessage = element.ShowInputMessage?.Value == true || (element.Prompt?.Value is not { Length: > 0 } && element.PromptTitle?.Value is not { Length: > 0 }),
                    ShowErrorAlert = element.ShowErrorMessage?.Value == true || kind == ValidationKind.Any,
                };
                sheet.Validations.Add(anchored);
            }
        }
    }

    public IEnumerable<DocumentFormat.OpenXml.Spreadsheet.DefinedName> BuildDefinedNames(Book workbook)
    {
        ArgumentNullException.ThrowIfNull(workbook);

        for (var index = 0; index < workbook.Sheets.Count; index++)
        {
            var sheet = workbook.Sheets[index];

            if (sheet.PrintRanges.Count > 0)
                yield return new DocumentFormat.OpenXml.Spreadsheet.DefinedName
                {
                    Name = "_xlnm.Print_Area",
                    LocalSheetId = (uint)index,
                    Text = string.Join(',', sheet.PrintRanges.Select(range => Absolute(sheet.Name, range))),
                };

            var titles = new List<string>();
            if (sheet.PrintTitleColumns is { IsEmpty: false } columns)
                titles.Add($"{Quoted(sheet.Name)}!${CellAddress.ColumnName(columns.Start)}:${CellAddress.ColumnName(columns.End)}");
            if (sheet.PrintTitleRows is { IsEmpty: false } rows)
                titles.Add(string.Create(CultureInfo.InvariantCulture, $"{Quoted(sheet.Name)}!${rows.Start + 1}:${rows.End + 1}"));
            if (titles.Count > 0)
                yield return new DocumentFormat.OpenXml.Spreadsheet.DefinedName
                {
                    Name = "_xlnm.Print_Titles",
                    LocalSheetId = (uint)index,
                    Text = string.Join(',', titles),
                };
        }

        for (var index = 0; index < workbook.Sheets.Count; index++)
            foreach (var name in _solver.Write(workbook, workbook.Sheets[index]))
                yield return new DocumentFormat.OpenXml.Spreadsheet.DefinedName
                {
                    Name = name.Name,
                    LocalSheetId = (uint)index,
                    Hidden = true,
                    Text = _formulas.ToOpenXml("=" + name.Expression).TrimStart('='),
                };

        foreach (var name in workbook.DefinedNames)
        {
            var scope = name.Scope is { } scoped ? workbook.Sheets.ToList().FindIndex(sheet => string.Equals(sheet.Name, scoped, StringComparison.OrdinalIgnoreCase)) : -1;
            var defined = new DocumentFormat.OpenXml.Spreadsheet.DefinedName
            {
                Name = name.Name,
                Text = Written(scope >= 0 ? name.Scope! : workbook.Sheets.FirstOrDefault()?.Name, name.Expression.TrimStart('=')),
            };
            if (scope >= 0) defined.LocalSheetId = (uint)scope;
            yield return defined;
        }
    }

    private readonly XlsxFormulaSyntax _formulas = new();

    private readonly PulseOffice.Sheets.Engine.Operations.ISolverNames _solver = solver ?? new PulseOffice.Sheets.Engine.Operations.SolverNames();

    private readonly XlsxQueryTableNames _queryNames = new();

    private readonly XlsxRangeFilters _rangeFilters = new();

    private readonly PulseOffice.Sheets.Engine.Parsing.ReferenceUnionText _unions = new();

    private string Written(string? sheetName, string expression)
    {
        var parts = _unions.Parts(expression);
        return parts.Count == 1
            ? _formulas.ToOpenXml("=" + Qualified(sheetName, expression)).TrimStart('=')
            : string.Join(',', parts.Select(part => _formulas.ToOpenXml("=" + Qualified(sheetName, part)).TrimStart('=')));
    }

    private string Listed(string text) => _unions.Parts(text) is { Count: > 1 } parts && !text.TrimStart().StartsWith('(') && parts.All(part => part.Any(char.IsLetter)) ? $"({text})" : text;

    private string Quoted(string sheetName) => $"'{sheetName.Replace("'", "''", StringComparison.Ordinal)}'";

    private string Qualified(string? sheetName, string expression)
    {
        var isBareRange = CellRange.TryParseA1(expression.Replace("$", string.Empty, StringComparison.Ordinal), out _);
        return isBareRange && sheetName is not null ? $"{Quoted(sheetName)}.{expression}" : expression;
    }

    public void ReadDefinedNames(WorkbookPart part, Book workbook)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(workbook);

        var names = part.Workbook?.GetFirstChild<DefinedNames>();
        if (names is null) return;

        _rangeFilters.Read(names.Elements<DocumentFormat.OpenXml.Spreadsheet.DefinedName>(), workbook);

        ReadSolverModels(names, workbook);

        foreach (var name in names.Elements<DocumentFormat.OpenXml.Spreadsheet.DefinedName>())
        {
            if (_queryNames.Claims(part, name.LocalSheetId?.Value, name.Name?.Value) || IsSolverName(name, workbook)) continue;
            if (name.Name?.Value is { Length: > 0 } user && !user.StartsWith("_xlnm.", StringComparison.Ordinal))
            {
                var scope = name.LocalSheetId?.Value is { } local && local < workbook.Sheets.Count ? workbook.Sheets[(int)local].Name : null;
                if (_formulas.ToInternal(Listed(name.Text)) is { } expression)
                    workbook.DefineName(new PulseOffice.Sheets.DefinedName(user, expression.TrimStart('='), scope));
                continue;
            }

            if (name.LocalSheetId?.Value is not { } index || index >= workbook.Sheets.Count) continue;

            var sheet = workbook.Sheets[(int)index];

            if (name.Name == "_xlnm.Print_Area")
                foreach (var piece in name.Text.Split(',', StringSplitOptions.RemoveEmptyEntries))
                    if (PrintArea(Strip(piece)) is { } range)
                        sheet.PrintRanges.Add(range);

            if (name.Name != "_xlnm.Print_Titles") continue;

            foreach (var piece in name.Text.Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                var bounds = Strip(piece).Split(':');
                if (bounds.Length != 2) continue;
                if (int.TryParse(bounds[0], NumberStyles.None, CultureInfo.InvariantCulture, out var top)
                    && int.TryParse(bounds[1], NumberStyles.None, CultureInfo.InvariantCulture, out var bottom))
                {
                    if (TitleBand(top - 1, bottom - 1, CellAddress.MaxRows) is { } rows) sheet.PrintTitleRows = rows;
                }
                else if (CellAddress.TryParseA1(bounds[0] + "1", out var left) && CellAddress.TryParseA1(bounds[1] + "1", out var right))
                {
                    if (TitleBand(left.Column, right.Column, CellAddress.MaxColumns) is { } columns) sheet.PrintTitleColumns = columns;
                }
            }
        }
    }

    private bool IsSolverName(DocumentFormat.OpenXml.Spreadsheet.DefinedName name, Book workbook) =>
        name.LocalSheetId?.Value is { } index && index < workbook.Sheets.Count && name.Name?.Value is { } text && _solver.Claims(text);

    private void ReadSolverModels(DefinedNames names, Book workbook)
    {
        foreach (var group in names.Elements<DocumentFormat.OpenXml.Spreadsheet.DefinedName>().Where(name => IsSolverName(name, workbook)).GroupBy(name => (int)name.LocalSheetId!.Value))
            workbook.Sheets[group.Key].Solver = _solver.Read(workbook, group.Key,
                group.Select(name => new PulseOffice.Sheets.DefinedName(name.Name!.Value!, _formulas.ToInternal(name.Text))));
    }

    private PrintTitleBand? TitleBand(int first, int last, int limit)
    {
        var start = Math.Min(first, last);
        var end = Math.Max(first, last);
        if (start < 0 || end >= limit) return null;
        return new PrintTitleBand(start, end - start + 1);
    }

    private CellRange? PrintArea(string reference)
    {
        if (CellRange.TryParseA1(reference, out var range)) return range;

        var bounds = reference.Split(':');
        if (bounds.Length != 2) return null;
        if (int.TryParse(bounds[0], NumberStyles.None, CultureInfo.InvariantCulture, out var top)
            && int.TryParse(bounds[1], NumberStyles.None, CultureInfo.InvariantCulture, out var bottom)
            && top is > 0 and <= CellAddress.MaxRows && bottom is > 0 and <= CellAddress.MaxRows)
            return new CellRange(new CellAddress(top - 1, 0), new CellAddress(bottom - 1, CellAddress.MaxColumns - 1));
        if (CellAddress.TryParseA1(bounds[0] + "1", out var left) && CellAddress.TryParseA1(bounds[1] + "1", out var right))
            return new CellRange(new CellAddress(0, left.Column), new CellAddress(CellAddress.MaxRows - 1, right.Column));
        return null;
    }

    private string Strip(string reference)
    {
        var bang = reference.LastIndexOf('!');
        return (bang >= 0 ? reference[(bang + 1)..] : reference).Replace("$", string.Empty, StringComparison.Ordinal);
    }

    private string Absolute(string sheetName, CellRange range) =>
        $"{Quoted(sheetName)}!${CellAddress.ColumnName(range.Start.Column)}${range.Start.Row + 1}" +
        $":${CellAddress.ColumnName(range.End.Column)}${range.End.Row + 1}";

    private string Reference(CellRange range) =>
        range.IsSingleCell ? range.Start.ToA1() : $"{range.Start.ToA1()}:{range.End.ToA1()}";

    private bool IsLiteralList(string? formula) =>
        formula?.Trim() is { Length: >= 2 } text && text[0] == '"' && text[^1] == '"';

    private IReadOnlyList<string> Choices(string? formula)
    {
        if (formula is null) return [];

        var text = formula.Trim()[1..^1].Replace("\"\"", "\"", StringComparison.Ordinal);
        return [.. text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
    }

    private string ToOpenXml(string? formula) =>
        string.IsNullOrWhiteSpace(formula) ? string.Empty : _formulas.ToOpenXml("=" + formula.TrimStart('=')).TrimStart('=');

    private string? ToInternal(string? formula) =>
        string.IsNullOrWhiteSpace(formula) ? null : _formulas.ToInternal(formula).TrimStart('=');
}

internal sealed class ValidationVocabulary
{
    public OoxmlValueMap<ValidationKind, DataValidationValues> Kinds { get; } = new(ValidationKind.Any, DataValidationValues.None,
        (ValidationKind.WholeNumber, DataValidationValues.Whole), (ValidationKind.Decimal, DataValidationValues.Decimal),
        (ValidationKind.List, DataValidationValues.List), (ValidationKind.Date, DataValidationValues.Date),
        (ValidationKind.Time, DataValidationValues.Time), (ValidationKind.TextLength, DataValidationValues.TextLength),
        (ValidationKind.Custom, DataValidationValues.Custom));

    public OoxmlValueMap<ValidationOperator, DataValidationOperatorValues> Operators { get; } = new(ValidationOperator.Between, DataValidationOperatorValues.Between,
        (ValidationOperator.NotBetween, DataValidationOperatorValues.NotBetween), (ValidationOperator.Equal, DataValidationOperatorValues.Equal),
        (ValidationOperator.NotEqual, DataValidationOperatorValues.NotEqual), (ValidationOperator.Greater, DataValidationOperatorValues.GreaterThan),
        (ValidationOperator.Less, DataValidationOperatorValues.LessThan), (ValidationOperator.GreaterOrEqual, DataValidationOperatorValues.GreaterThanOrEqual),
        (ValidationOperator.LessOrEqual, DataValidationOperatorValues.LessThanOrEqual));

    public OoxmlValueMap<ValidationAlert, DataValidationErrorStyleValues> Alerts { get; } = new(ValidationAlert.Stop, DataValidationErrorStyleValues.Stop,
        (ValidationAlert.Warning, DataValidationErrorStyleValues.Warning), (ValidationAlert.Information, DataValidationErrorStyleValues.Information));
}
