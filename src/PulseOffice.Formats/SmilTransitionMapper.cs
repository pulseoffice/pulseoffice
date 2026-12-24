using PulseOffice.Presentations;

namespace PulseOffice.Formats;

public sealed class SmilTransitionMapper(INativeTransitionTable natives, ITransitionFamilies families)
{
    public SmilTransitionMapper() : this(new NativeTransitionTable(), new TransitionFamilies())
    {
    }

    public SmilTransitionMapper(INativeTransitionTable natives) : this(natives, new TransitionFamilies())
    {
    }

    private readonly IReadOnlySet<TransitionKind> _equivalents = new HashSet<TransitionKind>
    {
        TransitionKind.Flash, TransitionKind.FallOver, TransitionKind.Flip, TransitionKind.Switch, TransitionKind.Vortex, TransitionKind.Ripple,
        TransitionKind.Glitter, TransitionKind.Honeycomb, TransitionKind.Cube, TransitionKind.Box,
    };

    private bool Standard(TransitionFamily family) => family.Forms[0].Ooxml.StartsWith("p:", StringComparison.Ordinal);

    private IEnumerable<TransitionFamily> Owners => families.All
        .Where(family => family.Kind != TransitionKind.None && (Standard(family) || _equivalents.Contains(family.Kind)))
        .Select((family, index) => (family, index))
        .OrderBy(entry => Standard(entry.family) ? 0 : 1)
        .ThenBy(entry => entry.index)
        .Select(entry => entry.family);

    public SmilTransition ToSmil(SlideTransition transition) =>
        Native(transition) ?? Parse(Form(transition).Smil) ?? new SmilTransition("fade", "crossfade", false);

    public SlideTransition FromSmil(string type, string subtype, bool reverse, string? token = null, string? fadeColor = null)
    {
        var payload = Payload(new SmilTransition(type, subtype.Length == 0 ? "default" : subtype, reverse) { FadeColor = fadeColor });
        var (kind, direction) = Tagged(token, payload) ?? Exact(payload) ?? Paired(payload) ?? ByType(type, subtype) ?? (TransitionKind.Fade, TransitionDirection.None);
        var read = new SlideTransition { Kind = kind, Direction = direction };
        return SameSmil(payload, Payload(ToSmil(read)))
            ? read
            : read with { Native = new NativeTransition(NativeTransition.Odf, payload, kind, direction) };
    }

    public System.Xml.Linq.XNamespace ExtensionNamespace { get; } = "urn:pulseoffice:transition";

    public string? ExtensionKind(SlideTransition transition)
    {
        if (Native(transition) is not null || transition.IsNone || families.Find(transition.Kind) is not { } family) return null;
        var form = family.Form(transition.Direction);
        var ambiguous = family.Forms.Any(other => other.Direction != form.Direction && SamePair(other.Smil, form.Smil));
        if (ambiguous) return $"{family.Token}:{form.Direction.ToString().ToLowerInvariant()}";
        return Exact(Payload(ToSmil(transition))) is { } owner && owner.Kind == family.Kind && owner.Direction == form.Direction
            ? null
            : family.Token;
    }

    public bool ReachesOdf(SlideTransition transition) =>
        transition.CurrentNative is not { Format: NativeTransition.Ooxml } native || natives.SmilFor(native.Payload) is not null;

    private TransitionForm Form(SlideTransition transition) =>
        (families.Find(transition.Kind) is { Kind: not TransitionKind.None } family ? family : families.Find(TransitionKind.Fade)!).Form(transition.Direction);

    private (TransitionKind, TransitionDirection)? Tagged(string? token, string payload)
    {
        if (token is null) return null;
        var parts = token.Split(':', 2);
        if (families.All.FirstOrDefault(family => family.Token == parts[0]) is not { } family || family.Kind == TransitionKind.None) return null;
        var named = parts.Length > 1 ? family.Forms.FirstOrDefault(form => string.Equals(form.Direction.ToString(), parts[1], StringComparison.OrdinalIgnoreCase)) : null;
        var form = named ?? family.Forms.FirstOrDefault(candidate => SamePair(candidate.Smil, payload)) ?? family.Forms[0];
        return (family.Kind, form.Direction);
    }

    private (TransitionKind Kind, TransitionDirection Direction)? Exact(string payload) =>
        Owners.SelectMany(family => family.Forms.Select(form => (family.Kind, form)))
            .Where(entry => SamePair(entry.form.Smil, payload))
            .Select(entry => ((TransitionKind, TransitionDirection)?)(entry.Kind, entry.form.Direction))
            .FirstOrDefault();

    private (TransitionKind, TransitionDirection)? Paired(string payload)
    {
        if (natives.OoxmlFor(payload) is not { } native) return null;
        var element = System.Xml.Linq.XElement.Parse(native);
        var name = $"{element.GetPrefixOfNamespace(element.Name.Namespace)}:{element.Name.LocalName}";
        return Owners.SelectMany(family => family.Forms.Select(form => (family.Kind, form)))
            .Where(entry => entry.form.Element == name && entry.form.Attributes.All(attribute => (string?)element.Attribute(attribute.Name) == attribute.Value))
            .Select(entry => ((TransitionKind, TransitionDirection)?)(entry.Kind, entry.form.Direction))
            .FirstOrDefault();
    }

    private (TransitionKind, TransitionDirection)? ByType(string type, string subtype)
    {
        var candidates = Owners.Where(Standard).SelectMany(family => family.Forms.Select(form => (family.Kind, form, smil: Parse(form.Smil))))
            .Where(entry => entry.smil is { } smil && SameType(smil.Type, type))
            .ToList();
        var chosen = candidates.FirstOrDefault(entry => SameType(entry.smil!.Subtype, subtype));
        if (chosen.form is null) chosen = candidates.FirstOrDefault();
        return chosen.form is null ? null : (chosen.Kind, chosen.form.Direction);
    }

    private SmilTransition? Native(SlideTransition transition) => transition.CurrentNative switch
    {
        { Format: NativeTransition.Odf } native => Parse(native.Payload),
        { Format: NativeTransition.Ooxml } native when natives.SmilFor(native.Payload) is { } smil => Parse(smil),
        _ => null,
    };

    private const string FadeColorPart = "fadeColor=";

    private string Payload(SmilTransition smil) => string.Join(' ', new[]
    {
        smil.Type, smil.Subtype, smil.Reverse ? "reverse" : null,
        smil.PassesThroughColor ? FadeColorPart + (smil.FadeColor ?? SmilTransition.Black).ToLowerInvariant() : null,
    }.OfType<string>());

    private bool SameSmil(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private bool SamePair(string left, string right) =>
        Parse(left) is { } one && Parse(right) is { } other ? SameSmil(Payload(one), Payload(other)) : SameSmil(left, right);

    private SmilTransition? Parse(string payload) =>
        payload.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var type, var subtype, ..] parts
            ? new SmilTransition(type, subtype, parts.Contains("reverse"))
            {
                FadeColor = parts.FirstOrDefault(part => part.StartsWith(FadeColorPart, StringComparison.Ordinal))?[FadeColorPart.Length..],
            }
            : null;

    private bool SameType(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
