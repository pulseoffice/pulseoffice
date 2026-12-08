using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Fontwork;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioObjectActivation
{
    bool CanEditFormula(FolioEditor editor);

    Task<bool> EditFormulaAsync(FolioEditor editor, CancellationToken ct);

    bool CanEditFontwork(FolioEditor editor);

    Task<bool> EditFontworkAsync(FolioEditor editor, CancellationToken ct);

    Task<bool> ActivateAsync(FolioEditor editor, CancellationToken ct);
}

public sealed class FolioObjectActivation(
    IFolioObjectEditing objects,
    PulseOffice.Formulas.Editor.IFormulaPrompt? formulas = null,
    IFontworkPrompt? fontworks = null) : IFolioObjectActivation
{
    public bool CanEditFormula(FolioEditor editor) => formulas is not null && !editor.ReadOnly() && Formula(editor) is not null;

    public async Task<bool> EditFormulaAsync(FolioEditor editor, CancellationToken ct)
    {
        if (formulas is null || Formula(editor) is not { } formula) return false;
        if (await formulas.AskAsync(formula.Expression, "command.folio.object.editFormula.title", ct).ConfigureAwait(true) is not { } expression
            || expression == formula.Expression || !CanEditFormula(editor)) return false;
        return objects.Replace(editor, value => value is FormulaObject current ? current with { Expression = expression } : value);
    }

    public bool CanEditFontwork(FolioEditor editor) => fontworks is not null && !editor.ReadOnly() && Fontwork(editor) is not null;

    public async Task<bool> EditFontworkAsync(FolioEditor editor, CancellationToken ct)
    {
        if (fontworks is null || Fontwork(editor) is not { } fontwork) return false;
        if (await fontworks.EditAsync("command.folio.object.editFontwork.title", fontwork, ct).ConfigureAwait(true) is not { } edited
            || edited == fontwork || !CanEditFontwork(editor)) return false;
        return objects.Replace(editor, value => value is FontworkObject { } current && current.Id == fontwork.Id ? edited : value);
    }

    public Task<bool> ActivateAsync(FolioEditor editor, CancellationToken ct) =>
        CanEditFormula(editor) ? EditFormulaAsync(editor, ct)
        : CanEditFontwork(editor) ? EditFontworkAsync(editor, ct)
        : Task.FromResult(false);

    private FormulaObject? Formula(FolioEditor editor) =>
        objects.Selected(editor) is { Content: EmbeddedContent { Value: FormulaObject formula } } ? formula : null;

    private FontworkObject? Fontwork(FolioEditor editor) =>
        objects.Selected(editor) is { Content: EmbeddedContent { Value: FontworkObject fontwork } } ? fontwork : null;
}
