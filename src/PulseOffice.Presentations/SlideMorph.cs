using PulseOffice.Text.Rich;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Presentations;

public sealed record MorphPair(SlideElement From, SlideElement To);

public sealed record MorphPlan(IReadOnlyList<MorphPair> Pairs)
{
    public MorphPair? From(string id) => Pairs.FirstOrDefault(pair => pair.From.Id == id);

    public MorphPair? To(string id) => Pairs.FirstOrDefault(pair => pair.To.Id == id);
}

public interface ISlideMorph
{
    MorphPlan Plan(Slide from, Slide to);

    ElementVisual Outgoing(MorphPlan plan, string id, double progress);

    ElementVisual Incoming(MorphPlan plan, string id, double progress);
}

public sealed class SlideMorph : ISlideMorph
{
    public MorphPlan Plan(Slide from, Slide to)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        var waiting = from.Elements.Where(element => !element.Hidden).ToList();
        var pairs = new List<MorphPair>();
        var rules = new Func<SlideElement, SlideElement, bool>[]
        {
            (a, b) => a.Id == b.Id,
            (a, b) => Name(a) is { Length: > 0 } name && name == Name(b),
            (a, b) => a is TextElement { Text.Role: not PlaceholderRole.Free } x && b is TextElement y && x.Text.Role == y.Text.Role,
            (a, b) => a is TextElement x && b is TextElement y && x.Text.PlainText.Length > 0 && x.Text.PlainText == y.Text.PlainText,
            (a, b) => a is ObjectElement { Content: var x } && b is ObjectElement { Content: var y } && x.GetType() == y.GetType()
                && Unique(from, a) && Unique(to, b),
        };
        var remaining = to.Elements.Where(element => !element.Hidden).ToList();
        foreach (var rule in rules)
        {
            foreach (var target in remaining.ToList())
            {
                if (waiting.FirstOrDefault(source => rule(source, target)) is not { } match) continue;
                pairs.Add(new MorphPair(match, target));
                waiting.Remove(match);
                remaining.Remove(target);
            }
        }
        return new MorphPlan(pairs);
    }

    public ElementVisual Outgoing(MorphPlan plan, string id, double progress)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var t = Eased(progress);
        return plan.From(id) is { } pair ? Toward(pair.From.Bounds, Between(pair.From.Bounds, pair.To.Bounds, t), 1) : ElementVisual.Shown with { Opacity = 1 - t };
    }

    public ElementVisual Incoming(MorphPlan plan, string id, double progress)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var t = Eased(progress);
        return plan.To(id) is { } pair ? Toward(pair.To.Bounds, Between(pair.From.Bounds, pair.To.Bounds, t), 1) : ElementVisual.Shown;
    }

    private ElementVisual Toward(DocumentRect natural, DocumentRect shown, double opacity)
    {
        var stretchX = natural.Width.Value > 0 ? (double)shown.Width.Value / natural.Width.Value : 1;
        var stretchY = natural.Height.Value > 0 ? (double)shown.Height.Value / natural.Height.Value : 1;
        return new ElementVisual(opacity, Centre(shown.Left, shown.Width) - Centre(natural.Left, natural.Width), Centre(shown.Top, shown.Height) - Centre(natural.Top, natural.Height), 1)
        {
            Stretch = (stretchX, stretchY),
        };
    }

    private double Centre(Twip start, Twip length) => start.Value + length.Value / 2.0;

    private DocumentRect Between(DocumentRect from, DocumentRect to, double t) => new(
        Lerp(from.Left, to.Left, t), Lerp(from.Top, to.Top, t), Lerp(from.Width, to.Width, t), Lerp(from.Height, to.Height, t));

    private Twip Lerp(Twip from, Twip to, double t) => new((int)Math.Round(from.Value + (to.Value - from.Value) * t));

    private double Eased(double progress)
    {
        var t = Math.Clamp(progress, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private string? Name(SlideElement element) => element is ObjectElement { Content.Name: { } name } ? name : null;

    private bool Unique(Slide slide, SlideElement element) =>
        element is ObjectElement { Content: var content } && slide.Elements.OfType<ObjectElement>().Count(other => other.Content.GetType() == content.GetType()) == 1;
}
