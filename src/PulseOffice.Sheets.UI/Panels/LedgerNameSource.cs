using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Evaluation;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.Panels;

public sealed class LedgerNameSource(
    IActiveSheetContext context,
    IDialogService dialogs,
    IStatusBarService status,
    ITextCatalog texts,
    IDefinedNameRules rules,
    INameAnchoring anchoring,
    Dialogs.ISheetReferenceSources sources,
    ISheetRangeReferences ranges,
    IDefinedNameRenaming renaming,
    PulseOffice.Sheets.Engine.Localization.IFormulaLocalization localization,
    PulseOffice.Sheets.Engine.Parsing.IFormulaExpressionParser parser) : LedgerListSource(context), INameBoxDefinition
{
    public override string Name => texts["panel.names.title"];

    public override string EmptyText => texts["names.none"];

    public override string? Hint => texts["names.manage.explanation"];

    public override string? DefaultAction => ListPanelActions.Edit;

    public override IReadOnlyList<ListPanelAction> Actions =>
    [
        new ListPanelAction(ListPanelActions.New, "panel.style.new", texts["names.new"]) { NeedsRow = false },
        new ListPanelAction(ListPanelActions.Edit, "panel.style.edit", texts["listPanel.edit"]),
        new ListPanelAction(ListPanelActions.Delete, "ui.delete", texts["names.remove"]),
    ];

    public Task DefineAsync(CancellationToken ct) =>
        Context.Workbook is { } workbook ? ActAsync(workbook, ListPanelActions.New, null, ct) : Task.CompletedTask;

    public bool Define(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (Context.Workbook is not { } workbook) return false;
        var entered = name.Trim();
        if (!rules.IsValid(entered))
        {
            status.Report(texts.Format("names.box.invalid", entered), NotificationSeverity.Error);
            return false;
        }
        if (workbook.FindName(entered) is not null) return false;
        var expression = Selected(workbook);
        Apply(workbook, null, new DefinedName(entered, expression), texts["names.define.heading"]);
        return true;
    }

    protected override bool CanAct(Workbook workbook, string action, ListPanelRow? row) => action == ListPanelActions.New || Find(workbook, row) is not null;

    protected override IReadOnlyList<ListPanelRow> Rows(Workbook workbook) =>
        [.. workbook.DefinedNames
            .OrderBy(name => name.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(name => new ListPanelRow(Key(name), name.Name, Shown(anchoring.ToCell(name.Expression, Context.Selection.Start)))
            {
                Group = name.Scope ?? texts["names.scope.workbook"],
                CanGoTo = ranges.ParseAreas(workbook, name.Expression, Context.SheetIndex) is not null,
            })];

    protected override async Task ActAsync(Workbook workbook, string action, ListPanelRow? row, CancellationToken ct)
    {
        var current = action == ListPanelActions.New ? null : Find(workbook, row);
        switch (action)
        {
            case ListPanelActions.Delete when current is not null:
                Apply(workbook, current, null, texts["names.remove"]);
                break;
            case ListPanelActions.New:
            case ListPanelActions.Edit when current is not null:
                if (await AskAsync(workbook, current, ct).ConfigureAwait(true) is { } changed)
                    Apply(workbook, current, changed, texts[current is null ? "names.define.heading" : "listPanel.edit"]);
                break;
        }
    }

    protected override void GoTo(Workbook workbook, ListPanelRow row)
    {
        if (Find(workbook, row) is { } name && ranges.ParseAreas(workbook, name.Expression, Context.SheetIndex) is { } reference)
            Reveal(reference.SheetIndex, reference.Areas);
    }

    private async Task<DefinedName?> AskAsync(Workbook workbook, DefinedName? current, CancellationToken ct)
    {
        var anchor = Context.Selection.Start;
        var sheet = workbook.Sheets[Context.SheetIndex];
        var scopes = (List<string>)[texts["names.scope.workbook"], .. workbook.Sheets.Select(item => item.Name)];
        var selection = Context.Selection;
        var expression = current is null
            ? Selected(workbook)
            : anchoring.ToCell(current.Expression, anchor);
        expression = Shown(expression);
        var form = new FormPromptView(texts["names.define.explanation"],
        [
            new TextField("name", texts["names.name"], current?.Name ?? rules.Suggested(sheet, selection)),
            new ChoiceField("scope", texts["names.scope"], scopes, current?.Scope is { } scope ? Math.Max(0, scopes.IndexOf(scope)) : 0),
            new RangeField("reference", texts["names.expression"], expression, sources.ForExpression()),
        ], texts);
        var values = await dialogs.ShowAsync<Dictionary<string, object>>(form,
            new DialogOptions { TitleKey = current is null ? "names.define.heading" : "names.manage.heading" }, ct).ConfigureAwait(true);
        if (values is null || values["name"] is not string { Length: > 0 } entered || values["reference"] is not string { Length: > 0 } reference) return null;
        var name = entered.Trim();
        var chosenScope = values["scope"] is int index && index > 0 && index < scopes.Count ? scopes[index] : null;
        if (!rules.IsValid(name))
        {
            status.Report(texts.Format("names.invalid", name), NotificationSeverity.Error);
            return null;
        }
        if (workbook.FindName(name, chosenScope) is { } other && other != current)
        {
            status.Report(texts.Format("names.problem.taken", name), NotificationSeverity.Error);
            return null;
        }
        var typed = Canonical(reference.Trim());
        if (!Parses(typed))
        {
            status.Report(texts.Format("names.problem.reference", reference.Trim()), NotificationSeverity.Error);
            return null;
        }
        var kept = current is not null && anchoring.ToCell(current.Expression, anchor) == typed ? current.Expression : anchoring.FromCell(typed, anchor);
        return new DefinedName(name, kept, chosenScope);
    }

    private void Apply(Workbook workbook, DefinedName? before, DefinedName? after, string title)
    {
        if (before == after || Context.Engine is not { } engine || !ReferenceEquals(engine.Workbook, workbook)) return;
        void Set(DefinedName? remove, DefinedName? add)
        {
            renaming.Replace(engine, remove, add);
            Context.RequestRefresh();
        }
        Set(before, after);
        Context.History?.Push(new DelegateAction(title, redo: () => Set(before, after), undo: () => Set(after, before)));
    }

    private string Shown(string expression) =>
        localization.ToDisplay("=" + expression, texts.Language.Tag) is not { Length: > 1 } shown ? expression
        : _unions.Parts(expression).Count > 1 && !expression.StartsWith('(') && shown.StartsWith("=(", StringComparison.Ordinal) ? shown[2..^1]
        : shown[1..];

    private readonly Engine.Parsing.ReferenceUnionText _unions = new();

    private readonly Engine.Parsing.SheetNameQuoting _quoting = new();

    private string Selected(Workbook workbook) =>
        string.Join('~', Context.Areas.Select(area => _quoting.Qualified(workbook.Sheets[Context.SheetIndex].Name,
            area.IsSingleCell ? area.Start.ToA1(true, true) : $"{area.Start.ToA1(true, true)}:{area.End.ToA1(true, true)}")));

    private string Canonical(string typed)
    {
        var bare = typed.TrimStart('=');
        var plain = Converted(bare);
        return !Parses(plain) && Converted($"({bare})") is var union && _unions.Parts(union).Count > 1 && Parses(union) ? union : plain;
    }

    private string Converted(string typed) =>
        localization.ToCanonical("=" + typed, texts.Language.Tag) is { Length: > 1 } canonical ? canonical[1..] : typed;

    private bool Parses(string expression)
    {
        try
        {
            parser.Parse("=" + expression);
            return true;
        }
        catch (PulseOffice.Sheets.Engine.Parsing.FormulaSyntaxException)
        {
            return false;
        }
    }

    private static string Key(DefinedName name) => (name.Scope ?? string.Empty) + "!" + name.Name;

    private static DefinedName? Find(Workbook workbook, ListPanelRow? row) =>
        row is null ? null : workbook.DefinedNames.FirstOrDefault(name => Key(name) == row.Key);
}
