using PulseOffice.Document.Forms;

namespace PulseOffice.Presentations;

public sealed class PresentationMacroReferences(Presentation deck) : IMacroReferences
{
    public Action? Rename(string from, string to)
    {
        var undo = new MacroReferenceUndo();
        foreach (var slide in deck.Slides)
        {
            foreach (var action in slide.Interactions.ToList())
            {
                if (action.Kind != InteractionKind.RunMacro || !MacroReferenceNames.Refers(action.Reference, from)) continue;
                slide.SetInteraction(action with { Reference = to });
                undo.Add(() => slide.SetInteraction(action));
            }
            foreach (var element in slide.Elements.ToList())
            {
                if (element is not ObjectElement { Content: FormControlObject control } placed
                    || MacroReferenceNames.Renamed(control.Properties, from, to) is not { } properties) continue;
                slide.Replace(placed with { Content = control with { Properties = properties } });
                undo.Add(() => slide.Replace(placed));
            }
        }
        return undo.Build();
    }
}
