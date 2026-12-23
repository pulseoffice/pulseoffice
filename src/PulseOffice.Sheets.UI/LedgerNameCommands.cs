using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerNameCommands(
    IActiveSheetContext context,
    IStatusBarService status,
    ITextCatalog texts,
    PulseOffice.UI.Controls.Panels.IListPanels panels,
    Panels.LedgerNameSource names,
    INameLabelPrompt prompt,
    PulseOffice.Sheets.Engine.Operations.INamesFromLabels labels) : LedgerCommandSet(context)
{
    public const string PageKey = "names";

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Command("ledger.name.define", "Ctrl+F3", names.DefineAsync),
        Command("ledger.name.manage", null, _ =>
        {
            panels.Show(PageKey, () => names);
            return Task.CompletedTask;
        }),
        Command("ledger.name.fromLabels", null, FromLabelsAsync),
    ];

    private CommandDefinition Command(string id, string? gesture, Func<CancellationToken, Task> run) =>
        Prototype(id) with
        {
            MenuPath = "sheet/names",
            DefaultGesture = gesture,
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => run(ct),
        };

    private async Task FromLabelsAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        var selection = Context.Selection;
        if (selection.IsSingleCell)
        {
            Nothing();
            return;
        }

        if (await prompt.SidesAsync(labels.Guess(sheet, selection), ct).ConfigureAwait(true) is not { } sides) return;
        var planned = labels.Plan(sheet, selection, sides);
        var replacing = planned.Where(name => workbook.FindName(name.Name) is { } existing && existing.Expression != name.Expression).ToList();
        if (replacing.Count > 0 && !await prompt.ReplacesAsync(replacing, ct).ConfigureAwait(true))
            planned = [.. planned.Where(name => !replacing.Contains(name))];
        var created = planned.Select(name => (Name: name, Previous: workbook.FindName(name.Name))).ToList();
        if (created.Count == 0)
        {
            Nothing();
            return;
        }

        void Redo()
        {
            foreach (var (name, _) in created) workbook.DefineName(name);
        }

        void Undo()
        {
            foreach (var (name, previous) in Enumerable.Reverse(created))
            {
                if (previous is null) workbook.RemoveName(name.Name);
                else workbook.DefineName(previous);
            }
        }

        Redo();

        Context.History?.Push(new DelegateAction(texts["command.ledger.name.fromLabels.title"], redo: Redo, undo: Undo));

        status.Report(texts.Format("names.created", created.Count(entry => entry.Previous is null)), NotificationSeverity.Success);
        Context.RequestRefresh();
    }

    private void Nothing() => status.Report(texts["names.fromLabels.nothing"], NotificationSeverity.Warning);
}

public interface INameLabelPrompt
{
    Task<PulseOffice.Sheets.Engine.Operations.LabelSides?> SidesAsync(PulseOffice.Sheets.Engine.Operations.LabelSides guess, CancellationToken ct);

    Task<bool> ReplacesAsync(IReadOnlyList<DefinedName> replacing, CancellationToken ct);
}

public sealed class NameLabelPrompt(IDialogService dialogs, ITextCatalog texts) : INameLabelPrompt
{
    private const string TitleKey = "command.ledger.name.fromLabels.title";

    public async Task<PulseOffice.Sheets.Engine.Operations.LabelSides?> SidesAsync(PulseOffice.Sheets.Engine.Operations.LabelSides guess, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(guess);
        var answers = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(texts["names.fromLabels.explanation"],
            [
                new CheckField("top", texts["names.fromLabels.top"], guess.Top),
                new CheckField("left", texts["names.fromLabels.left"], guess.Left),
                new CheckField("bottom", texts["names.fromLabels.bottom"], guess.Bottom),
                new CheckField("right", texts["names.fromLabels.right"], guess.Right),
            ], texts),
            new DialogOptions { TitleKey = TitleKey, PreferredWidth = 360 }, ct).ConfigureAwait(true);
        return answers is null
            ? null
            : new PulseOffice.Sheets.Engine.Operations.LabelSides(
                answers.GetValueOrDefault("top") is true, answers.GetValueOrDefault("left") is true,
                answers.GetValueOrDefault("bottom") is true, answers.GetValueOrDefault("right") is true);
    }

    public async Task<bool> ReplacesAsync(IReadOnlyList<DefinedName> replacing, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(replacing);
        var answer = await dialogs.ShowAsync<object>(
            new ChoicePromptView(
                texts.Format("names.fromLabels.replace", string.Join(", ", replacing.Select(name => name.Name))),
                string.Empty,
                [
                    new PromptChoice(texts["names.fromLabels.replaceAll"], true, IsDefault: true),
                    new PromptChoice(texts["names.fromLabels.keep"], false, IsCancel: true),
                ],
                texts),
            new DialogOptions { TitleKey = TitleKey, PreferredWidth = 420 }, ct).ConfigureAwait(true);
        return answer is true;
    }
}
