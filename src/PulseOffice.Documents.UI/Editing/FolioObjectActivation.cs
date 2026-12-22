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

    void PointChart(FolioEditor editor, Avalonia.Rect bounds, Avalonia.Point point);
}

public sealed class FolioObjectActivation(
    IFolioObjectEditing objects,
    PulseOffice.Formulas.Editor.IFormulaPrompt? formulas = null,
    IFontworkPrompt? fontworks = null,
    PulseOffice.UI.Controls.Formatting.IFormatPanelOpener? format = null,
    PulseOffice.UI.Controls.Formatting.IChartPartFocus? parts = null,
    PulseOffice.UI.Commands.IPackagedObjectActivation? packaged = null,
    PulseOffice.UI.Controls.Formulas.IFormulaObjectRenderer? formulaSizes = null) : IFolioObjectActivation
{
    public bool CanEditFormula(FolioEditor editor) => formulas is not null && !editor.ReadOnly() && Formula(editor) is not null;

    public async Task<bool> EditFormulaAsync(FolioEditor editor, CancellationToken ct)
    {
        if (formulas is null || Formula(editor) is not { } formula) return false;
        if (await formulas.AskAsync(formula.Expression, "command.folio.object.editFormula.title", ct).ConfigureAwait(true) is not { } expression
            || expression == formula.Expression || !CanEditFormula(editor)) return false;
        if (formulaSizes is null || objects.Selected(editor) is not { } placed)
            return objects.Replace(editor, value => value is FormulaObject current ? current with { Expression = expression } : value);
        var edited = formula with { Expression = expression };
        var size = formulaSizes.NaturalSize(edited);
        return objects.ReplaceContents(editor, new Dictionary<string, EmbeddedObject> { [placed.Id] = edited with { NaturalSize = size } },
            new Dictionary<string, PulseOffice.Foundation.Units.DocumentSize> { [placed.Id] = size });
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
        : Task.FromResult(OpenPackaged(editor) || OpenChart(editor));

    public void PointChart(FolioEditor editor, Avalonia.Rect bounds, Avalonia.Point point)
    {
        if (Chart(editor) is { } chart) parts?.Point(chart, bounds, point);
    }

    private bool OpenPackaged(FolioEditor editor) =>
        objects.Selected(editor) is { Content: EmbeddedContent { Value: PackagedObject } } && packaged?.Open(PulseOffice.Foundation.Modules.ModuleKind.Documents) == true;

    private bool OpenChart(FolioEditor editor)
    {
        if (format is null || editor.ReadOnly() || Chart(editor) is null) return false;
        format.Open(parts?.Take() ?? PulseOffice.UI.Controls.Formatting.ChartPartFocus.TypeSection);
        return true;
    }

    private PulseOffice.Charts.ChartDefinition? Chart(FolioEditor editor) =>
        objects.Selected(editor) is { Content: EmbeddedContent { Value: PulseOffice.Charts.ChartDefinition chart } } ? chart : null;

    private FormulaObject? Formula(FolioEditor editor) =>
        objects.Selected(editor) is { Content: EmbeddedContent { Value: FormulaObject formula } } ? formula : null;

    private FontworkObject? Fontwork(FolioEditor editor) =>
        objects.Selected(editor) is { Content: EmbeddedContent { Value: FontworkObject fontwork } } ? fontwork : null;
}
