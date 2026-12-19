using PulseOffice.Document.Embedding;
using PulseOffice.Formulas.Editor;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI.ObjectDialogs;

public sealed class FormulaEditDialog(IFormulaPrompt prompt, IActiveDeckContext context, IDialogService dialogs, ITextCatalog texts)
    : DeckObjectDialog(context, dialogs, texts)
{
    public override string Id => "deck.object.editFormula";

    public override bool EditsOnDoubleClick => true;

    protected override CommandSurface Surface => CommandSurface.Advanced | CommandSurface.ContextMenu;

    protected override string HistoryKey => "command.deck.object.editFormula.title";

    protected override bool Accepts(SlideElement element) => element is ObjectElement { Content: FormulaObject };

    protected override async Task<SlideElement?> EditAsync(SlideElement element, Presentation deck, CancellationToken ct)
    {
        var target = (ObjectElement)element;
        var formula = (FormulaObject)target.Content;
        return await prompt.AskAsync(formula.Expression, HistoryKey, ct).ConfigureAwait(true) is { } expression && expression != formula.Expression
            ? target with { Content = formula with { Expression = expression } }
            : null;
    }
}
