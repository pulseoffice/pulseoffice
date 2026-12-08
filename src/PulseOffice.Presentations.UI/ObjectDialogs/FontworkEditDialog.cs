using PulseOffice.Drawing.Fontwork;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Presentations.UI.ObjectDialogs;

public sealed class FontworkEditDialog(IFontworkPrompt prompt, IActiveDeckContext context, IDialogService dialogs, ITextCatalog texts)
    : DeckObjectDialog(context, dialogs, texts)
{
    public override string Id => "deck.object.editFontwork";

    public override bool EditsOnDoubleClick => true;

    protected override CommandSurface Surface => CommandSurface.Advanced | CommandSurface.ContextMenu;

    protected override string HistoryKey => "command.deck.object.editFontwork.title";

    protected override bool Accepts(SlideElement element) => element is ObjectElement { Content: FontworkObject };

    protected override async Task<SlideElement?> EditAsync(SlideElement element, Presentation deck, CancellationToken ct)
    {
        var target = (ObjectElement)element;
        return await prompt.EditAsync("command.deck.object.editFontwork.title", (FontworkObject)target.Content, ct).ConfigureAwait(true) is { } edited
            ? target with { Content = edited }
            : null;
    }
}
