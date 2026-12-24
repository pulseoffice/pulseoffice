using PulseOffice.Text.Rich;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Presentations.UI;

internal interface ISlideRows
{
    int Beside(IReadOnlyList<Control> frames, int current, int direction);
}

internal sealed class SingleColumnRows : ISlideRows
{
    public int Beside(IReadOnlyList<Control> frames, int current, int direction) => current + direction;
}

internal sealed class ArrangedRows(Func<Visual?> panel) : ISlideRows
{
    private const double SameRow = 1;

    public int Beside(IReadOnlyList<Control> frames, int current, int direction)
    {
        if (panel() is not { } root || current < 0 || current >= frames.Count || Area(frames[current], root) is not { } here) return current;
        var others = frames.Select((frame, index) => (Index: index, Area: Area(frame, root)))
            .Where(entry => entry.Area is { } area && (area.Top - here.Top) * direction > SameRow)
            .Select(entry => (entry.Index, Area: entry.Area!.Value)).ToList();
        if (others.Count == 0) return current;
        var nearest = others.Min(entry => Math.Abs(entry.Area.Top - here.Top));
        return others.Where(entry => Math.Abs(entry.Area.Top - here.Top) - nearest < SameRow)
            .MinBy(entry => Math.Abs(entry.Area.Center.X - here.Center.X)).Index;
    }

    private Rect? Area(Control frame, Visual root) =>
        frame.Parent is not null && frame.TranslatePoint(default, root) is { } origin ? new Rect(origin, frame.Bounds.Size) : null;
}

internal sealed class SlideListKeys(DeckViewState state, IDeckViewHost host, ISlideKeyNavigation keys, ISlideRows rows, Func<IReadOnlyList<Control>> frames, Action open, Action keepFocus)
{
    public void Attach(InputElement list) => list.AddHandler(InputElement.KeyDownEvent, OnKey, Avalonia.Interactivity.RoutingStrategies.Bubble);

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Handled || state.Current is not { } current) return;
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            open();
            return;
        }
        if (e.Key is Key.Delete or Key.Back && e.KeyModifiers == KeyModifiers.None)
        {
            e.Handled = true;
            Delete(current);
            return;
        }
        var index = state.Deck.IndexOf(current);
        if (e.Key is Key.Up or Key.Down or Key.Left or Key.Right && e.KeyModifiers == KeyModifiers.Shift)
        {
            e.Handled = true;
            Go(current, Step(e.Key, index), extend: true);
            return;
        }
        var target = e.Key is Key.Up or Key.Down && e.KeyModifiers == KeyModifiers.None
            ? Step(e.Key, index)
            : keys.Target(e.Key, e.KeyModifiers, index, state.Deck.Slides.Count, listFocused: true);
        if (target is not { } next) return;
        e.Handled = true;
        Go(current, next, extend: false);
    }

    private int Step(Key key, int index) => key switch
    {
        Key.Up => rows.Beside(frames(), index, -1),
        Key.Down => rows.Beside(frames(), index, 1),
        Key.Left => index - 1,
        _ => index + 1,
    };

    private void Go(Slide current, int target, bool extend)
    {
        if (target < 0 || target >= state.Deck.Slides.Count || target == state.Deck.IndexOf(current)) return;
        if (extend) state.Slides.ExtendTo(state.Deck, current, state.Deck.Slides[target]);
        else state.Slides.Collapse(state.Deck.Slides[target]);
        keepFocus();
        host.GoToSlide(target);
    }

    private void Delete(Slide current)
    {
        var picked = state.Slides.Ordered(state.Deck, current);
        if (state.Actions.IsReadOnly || picked.Count == 0 || picked.Count >= state.Deck.Slides.Count) return;
        keepFocus();
        state.Actions.DeleteSlides(picked, "deck.action.deleteSlide");
    }
}

internal sealed class SlideListAccessibility(DeckViewState state, IDeckViewHost host)
{
    public void Present(Control list)
    {
        AutomationProperties.SetName(list, state.Texts["deck.slides"]);
        AutomationProperties.SetControlTypeOverride(list, Avalonia.Automation.Peers.AutomationControlType.List);
    }

    public void Present(ViewportLazySlot slot, Slide slide)
    {
        AutomationProperties.SetControlTypeOverride(slot, Avalonia.Automation.Peers.AutomationControlType.ListItem);
        slot.Selection = new FilmstripSelection(state, host, slide);
    }

    public void Name(Control control, Slide slide) => AutomationProperties.SetName(control, NameOf(slide));

    private string NameOf(Slide slide)
    {
        var position = state.Texts.Format("deck.slide.accessibleName", state.Deck.IndexOf(slide) + 1, state.Deck.Slides.Count);
        var title = slide.Elements.OfType<TextElement>()
            .FirstOrDefault(element => element.Text.Role is PlaceholderRole.Title)?.Text.PlainText;
        var named = string.IsNullOrWhiteSpace(title) ? position : $"{position}: {title.Trim()}";
        return slide.Hidden ? $"{named} ({state.Texts["deck.slide.accessibleHidden"]})" : named;
    }
}
