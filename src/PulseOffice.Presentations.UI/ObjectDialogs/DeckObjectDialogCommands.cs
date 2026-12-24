using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Presentations.UI.ObjectDialogs;

public interface IDeckObjectEditing
{
    bool TryEditSelection();

    Task EditStyleAsync(CancellationToken ct);
}

public sealed class DeckObjectDialogCommands(
    IActiveDeckContext context,
    IDialogService dialogs,
    IShapeStyling styling,
    PulseOffice.UI.Controls.Formatting.IFormatPanelOpener format,
    ITextCatalog texts,
    IFontworkPrompt fontworks,
    PulseOffice.Formulas.Editor.IFormulaPrompt formulas,
    PulseOffice.UI.Controls.Formatting.IChartPartFocus? parts = null,
    IPackagedObjectActivation? packaged = null,
    ChartDataEditDialog? chartData = null) : IDeckObjectEditing
{
    private IEnumerable<DeckFormatPanelCommand> PanelCommands()
    {
        bool Styled(SlideElement element) => element is TextElement || element is ObjectElement { Content: var content } && styling.Editable(content) is not null;
        bool Labelled(SlideElement element) => element is ObjectElement or TextElement;
        yield return new DeckFormatPanelCommand("deck.object.format", null, CommandSurface.Advanced | CommandSurface.ContextMenu, _ => true, context, format);
        yield return new DeckFormatPanelCommand("deck.object.style", "fill", CommandSurface.Common, Styled, context, format);
        yield return new DeckFormatPanelCommand("deck.object.area", "fill", CommandSurface.Advanced, Styled, context, format);
        yield return new DeckFormatPanelCommand("deck.object.line", "line", CommandSurface.Advanced, Styled, context, format);
        yield return new DeckFormatPanelCommand("deck.object.effects", "effects", CommandSurface.Advanced, Styled, context, format);
        yield return new DeckFormatPanelCommand("deck.object.textAttributes", "text", CommandSurface.Advanced, Styled, context, format);
        yield return new DeckFormatPanelCommand("deck.object.positionSize", "size", CommandSurface.Advanced, _ => true, context, format);
        yield return new DeckFormatPanelCommand("deck.object.altText", "properties", CommandSurface.Advanced, Labelled, context, format);
        yield return new DeckFormatPanelCommand("deck.chart.edit", PulseOffice.UI.Controls.Formatting.ChartPartFocus.TypeSection, CommandSurface.Advanced | CommandSurface.ContextMenu, IsChart, context, format);
        yield return new DeckFormatPanelCommand("deck.object.mediaOptions", "media", CommandSurface.Common, element => element is MediaElement, context, format);
    }

    private IEnumerable<DeckObjectDialog> Dialogs()
    {
        yield return new FontworkEditDialog(fontworks, context, dialogs, texts);
        yield return new FormulaEditDialog(formulas, context, dialogs, texts);
        if (chartData is not null) yield return chartData;
    }

    private static bool IsChart(SlideElement element) => element is ObjectElement { Content: PulseOffice.Charts.ChartDefinition };

    public bool TryEditSelection()
    {
        if (context.Target?.Selected() is { } selected && IsChart(selected))
        {
            format.Open(parts?.Take() ?? PulseOffice.UI.Controls.Formatting.ChartPartFocus.TypeSection);
            return true;
        }

        if (context.Target?.Selected() is ObjectElement { Content: PulseOffice.Document.Embedding.PackagedObject }) return packaged?.Open(PulseOffice.Foundation.Modules.ModuleKind.Presentations) == true;

        if (Dialogs().FirstOrDefault(dialog => dialog.EditsOnDoubleClick && dialog.CanEditSelection) is not { } dialog) return false;

        _ = dialog.RunAsync(CancellationToken.None);
        return true;
    }

    public Task EditStyleAsync(CancellationToken ct)
    {
        format.Open("fill");
        return Task.CompletedTask;
    }

    public IEnumerable<CommandDefinition> GetCommands() => [.. PanelCommands().Select(command => command.ToCommand()), .. Dialogs().Select(dialog => dialog.ToCommand())];
}
