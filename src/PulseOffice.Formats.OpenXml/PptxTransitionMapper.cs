using PulseOffice.Formats;
using DocumentFormat.OpenXml;
using PulseOffice.Presentations;
using System.Xml.Linq;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

public sealed class PptxTransitionMapper
{
    private const int LongestTimingMs = 3_600_000;

    private const string PMain = "http://schemas.openxmlformats.org/presentationml/2006/main";

    private const string P14 = "http://schemas.microsoft.com/office/powerpoint/2010/main";

    private const string P15 = "http://schemas.microsoft.com/office/powerpoint/2012/main";

    private const string P159 = "http://schemas.microsoft.com/office/powerpoint/2015/09/main";

    private readonly INativeTransitionTable _natives;
    private readonly ITransitionFamilies _families;

    private readonly IReadOnlyList<(string Prefix, string Uri)> _namespaces = [("p", PMain), ("p14", P14), ("p15", P15), ("p159", P159)];

    private readonly IReadOnlyList<(string Element, string Attribute, string Value)> _defaults =
    [
        ("p:split", "orient", "horz"), ("p:split", "dir", "out"), ("p:zoom", "dir", "out"),
        ("p:blinds", "dir", "horz"), ("p:checker", "dir", "horz"), ("p:comb", "dir", "horz"), ("p:randomBar", "dir", "horz"),
        ("p:push", "dir", "l"), ("p:wipe", "dir", "l"), ("p:cover", "dir", "l"), ("p:pull", "dir", "l"), ("p:strips", "dir", "lu"),
        ("p:wheel", "spokes", "4"), ("p14:wheelReverse", "spokes", "4"), ("p14:ripple", "dir", "center"),
        ("p14:prism", "dir", "l"), ("p14:prism", "isContent", "0"), ("p14:prism", "isInverted", "0"),
        ("p14:vortex", "dir", "l"), ("p14:pan", "dir", "l"), ("p14:glitter", "dir", "l"), ("p14:glitter", "pattern", "diamond"),
        ("p14:switch", "dir", "r"), ("p14:flip", "dir", "r"), ("p14:gallery", "dir", "l"), ("p14:ferris", "dir", "l"),
        ("p14:conveyor", "dir", "l"), ("p14:doors", "dir", "vert"), ("p14:window", "dir", "vert"), ("p14:warp", "dir", "in"),
        ("p14:flythrough", "dir", "in"), ("p14:shred", "dir", "in"), ("p14:shred", "pattern", "strip"), ("p14:reveal", "dir", "l"),
        ("p15:prstTrans", "invX", "0"),
    ];

    public PptxTransitionMapper() : this(new NativeTransitionTable(), new TransitionFamilies())
    {
    }

    public PptxTransitionMapper(INativeTransitionTable natives) : this(natives, new TransitionFamilies())
    {
    }

    public PptxTransitionMapper(INativeTransitionTable natives, ITransitionFamilies families)
    {
        _natives = natives;
        _families = families;
    }

    public P.Transition? ToTransition(SlideTransition transition)
    {
        if (transition.IsEmpty) return null;

        var element = new P.Transition
        {
            Speed = transition.DurationMs switch
            {
                <= 625 => P.TransitionSpeedValues.Fast,
                >= 875 => P.TransitionSpeedValues.Slow,
                _ => P.TransitionSpeedValues.Medium,
            },
        };

        if (transition.AdvancesAfterTime)
        {
            element.AdvanceOnClick = transition.Advance == AdvanceMode.OnClickOrAfterTime;
            element.AdvanceAfterTime = transition.AdvanceAfterMs.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
        }
        else
        {
            element.AdvanceOnClick = transition.Advance != AdvanceMode.TriggerOnly;
        }

        if (!transition.IsNone)
        {
            var effect = EffectXml(transition);
            if (Namespace(effect) == PMain) ReplaceEffect(element, effect);
            else element.Append(new P.FadeTransition());
        }
        return element;
    }

    public bool ReachesOoxml(SlideTransition transition) =>
        transition.CurrentNative is not { Format: NativeTransition.Odf } native || _natives.OoxmlFor(native.Payload) is not null;

    public void Append(P.Slide slide, SlideTransition transition)
    {
        if (ToTransition(transition) is not { } fallback) return;

        var choice = (P.Transition)fallback.CloneNode(true);
        var required = "p14";
        if (!transition.IsNone)
        {
            var native = EffectXml(transition);
            ReplaceEffect(choice, native);
            var space = Namespace(native);
            required = space == PMain ? required : _namespaces.First(entry => entry.Uri == space).Prefix;
        }
        choice.SetAttribute(new OpenXmlAttribute("p14", "dur", P14,
            Math.Max(1, transition.DurationMs).ToString(System.Globalization.CultureInfo.InvariantCulture)));

        slide.AddNamespaceDeclaration("mc", "http://schemas.openxmlformats.org/markup-compatibility/2006");
        slide.AddNamespaceDeclaration("p14", P14);
        if (required != "p14")
            slide.AddNamespaceDeclaration(required, _namespaces.First(entry => entry.Prefix == required).Uri);
        slide.Append(new AlternateContent(
            new AlternateContentChoice(choice) { Requires = required },
            new AlternateContentFallback(fallback)));
    }

    public P.Transition? Find(P.Slide? slide) =>
        slide?.GetFirstChild<P.Transition>()
        ?? slide?.Elements<AlternateContent>().SelectMany(content => content.Elements<AlternateContentFallback>()).SelectMany(fallback => fallback.Elements<P.Transition>()).FirstOrDefault()
        ?? slide?.Descendants<P.Transition>().LastOrDefault();

    public SlideTransition? FromSlide(P.Slide? slide)
    {
        if (FromTransition(Find(slide)) is not { } transition) return null;

        var exact = slide?.Descendants<P.Transition>()
            .Select(element => element.GetAttributes().FirstOrDefault(a => a.LocalName == "dur" && a.NamespaceUri == P14).Value)
            .FirstOrDefault(value => value is not null);

        if (NativeEffect(slide) is { } native && Match(native) is { } read)
        {
            transition = transition with { Kind = read.Kind, Direction = read.Direction };
            if (_natives.Key(native) != _natives.Key(StandardXml(transition)))
                transition = transition with { Native = new NativeTransition(NativeTransition.Ooxml, native, read.Kind, read.Direction) };
        }
        else if (NativeEffect(slide) is { } unknown)
        {
            transition = transition with { Native = new NativeTransition(NativeTransition.Ooxml, unknown, transition.Kind, transition.Direction) };
        }

        return int.TryParse(exact, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var ms) && ms > 0
            ? transition with { DurationMs = Math.Min(ms, LongestTimingMs) }
            : transition;
    }

    public SlideTransition? FromTransition(P.Transition? transition)
    {
        if (transition is null) return null;

        var effect = transition.ChildElements.FirstOrDefault(IsEffect);
        var (kind, direction) = effect is null
            ? (TransitionKind.None, TransitionDirection.None)
            : Match(Qualified(effect)) ?? (TransitionKind.Fade, TransitionDirection.None);

        return new SlideTransition
        {
            Kind = kind,
            Direction = direction,
            DurationMs = transition.Speed?.Value switch
            {
                var s when s == P.TransitionSpeedValues.Medium => 750,
                var s when s == P.TransitionSpeedValues.Slow => 1000,
                _ => 500,
            },
            Advance = (transition.AdvanceAfterTime is null, transition.AdvanceOnClick?.Value == false) switch
            {
                (true, true) => AdvanceMode.TriggerOnly,
                (true, false) => AdvanceMode.OnClick,
                (false, true) => AdvanceMode.AfterTime,
                _ => AdvanceMode.OnClickOrAfterTime,
            },
            AdvanceAfterMs = int.TryParse(transition.AdvanceAfterTime?.Value, System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture, out var ms) ? Math.Clamp(ms, 0, LongestTimingMs) : 0,
        };
    }

    private string EffectXml(SlideTransition transition) => NativeXml(transition) ?? StandardXml(transition);

    private string? NativeXml(SlideTransition transition) => transition.CurrentNative switch
    {
        { Format: NativeTransition.Ooxml } native => native.Payload,
        { Format: NativeTransition.Odf } native => _natives.OoxmlFor(native.Payload) ?? ThroughColour(native.Payload),
        _ => null,
    };

    private string? ThroughColour(string payload) =>
        payload.Contains(" fadeOverColor fadeColor=", StringComparison.Ordinal) ? _natives.OoxmlFor($"{payload[..payload.IndexOf(" fadeColor=", StringComparison.Ordinal)]} fadeColor={SmilTransition.Black}") : null;

    private string StandardXml(SlideTransition transition)
    {
        var family = _families.Find(transition.Kind) is { Kind: not TransitionKind.None } found ? found : _families.Find(TransitionKind.Fade)!;
        var form = family.Form(transition.Direction);
        var element = new XElement(Name(form.Element));
        foreach (var (name, value) in form.Attributes)
            element.Add(new XAttribute(name, value));
        element.Add(new XAttribute(XNamespace.Xmlns + Prefix(form.Element), element.Name.NamespaceName));
        return element.ToString(SaveOptions.DisableFormatting);
    }

    private (TransitionKind Kind, TransitionDirection Direction)? Match(string xml)
    {
        var element = XElement.Parse(xml);
        var candidates = _families.All
            .Where(family => family.Kind != TransitionKind.None)
            .SelectMany(family => family.Forms.Select(form => (family.Kind, form)))
            .Where(entry => Name(entry.form.Element) == element.Name)
            .ToList();
        if (candidates.Count == 0) return null;
        var actual = Attributes(element, candidates[0].form.Element);
        var best = candidates
            .Select(entry => (entry, misses: entry.form.Attributes.Count(attribute => !actual.TryGetValue(attribute.Name, out var value) || value != attribute.Value),
                hits: entry.form.Attributes.Count(attribute => actual.TryGetValue(attribute.Name, out var value) && value == attribute.Value)))
            .OrderBy(score => score.misses)
            .ThenByDescending(score => score.hits)
            .ThenBy(score => Specific(score.entry.form))
            .First();
        return (best.entry.Kind, best.entry.form.Direction);
    }

    private int Specific(TransitionForm form) =>
        form.Attributes.Count(attribute => !_defaults.Contains((form.Element, attribute.Name, attribute.Value)));

    private Dictionary<string, string> Attributes(XElement element, string qualified)
    {
        var values = element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration && attribute.Name.Namespace == XNamespace.None)
            .ToDictionary(attribute => attribute.Name.LocalName, attribute => attribute.Value is "true" ? "1" : attribute.Value is "false" ? "0" : attribute.Value, StringComparer.Ordinal);
        foreach (var (_, name, value) in _defaults.Where(entry => entry.Element == qualified))
            values.TryAdd(name, value);
        return values;
    }

    private string Prefix(string qualified) => qualified.Split(':')[0];

    private XName Name(string qualified) =>
        XName.Get(qualified.Split(':')[1], _namespaces.First(entry => entry.Prefix == Prefix(qualified)).Uri);

    private string Namespace(string xml) => XElement.Parse(xml).Name.NamespaceName;

    private void ReplaceEffect(P.Transition transition, string xml)
    {
        foreach (var effect in transition.ChildElements.Where(IsEffect).ToList())
            effect.Remove();
        var holder = new P.Transition($"<p:transition xmlns:p=\"{PMain}\">{xml}</p:transition>");
        var added = holder.FirstChild!.CloneNode(true);
        foreach (var (prefix, uri) in _namespaces)
            if (added.NamespaceDeclarations.Any(declaration => declaration.Key == prefix && declaration.Value == uri))
                added.RemoveNamespaceDeclaration(prefix);
        transition.PrependChild(added);
    }

    private bool IsEffect(OpenXmlElement element) =>
        element is not (P.SoundAction or P.ExtensionListWithModification) && element.LocalName != "extLst";

    private string? NativeEffect(P.Slide? slide)
    {
        var transition = slide?.Descendants<AlternateContentChoice>().SelectMany(choice => choice.Elements<P.Transition>()).FirstOrDefault()
            ?? Find(slide);
        return transition?.ChildElements.FirstOrDefault(IsEffect) is { } effect
            ? XElement.Parse(Qualified(effect)).ToString(SaveOptions.DisableFormatting)
            : null;
    }

    private string Qualified(OpenXmlElement effect)
    {
        var clone = effect.CloneNode(true);
        if (clone.LookupNamespace(clone.Prefix) is null)
            clone.AddNamespaceDeclaration(clone.Prefix, clone.NamespaceUri);
        return clone.OuterXml;
    }
}
