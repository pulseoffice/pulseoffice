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

    private IEnumerable<TransitionFamily> Owners => families.All
        .Where(family => family.Kind != TransitionKind.None)
        .Select((family, index) => (family, index))
        .OrderBy(entry => entry.family.Forms[0].Ooxml.StartsWith("p:", StringComparison.Ordinal) ? 0 : 1)
        .ThenBy(entry => entry.index)
        .Select(entry => entry.family);

    public SmilTransition ToSmil(SlideTransition transition) =>
        Native(transition) ?? Parse(Form(transition).Smil) ?? new SmilTransition("fade", "crossfade", false);

    public SlideTransition FromSmil(string type, string subtype, bool reverse, string? token = null)
    {
        var payload = Payload(new SmilTransition(type, subtype, reverse));
        var (kind, direction) = Tagged(token, payload) ?? Exact(payload) ?? ByType(type, subtype) ?? (TransitionKind.Fade, TransitionDirection.None);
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
        var ambiguous = family.Forms.Any(other => other.Direction != form.Direction && SameSmil(other.Smil, form.Smil));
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
        var form = named ?? family.Forms.FirstOrDefault(candidate => SameSmil(candidate.Smil, payload)) ?? family.Forms[0];
        return (family.Kind, form.Direction);
    }

    private (TransitionKind Kind, TransitionDirection Direction)? Exact(string payload) =>
        Owners.SelectMany(family => family.Forms.Select(form => (family.Kind, form)))
            .Where(entry => SameSmil(entry.form.Smil, payload))
            .Select(entry => ((TransitionKind, TransitionDirection)?)(entry.Kind, entry.form.Direction))
            .FirstOrDefault();

    private (TransitionKind, TransitionDirection)? ByType(string type, string subtype)
    {
        var candidates = Owners.SelectMany(family => family.Forms.Select(form => (family.Kind, form, smil: Parse(form.Smil))))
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

    private string Payload(SmilTransition smil) =>
        smil.Reverse ? $"{smil.Type} {smil.Subtype} reverse" : $"{smil.Type} {smil.Subtype}";

    private bool SameSmil(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private SmilTransition? Parse(string payload) =>
        payload.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [var type, var subtype, ..] parts
            ? new SmilTransition(type, subtype, parts.Length > 2 && parts[2] == "reverse")
            : null;

    private bool SameType(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}
