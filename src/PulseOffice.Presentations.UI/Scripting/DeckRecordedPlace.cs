using PulseOffice.Shell;

namespace PulseOffice.Presentations.UI.Scripting;

public sealed class DeckRecordedPlace(IActiveDeckContext context) : IRecordedPlace
{
    public IReadOnlyList<ScriptCallStep> Of(object model)
    {
        if (context.Target is not { } target || !ReferenceEquals(target.Deck, model) || target.CurrentSlide() is not { } slide) return [];

        var number = (double)(target.Deck.IndexOf(slide) + 1);
        var shape = target.Selected() is { } selected ? slide.InZOrder().ToList().IndexOf(selected) : -1;
        return shape >= 0
            ? [new ScriptCallStep("deck", "SelectShape", [number, (double)(shape + 1)])]
            : [new ScriptCallStep("deck", "GoTo", [number])];
    }
}
