using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Sheet = DocumentFormat.OpenXml.Spreadsheet.Sheet;
using Workbook = PulseOffice.Sheets.Workbook;

namespace PulseOffice.Formats.OpenXml;

public sealed class XlsxWriter
{
    private readonly OoxmlPendingImages _pendingImages = new();
    private readonly IOpenXmlCharacterGuard _characters;

    private readonly XlsxDrawingMapper _drawings;
    private readonly XlsxMetadataMapper _metadata = new();
    private readonly XlsxSparklineMapper _sparklines = new();
    private readonly XlsxScenarioMapper _scenarios = new();
    private readonly XlsxFormControlMapper _controls = new();

    private readonly XlsxPackagedObjectMapper _packages = new();
    private readonly XlsxFormulaMapper _formulas = new();
    private readonly IReadOnlyList<WorksheetSection> _sections;
    private readonly SheetDataSection _sheetData;
    private readonly XlsxVmlDocuments _vml = new();
    private readonly XlsxCommentMapper _comments;
    private readonly XlsxSignatureLineMapper _signatures;
    private readonly XlsxAutoFilterCodec _autoFilter = new();

    private readonly XlsxSortStateCodec _sorts = new();
    private readonly XlsxConsolidationCodec _consolidation = new();
    private readonly XlsxRangeFilters _rangeFilters = new();
    private readonly XlsxTableWriter _tables = new(new XlsxAutoFilterCodec(), new XlsxFormulaSyntax());
    private readonly XlsxPageSetupCodec _pages = new();
    private readonly OoxmlProtectionKeys _keys = new();
    private readonly XlsxPivotMapper _pivots = new();
    private readonly XlsxSlicerMapper _slicers = new();
    private readonly XlsxQueryTableMapper _queries = new();
    private readonly XlsxRevisionWriter _revisions = new();

    public XlsxWriter()
        : this(new SignatureLineImage())
    {
    }

    public XlsxWriter(SignatureLineImage signatureImages)
        : this(signatureImages, new VectorFallback())
    {
    }

    public XlsxWriter(SignatureLineImage signatureImages, VectorFallback vectors)
        : this(signatureImages, vectors, new OpenXmlCharacterGuard(new PulseOffice.Foundation.Text.XmlTextCharacters()))
    {
    }

    public XlsxWriter(SignatureLineImage signatureImages, VectorFallback vectors, IOpenXmlCharacterGuard characters)
    {
        ArgumentNullException.ThrowIfNull(characters);
        _drawings = new XlsxDrawingMapper(new XlsxChartMapper(), new XlsxShapeMapper(), new XlsxVectorMapper(), new XlsxImageMapper(vectors));
        _comments = new XlsxCommentMapper(_vml);
        _characters = characters;
        _sheetData = new SheetDataSection(new XlsxDataTableWriter(new XlsxFormulaSyntax()), characters);
        _signatures = new XlsxSignatureLineMapper(new VmlSignatureLineCodec(signatureImages), new VmlStyle(), new XlsxVmlAnchor(new PulseOffice.Sheets.SheetPlacement()), _vml);
        _sections =
        [
            new SheetPropertiesSection(),
            new SheetViewSection(),
            new SheetFormatSection(),
            new ColumnsSection(),
            _sheetData,
            new ElementSection((sheet, _) => sheet.Protection.IsEnabled
                ? new SheetProtection
                {
                    Sheet = true,
                    Objects = sheet.Protection.AllowEditObjects ? null : true,
                    Scenarios = sheet.Protection.AllowEditScenarios ? null : true,
                    FormatColumns = !sheet.Protection.AllowFormatColumns,
                    FormatRows = !sheet.Protection.AllowFormatRows,
                    InsertHyperlinks = !sheet.Protection.AllowInsertHyperlinks,
                    PivotTables = !sheet.Protection.AllowPivotTables,
                    FormatCells = !sheet.Protection.AllowFormatCells,
                    InsertRows = !sheet.Protection.AllowInsertRows,
                    InsertColumns = !sheet.Protection.AllowInsertColumns,
                    DeleteRows = !sheet.Protection.AllowDeleteRows,
                    DeleteColumns = !sheet.Protection.AllowDeleteColumns,
                    Sort = !sheet.Protection.AllowSort,
                    AutoFilter = !sheet.Protection.AllowFilter,
                    SelectLockedCells = sheet.Protection.AllowSelectLockedCells ? null : true,
                    SelectUnlockedCells = sheet.Protection.AllowSelectUnlockedCells ? null : true,
                    AlgorithmName = Present(_keys.Decode(sheet.Protection.PasswordHash)?.Algorithm),
                    SpinCount = _keys.Decode(sheet.Protection.PasswordHash)?.SpinCount,
                    SaltValue = PresentBinary(_keys.Decode(sheet.Protection.PasswordHash)?.Salt),
                    HashValue = PresentBinary(_keys.Decode(sheet.Protection.PasswordHash)?.Hash),
                    Password = _keys.Decode(sheet.Protection.PasswordHash)?.LegacyPassword is { } legacy ? new DocumentFormat.OpenXml.HexBinaryValue(legacy) : null,
                }
                : null),
            new ElementSection((sheet, _) => sheet.Protection.AllowedRanges.Count == 0 ? null
                : new ProtectedRanges(sheet.Protection.AllowedRanges.Select(range =>
                {
                    var key = _keys.Decode(range.PasswordHash);
                    return new ProtectedRange
                    {
                        Name = range.Title,
                        SequenceOfReferences = new DocumentFormat.OpenXml.ListValue<DocumentFormat.OpenXml.StringValue>(range.Ranges.Select(cells => new DocumentFormat.OpenXml.StringValue(cells.ToString()))),
                        AlgorithmName = Present(key?.Algorithm),
                        SpinCount = key?.SpinCount,
                        SaltValue = PresentBinary(key?.Salt),
                        HashValue = PresentBinary(key?.Hash),
                        Password = key?.LegacyPassword is { } legacy ? new DocumentFormat.OpenXml.HexBinaryValue(legacy) : null,
                    };
                }))),
            new ElementSection((sheet, _) => _scenarios.Build(sheet)),
            new ElementSection((sheet, context) => context.Tables.CarriesSheetFilter(IndexOf(context.Workbook, sheet)) ? null
                : _autoFilter.Build(context.Workbook, sheet, context.Conditionals)
                    ?? (_rangeFilters.SheetAutoFilter(context.Workbook, sheet) is { } stored ? _autoFilter.Build(stored.Range, stored.Columns, context.Conditionals, new XlsxFilterSource(context.Workbook, sheet, true)) : null)),
            new ElementSection((sheet, context) => _sorts.Build(sheet.RangeSort, context.Conditionals)),
            new ElementSection((sheet, context) => _consolidation.Build(context.Workbook, sheet)),
            new MergesSection(),
            new ElementsSection((sheet, context) => context.Conditionals.Build(context.TableRules.Rules(sheet))),
            new ElementSection((sheet, context) => _metadata.BuildValidations(context.TableRules.Validations(sheet), context.ValidationLists)),
            new HyperlinksSection(),
            new ElementsSection((sheet, context) => _pages.Build(sheet, context.Workbook)),
            new PartSection((part, sheet, context) => _drawings.Write(part, sheet, context.Workbook)),
            new PartSection((part, sheet, context) =>
            {
                _comments.Write(part, sheet, context.CommentIdentities);
                var shapes = new XlsxVmlShapes(IndexOf(context.Workbook, sheet) + 1);
                var controls = _controls.Assign(sheet, shapes);
                var packages = _packages.Assign(sheet, shapes);
                _vml.Write(part, shapes, vml => _comments.Shapes(sheet, shapes).Concat(_signatures.Shapes(vml, sheet, shapes))
                    .Concat(_packages.Shapes(vml, sheet, packages, shapes)).Concat(_controls.Shapes(sheet, controls, shapes)));
                _packages.Write(part, sheet, packages);
                _controls.Write(part, sheet, controls);
            }),
            new PartSection(_tables.Write),
            new ElementSection((sheet, context) => Extensions(
                context.Conditionals.Extension(context.TableRules.Rules(sheet)), _sparklines.Extension(sheet), context.TableRules.Extension(sheet))),
        ];
    }

    private WorksheetExtensionList? Extensions(params WorksheetExtension?[] found)
    {
        var extensions = found.OfType<WorksheetExtension>().ToList();
        return extensions.Count == 0 ? null : new WorksheetExtensionList(extensions);
    }

    private readonly XlsxThemeWriter _theme = new();

    private readonly XlsxDefaultFont _defaultFont = new();

    public void Write(Workbook workbook, Stream stream) => Write(workbook, stream, SpreadsheetDocumentType.Workbook);

    public void Write(Workbook workbook, Stream stream, SpreadsheetDocumentType type)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(stream);

        using var document = SpreadsheetDocument.Create(stream, type);
        _characters.Watch(document);

        var workbookPart = document.AddWorkbookPart();
        workbookPart.Workbook = new DocumentFormat.OpenXml.Spreadsheet.Workbook();
        _theme.Write(workbookPart, workbook);
        new OoxmlMacroPart().Write(workbookPart, workbook.Macros, workbook.MacroSignature);
        var counts1904 = new XlsxDateEpochs().Writes1904(workbook.Calculation.DateEpoch);
        var linkUpdates = new XlsxLinkUpdates().Write(workbook.ExternalBooks.Updates);
        if (counts1904 || linkUpdates is not null)
        {
            var properties = new WorkbookProperties();
            if (counts1904) properties.Date1904 = true;
            if (linkUpdates is { } behavior) properties.UpdateLinks = behavior;
            workbookPart.Workbook.AppendChild(properties);
        }

        var context = new XlsxWriteContext(workbook, new XlsxStyleMapper(), new XlsxConditionalMapper(workbook.NumberFormats), new SharedStrings());
        context.Styles.DeclareDefaultFont(_defaultFont.Of(workbook));
        context.Styles.DeclareNamedStyles(workbook.NamedStyles, workbook);
        context.Styles.DeclareDefaultFormat(workbook);
        context.ValidationLists.NameFor(workbook);

        if (workbook.Protection.IsEnabled)
        {
            var key = _keys.Decode(workbook.Protection.PasswordHash);
            workbookPart.Workbook.AppendChild(new WorkbookProtection
            {
                LockStructure = workbook.Protection.Structure ? true : null,
                LockWindows = workbook.Protection.Windows ? true : null,
                WorkbookAlgorithmName = Present(key?.Algorithm),
                WorkbookSpinCount = key?.SpinCount,
                WorkbookSaltValue = PresentBinary(key?.Salt),
                WorkbookHashValue = PresentBinary(key?.Hash),
                WorkbookPassword = key?.LegacyPassword is { } legacy ? new DocumentFormat.OpenXml.HexBinaryValue(legacy) : null,
            });
        }

        workbookPart.Workbook.AppendChild(new BookViews(new WorkbookView
        {
            ActiveTab = (uint)workbook.ActiveSheetIndex(),
            ShowSheetTabs = workbook.ShowSheetTabs ? null : false,
        }));
        var sheets = workbookPart.Workbook.AppendChild(new DocumentFormat.OpenXml.Spreadsheet.Sheets());
        var sheetId = 1u;
        var parts = new Dictionary<PulseOffice.Sheets.Worksheet, WorksheetPart>();

        foreach (var sheet in workbook.Sheets)
        {
            var part = workbookPart.AddNewPart<WorksheetPart>();
            part.Worksheet = new DocumentFormat.OpenXml.Spreadsheet.Worksheet();

            foreach (var section in _sections) section.Write(part, sheet, context);
            _sheetData.Stream(part, sheet, context);
            parts[sheet] = part;

            sheets.AppendChild(new Sheet { Id = workbookPart.GetIdOfPart(part), SheetId = sheetId++, Name = sheet.Name,
                State = sheet.IsHidden ? SheetStateValues.Hidden : null });
        }

        context.ValidationLists.Write(workbookPart, sheets, sheetId++);

        var definedNames = _metadata.BuildDefinedNames(workbook).Concat(_queries.DefinedNames(workbook)).Concat(_rangeFilters.DefinedNames(workbook)).ToList();
        foreach (var name in definedNames.Where(name => name.Text.Contains('[', StringComparison.Ordinal)))
            name.Text = context.ExternalLinks.Indexed(name.Text, context.ExternalPlan);
        context.ExternalLinks.Write(workbookPart, workbook, context.ExternalPlan, sheets);
        DocumentFormat.OpenXml.OpenXmlElement last = workbookPart.Workbook.GetFirstChild<ExternalReferences>() ?? (DocumentFormat.OpenXml.OpenXmlElement)sheets;
        if (definedNames.Count > 0) last = workbookPart.Workbook.InsertAfter(new DefinedNames(definedNames), last);
        var calculation = workbook.Calculation;
        if (calculation.Iterative || calculation.ManualCalculation || !calculation.CalculatesBeforeSave || calculation.PrecisionAsShown
            || calculation.MaxIterations != PulseOffice.Sheets.CalculationSettings.DefaultMaxIterations
            || calculation.MaxChange != PulseOffice.Sheets.CalculationSettings.DefaultMaxChange)
            workbookPart.Workbook.InsertAfter(new CalculationProperties
            {
                CalculationId = 191029,
                CalculationMode = calculation.ManualCalculation ? CalculateModeValues.Manual : null,
                FullPrecision = calculation.PrecisionAsShown ? false : null,
                CalculationOnSave = calculation.CalculatesBeforeSave ? null : false,
                Iterate = calculation.Iterative,
                IterateCount = (uint)calculation.MaxIterations,
                IterateDelta = calculation.MaxChange,
            }, last);

        _formulas.Write(workbookPart, workbook);
        _queries.Write(workbookPart, workbook, parts);
        _slicers.Write(workbookPart, workbook, parts, _pivots.Write(workbookPart, workbook, parts, context.Styles, context.Tables.Writes));
        if (context.UsesDynamicArrays) new XlsxDynamicArrays().Write(workbookPart);

        var sharedStringPart = workbookPart.AddNewPart<SharedStringTablePart>();
        sharedStringPart.SharedStringTable = context.Strings.Table;
        sharedStringPart.SharedStringTable.Save();

        var stylePart = workbookPart.AddNewPart<WorkbookStylesPart>();
        stylePart.Stylesheet = context.Styles.Build();
        if (context.Conditionals.HasFormats) stylePart.Stylesheet.AppendChild(context.Conditionals.Build());
        stylePart.Stylesheet.Save();

        _revisions.Write(workbookPart, workbook);
        new OoxmlCorePropertiesMapper().Write(document, workbook.Properties);
        if (workbook.Properties.Language is null && workbook.DefaultLanguage is { } language) document.PackageProperties.Language = language;
        workbookPart.Workbook.Save();
        _pendingImages.Resolve(document);
    }

    private int IndexOf(Workbook workbook, PulseOffice.Sheets.Worksheet sheet)
    {
        for (var index = 0; index < workbook.Sheets.Count; index++)
            if (ReferenceEquals(workbook.Sheets[index], sheet)) return index;
        return 0;
    }

    private static DocumentFormat.OpenXml.Base64BinaryValue? PresentBinary(string? value) => value is null ? null : new DocumentFormat.OpenXml.Base64BinaryValue(value);

    private static DocumentFormat.OpenXml.StringValue? Present(string? value) => value is null ? null : new DocumentFormat.OpenXml.StringValue(value);
}
