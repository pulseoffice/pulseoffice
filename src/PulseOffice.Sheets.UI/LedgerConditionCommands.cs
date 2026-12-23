using System.Globalization;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.UI.Conditional;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Popovers;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed record ConditionalPanelServices(
    ISidePanelHost Panel, ILivePreviewPanels LivePanels, IPopoverService Popovers, IConditionalRuleStore Store, IConditionalGallery Gallery);

public sealed class LedgerConditionCommands : LedgerCommandSet, IConditionalRuleEditing
{
    public const string RulesPageKey = "conditionalRules";
    public const string RulePageKey = "conditionalRule";

    private readonly ISheetFormattingService _formatting;
    private readonly IStatusBarService _status;
    private readonly ConditionalEditorServices _editors;
    private readonly IFormulaLocalization _formulas;
    private readonly IConditionalRuleCompletion _completion;
    private readonly Dialogs.ISheetReferenceSources _sources;
    private readonly Dialogs.ISheetReferenceReader _reader;
    private readonly ITextCatalog _texts;
    private readonly ISheetFormatGate _gate;
    private readonly ConditionalPanelServices _panels;
    private ConditionalRulesPanel? _shown;
    private UndoStack? _watched;
    private LivePreviewSession? _hover;

    public LedgerConditionCommands(
        IActiveSheetContext context,
        ISheetFormattingService formatting,
        IStatusBarService status,
        ConditionalEditorServices editors,
        IFormulaLocalization formulas,
        IConditionalRuleCompletion completion,
        Dialogs.ISheetReferenceSources sources,
        Dialogs.ISheetReferenceReader reader,
        ITextCatalog texts,
        ISheetFormatGate gate,
        ConditionalPanelServices panels) : base(context)
    {
        _formatting = formatting;
        _status = status;
        _editors = editors;
        _formulas = formulas;
        _completion = completion;
        _sources = sources;
        _reader = reader;
        _texts = texts;
        _gate = gate;
        _panels = panels ?? throw new ArgumentNullException(nameof(panels));
        context.TargetChanged += (_, _) => Retarget();
        context.SelectionChanged += (_, _) => _shown?.FollowSelection();
    }

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.conditional.gallery") with
        {
            IconKey = "ledger.conditional.gallery",
            MenuPath = "format/conditional",
            Surface = CommandSurface.Ribbon | CommandSurface.Palette,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.Cell | SelectionKind.CellRange,
            EnabledWhen = _ => _formatting.CanFormat,
            RibbonControl = new ChoiceSpec(() => _panels.Gallery.Choices(_texts), () => null)
            {
                Look = RibbonChoiceLook.Band,
                Band = new RibbonBandSpec(1, 6, 1.4) { PopoverTileWidth = 84, PopoverColumns = 7 },
                MoreCommandId = "ledger.conditional.manage",
                Hover = Preview,
            },
            Execute = (ctx, ct) => ChooseAsync(ctx.Argument as string, ct),
        },

        Prototype("ledger.conditional.condition") with
        {
            IconKey = "ledger.conditional.greater",
            MenuPath = "format/conditional",
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.Cell | SelectionKind.CellRange,
            EnabledWhen = _ => _formatting.Accepts("ledger.conditional.condition"),
            Execute = (_, ct) => AddConditionAsync(ct),
        },

        Prototype("ledger.conditional.manage") with
        {
            IconKey = "ledger.conditional.manage",
            MenuPath = "format/conditional",
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => _formatting.CanFormat,
            Execute = (_, _) =>
            {
                if (_panels.Store.Sheet is { } sheet && !_gate.Refuses(sheet)) ShowRules();
                return Task.CompletedTask;
            },
        },
    ];

    public ConditionalRulesPanel? ShownPanel => _shown;

    public void ShowRules()
    {
        if (_panels.Store.Sheet is null) return;
        _panels.Panel.Register(new SidePanelPage(RulesPageKey, () =>
        {
            _shown = new ConditionalRulesPanel(_panels.Store, () => Context.Selection, this, _editors, _texts,
                canonical => _formulas.ToDisplay(canonical, _texts.Language.ToCode()));
            return _shown;
        }));
        _panels.Panel.Show(RulesPageKey);
    }

    public async Task<bool> EditAsync(ConditionalRule rule, int position, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (Context.Workbook is not { } workbook || Context.History is not { } history || _panels.Store.Sheet is not { } sheet || _gate.Refuses(sheet)) return false;

        var language = _texts.Language.ToCode();
        var formula = rule.Formula is { Length: > 0 } canonical ? _formulas.ToDisplay(canonical, language).TrimStart('=') : string.Empty;
        rule = rule with { Thresholds = [.. rule.Thresholds.Select(threshold => Shown(threshold, language))] };
        var title = _texts[position < 0 ? "command.ledger.conditional.condition.title" : "conditional.action.edit"];
        var returnTo = _panels.Panel.Pages.Contains(RulesPageKey) ? RulesPageKey : null;
        while (true)
        {
            var view = new ConditionalRuleEditorView(rule, formula, _sources.For(Dialogs.ReferenceShape.RangeList), _editors, _texts, narrow: true);
            var draft = await _panels.LivePanels.EditAsync<ConditionalRuleDraft>(history, RulePageKey, title, view, preview =>
            {
                if (Complete(workbook, preview, language) is { } shown) _panels.Store.Replace(Place(shown, position), title);
            }, ct, returnTo).ConfigureAwait(true);
            if (draft is null) return false;

            if (Complete(workbook, draft, language) is { } built)
            {
                _panels.Store.Replace(Place(built, position), title);
                _shown?.Reload();
                return true;
            }
            _status.Report(_texts["status.condition.incomplete"], NotificationSeverity.Warning);
            rule = draft.Rule;
            formula = draft.TypedFormula;
        }
    }

    private ConditionalThreshold Shown(ConditionalThreshold threshold, string language)
    {
        if (threshold is not { Kind: ConditionalThresholdKind.Formula, Formula: { Length: > 0 } canonical }) return threshold;
        var marked = canonical.StartsWith('=');
        var shown = _formulas.ToDisplay(marked ? canonical : "=" + canonical, language);
        return threshold with { Formula = marked ? shown : shown.TrimStart('=') };
    }

    public void Preview(string? key)
    {
        if (Context.History is not { } history) return;
        if (_hover is not null && !_hover.Showing) _hover = null;
        _hover?.Revert();
        if (key is null || !_formatting.CanFormat || _panels.Gallery.Entry(key) is not { } entry || _panels.Store.Sheet is not { } sheet) return;
        var rule = _panels.Gallery.Build(entry, Context.Selection, sheet);
        _hover = new LivePreviewSession(history, _texts["command.ledger.conditional.gallery.title"]);
        _hover.Show(() => _panels.Store.Replace(Place(rule, -1), _texts["command.ledger.conditional.gallery.title"]));
    }

    public async Task ChooseAsync(string? key, CancellationToken ct)
    {
        Preview(null);
        if (key is null)
        {
            ShowRules();
            return;
        }
        if (_panels.Gallery.Entry(key) is not { } entry || _panels.Store.Sheet is not { } sheet || _gate.Refuses(sheet) || Context.History is not { } history) return;
        var title = _texts.Contains(entry.TitleKey) ? _texts[entry.TitleKey] : _texts["command.ledger.conditional.gallery.title"];
        var rule = _panels.Gallery.Build(entry, Context.Selection, sheet);
        if (entry.Need == ConditionalValueNeed.None)
        {
            _panels.Store.Replace(Place(rule, -1), title);
            return;
        }

        var prompt = new ConditionalValuePrompt(entry, rule, _editors.Catalog, _texts, CultureInfo.CurrentCulture);
        var session = new LivePreviewSession(history, title);
        void Show(object? sender, EventArgs e)
        {
            if (prompt.Current() is { } shown) session.Show(() => _panels.Store.Replace(Place(shown, -1), title));
            else session.Revert();
        }
        prompt.PreviewChanged += Show;
        Show(null, EventArgs.Empty);
        ConditionalRule? chosen;
        try
        {
            chosen = await _panels.Popovers.ShowAsync<ConditionalRule>(prompt,
                new DialogOptions { TitleKey = "conditional.prompt.title", TitleArguments = [title], PreferredWidth = 320 }, ct).ConfigureAwait(true);
        }
        finally
        {
            prompt.PreviewChanged -= Show;
            session.Revert();
        }
        if (chosen is not null) _panels.Store.Replace(Place(chosen, -1), title);
    }

    private IReadOnlyList<ConditionalRule> Place(ConditionalRule rule, int position)
    {
        var rules = _panels.Store.Rules().ToList();
        if (position >= 0 && position < rules.Count) rules[position] = rule;
        else rules.Insert(0, rule);
        return rules;
    }

    private ConditionalRule? Complete(Workbook workbook, ConditionalRuleDraft draft, string language)
    {
        if (_reader.Read(workbook, draft.RangeText, Context.SheetIndex, Dialogs.ReferenceShape.RangeList) is not { Count: > 0 } references
            || references.Any(reference => reference.SheetIndex != Context.SheetIndex))
            return null;
        return _completion.Complete(draft, [.. references.Select(reference => reference.Range)], CultureInfo.CurrentCulture, language);
    }

    private async Task AddConditionAsync(CancellationToken ct)
    {
        if (_panels.Store.Sheet is not { } sheet || _gate.Refuses(sheet)) return;
        if (!_panels.Panel.Pages.Contains(RulesPageKey)) ShowRules();
        await EditAsync(_editors.Catalog.Default(ConditionalRuleKind.CellValue, Context.Selection), -1, ct).ConfigureAwait(true);
    }

    private void Retarget()
    {
        if (_watched is not null) _watched.Changed -= OnHistoryChanged;
        _watched = Context.History;
        _hover = null;
        if (_watched is not null) _watched.Changed += OnHistoryChanged;
        if (Context.Workbook is null)
        {
            _shown = null;
            _panels.Panel.Unregister(RulesPageKey);
        }
        else _shown?.Reload();
    }

    private void OnHistoryChanged(object? sender, EventArgs e) => _shown?.Reload();
}
