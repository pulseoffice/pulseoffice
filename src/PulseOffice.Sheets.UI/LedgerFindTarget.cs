using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Search;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerFindTarget(
    IActiveSheetContext context,
    IStatusBarService status,
    ITextCatalog texts,
    ISheetEditGuard guard,
    IWorkbookSearch search,
    bool readOnly,
    IWorkbookMatchOrder? order = null,
    ILedgerFindScope? scopes = null,
    string? initialQuery = null,
    Engine.Localization.IFormulaPunctuationConvention? punctuation = null) : IFindReplaceTarget
{
    private readonly Engine.Localization.IFormulaPunctuationConvention _punctuation = punctuation ?? new Engine.Localization.FormulaPunctuationConvention();

    private readonly IWorkbookMatchOrder _order = order ?? new WorkbookMatchOrder();
    private readonly ILedgerFindScope _scopes = scopes ?? new LedgerFindScope();

    private const string MatchCase = "matchCase";
    private const string WholeCell = "wholeCell";
    private const string InFormulas = "inFormulas";
    private const string Regex = "regex";
    private const string AllSheets = "allSheets";
    private const string ByFormat = "byFormat";
    private const string InComments = "inComments";
    private const string ByColumns = "byColumns";

    public IReadOnlyList<FindOption> Options { get; } =
    [
        new(MatchCase, "find.matchCase"),
        new(WholeCell, "find.wholeCell"),
        new(InFormulas, "find.inFormulas"),
        new(Regex, "find.regex"),
        new(AllSheets, "find.allSheets"),
        new(ByFormat, "find.byFormat"),
        new(InComments, "find.inComments"),
        new(ByColumns, "find.byColumns"),
    ];

    public string InitialQuery => initialQuery ?? string.Empty;

    public bool SupportsReplace => true;

    public bool IsReadOnly => readOnly;

    public bool SupportsFindNext => true;

    public bool SupportsFindPrevious => true;

    public LedgerFindQuery QueryOf(FindRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return new LedgerFindQuery(request.Query, OptionsOf(request), context.SheetIndex, ScopeOf(request));
    }

    public string? Summarize(FindRequest request)
    {
        if (context.Workbook is not { } workbook || (request.Query.Length == 0 && !request.Has(ByFormat)))
            return string.Empty;

        var matches = Matches(workbook, request, OptionsOf(request), ScopeOf(request));
        return matches.Count switch
        {
            0 => texts["find.matches.none"],
            _ => texts.Format("find.matches", matches.Count),
        };
    }

    public bool SupportsFindAll => true;

    public IReadOnlyList<FoundItem> FindAll(FindRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (context.Workbook is not { } workbook || (request.Query.Length == 0 && !request.Has(ByFormat))) return [];
        return [.. Matches(workbook, request, OptionsOf(request), ScopeOf(request))
            .Select(match => new FoundItem(Place(match), match.Text, match))];
    }

    public void Reveal(FoundItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Key is not WorkbookMatch match || context.Workbook is not { } workbook || match.SheetIndex >= workbook.Sheets.Count) return;
        if (match.SheetIndex != context.SheetIndex) context.SelectSheet(match.SheetIndex);
        context.SelectRange(new CellRange(match.Address, match.Address));
        context.RevealCell(match.Address);
    }

    public string FindNext(FindRequest request) => Go(request, backwards: false);

    public string FindPrevious(FindRequest request) => Go(request, backwards: true);

    private string Go(FindRequest request, bool backwards)
    {
        if (context.Workbook is not { } workbook || (request.Query.Length == 0 && !request.Has(ByFormat)))
            return string.Empty;

        var scope = ScopeOf(request);
        var matches = Matches(workbook, request, OptionsOf(request), scope);
        if (_order.Next(matches, context.SheetIndex, context.Selection.Start, request.Has(ByColumns), backwards) is not { } match)
            return texts["find.matches.none"];

        if (match.SheetIndex != context.SheetIndex) context.SelectSheet(match.SheetIndex);
        context.SelectRange(new CellRange(match.Address, match.Address));
        context.RevealCell(match.Address);
        _scopes.Landed(scope is null ? null : match.Address);
        var place = request.Has(AllSheets) ? Place(match) : match.Address.ToA1();
        return texts.Format("find.foundInCell", place);
    }

    public string Replace(FindRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (context.Workbook is not { } workbook) return string.Empty;

        var cell = new CellRange(context.Selection.Start, context.Selection.Start);
        var single = request with { Options = request.Options.Where(key => key is not AllSheets and not InComments).ToHashSet() };
        if (search.FindAll(workbook, context.SheetIndex, request.Query, OptionsOf(single), cell).Count > 0
            && ReplaceIn(single, [cell], texts["find.replace"]) is { Refused: true } refused)
            return refused.Message;

        return FindNext(request);
    }

    public string ReplaceAll(FindRequest request) => ReplaceIn(request, ScopeOf(request), texts["find.replaceAll"]).Message;

    private (string Message, bool Refused) ReplaceIn(FindRequest request, IReadOnlyList<CellRange>? scope, string label)
    {
        if (context.Workbook is not { } workbook) return (string.Empty, true);

        if (readOnly)
        {
            status.Report(texts["status.readOnly"], NotificationSeverity.Error, NotificationRemedies.EditMode);
            return (texts["status.readOnly"], true);
        }

        var options = OptionsOf(request) with { HistoryLabel = label };
        var found = Matches(workbook, request, options, scope);
        if (options.InComments && found.Any(match => workbook.Sheets[match.SheetIndex].Protection.BlocksObjects))
        {
            status.Report(texts["status.protection.objects"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return (texts["status.protection.objects"], true);
        }

        var locked = !options.InComments && found
            .Any(match => !guard.CanWrite(workbook, workbook.Sheets[match.SheetIndex], new CellRange(match.Address, match.Address)));
        if (locked)
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return (texts["status.protection.locked"], true);
        }

        var refused = 0;
        options = options with { FormulaRefused = _ => refused++ };
        int replaced;
        using (context.History?.BeginTransaction(label))
            replaced = Within(scope).Sum(area => search.ReplaceAll(
                workbook, context.SheetIndex, request.Query, request.Replacement, options, area, history: context.History));
        context.RequestRefresh();

        var message = replaced == 0 ? texts["find.replaced.none"] : texts.Format("find.replaced.many", replaced);
        if (refused > 0) message = texts.Format("find.replaced.formulasKept", message, refused);
        status.Report(message, replaced == 0 || refused > 0 ? NotificationSeverity.Warning : NotificationSeverity.Success);
        return (message, false);
    }

    private string Place(WorkbookMatch match) =>
        match.SheetName + _punctuation.For(texts.Language.Tag).Sheet + match.Address.ToA1();

    private readonly RangeAreas _geometry = new();

    private IReadOnlyList<WorkbookMatch> Matches(Workbook workbook, FindRequest request, SearchOptions options, IReadOnlyList<CellRange>? scope) =>
        [.. Within(scope).SelectMany(area => search.FindAll(workbook, context.SheetIndex, request.Query, options, area))];

    private IEnumerable<CellRange?> Within(IReadOnlyList<CellRange>? scope) =>
        scope is null ? [null] : _geometry.Disjoint(scope).Select(area => (CellRange?)area);

    private IReadOnlyList<CellRange>? ScopeOf(FindRequest request) =>
        _scopes.For(context.Areas, request.Has(AllSheets) || request.Has(InComments));

    private SearchOptions OptionsOf(FindRequest request) => new()
    {
        MatchCase = request.Has(MatchCase),
        WholeCell = request.Has(WholeCell),
        SearchFormulas = request.Has(InFormulas),
        UseRegex = request.Has(Regex),
        AllSheets = request.Has(AllSheets),
        InComments = request.Has(InComments),
        Style = request.Has(ByFormat) ? CurrentFormat() : null,
    };

    private StyleFilter? CurrentFormat()
    {
        if (context.Workbook is not { } workbook) return null;

        var sheet = workbook.Sheets[context.SheetIndex];
        var style = workbook.Styles.Get(sheet.StyleIdAt(context.Selection.Start));

        return new StyleFilter
        {
            Bold = style.Font.Bold,
            Italic = style.Font.Italic,
            FontFamily = style.Font.Family,
            FontSize = style.Font.Size,
            BackgroundHex = style.BackgroundHex,
            NumberFormatId = style.NumberFormatId,
        };
    }
}
