using Avalonia.Input;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckChromeKeys(IObjectNudgeKeys nudges)
{
    public bool KeyDown(KeyEventArgs e, SlideView canvas, ChosenChrome? chosen, bool readOnly, NudgeSteps steps)
    {
        if (chosen is null) return false;
        var handled = e.Key switch
        {
            Key.Escape when e.KeyModifiers == KeyModifiers.None => Leave(canvas),
            Key.Delete or Key.Back when e.KeyModifiers == KeyModifiers.None && !readOnly && chosen.Hide is { } hide => Run(hide),
            _ when readOnly => false,
            _ => nudges.Read(PulseOffice.Foundation.Modules.ModuleKind.Presentations, e.Key, e.KeyModifiers) is { } nudge && Nudge(chosen, nudge, steps),
        };
        if (handled) e.Handled = true;
        return handled;
    }

    public bool Nudge(ChosenChrome chosen, ObjectNudge nudge, NudgeSteps steps)
    {
        var bounds = chosen.Place.Bounds;
        var (x, y, width, height) = nudge.Apply(bounds.Left.Value, bounds.Top.Value, bounds.Width.Value, bounds.Height.Value, steps, steps.Normal);
        chosen.Move(new DocumentRect(new Twip((int)x), new Twip((int)y), new Twip((int)width), new Twip((int)height)));
        return true;
    }

    public bool Cycle(KeyEventArgs e, SlideView canvas, ISlideObjectCycle objects)
    {
        if (e.Key != Key.Tab || e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift) || canvas.Slide is not { } slide || canvas.Selection.Count > 1) return false;
        var shown = canvas.ShownChrome();
        if (shown.Count == 0) return false;
        var backwards = e.KeyModifiers == KeyModifiers.Shift;
        var at = canvas.SelectedChrome is { } kind ? shown.ToList().IndexOf(kind) : -1;
        if (at < 0)
        {
            var edge = objects.Next(slide, null, !backwards);
            if (edge is not null && canvas.SelectedElement?.Id != edge.Id) return false;
            canvas.SelectChrome(backwards ? shown[^1] : shown[0]);
        }
        else if (at + (backwards ? -1 : 1) is var next && next >= 0 && next < shown.Count) canvas.SelectChrome(shown[next]);
        else
        {
            canvas.SelectChrome(null);
            return false;
        }
        e.Handled = true;
        return true;
    }

    private bool Leave(SlideView canvas)
    {
        canvas.SelectChrome(null);
        return true;
    }

    private bool Run(Action action)
    {
        action();
        return true;
    }
}
