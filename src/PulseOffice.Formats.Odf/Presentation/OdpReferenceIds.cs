using System.Xml;
using System.Xml.Linq;

namespace PulseOffice.Formats.Odf;

internal sealed class OdpReferenceIds
{
    private readonly XName _xmlId = OdfPackage.Namespaces.Xml + "id";
    private readonly XName _drawId = OdfPackage.Namespaces.Draw + "id";
    private readonly XName _original = XNamespace.Get("urn:pulseoffice:presentation-ids") + "original-id";
    private readonly HashSet<XName> _events = [OdfPackage.Namespaces.Smil + "begin", OdfPackage.Namespaces.Smil + "end"];

    public void Restore(params XDocument?[] documents)
    {
        var present = documents.OfType<XDocument>().ToArray();
        var carriers = present.SelectMany(document => document.Descendants()).Where(element => element.Attribute(_original) is not null).ToList();
        if (carriers.Count == 0) return;
        var original = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var element in carriers)
        {
            var id = (string?)element.Attribute(_xmlId) ?? (string?)element.Attribute(_drawId);
            if (id is not null) original.TryAdd(id, element.Attribute(_original)!.Value);
            element.Attribute(_original)!.Remove();
        }
        Rewrite(present, original);
    }

    public void Settle(params XDocument[] documents)
    {
        var declared = documents.SelectMany(document => document.Descendants())
            .SelectMany(element => new[] { element.Attribute(_xmlId), element.Attribute(_drawId) })
            .OfType<XAttribute>().Select(attribute => attribute.Value).ToHashSet(StringComparer.Ordinal);
        var taken = new HashSet<string>(declared, StringComparer.Ordinal);
        var safe = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var id in declared.Where(NeedsMapping).Order(StringComparer.Ordinal))
            safe[id] = Free(Safe(id), taken);
        if (safe.Count == 0) return;
        Rewrite(documents, safe);
        var before = safe.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);
        foreach (var document in documents)
        {
            var marked = false;
            foreach (var element in document.Descendants())
                if (((string?)element.Attribute(_xmlId) ?? (string?)element.Attribute(_drawId)) is { } id && before.TryGetValue(id, out var original))
                {
                    element.SetAttributeValue(_original, original);
                    marked = true;
                }
            if (marked && document.Root is { } root && root.Attribute(XNamespace.Xmlns + "pulseid") is null)
                root.Add(new XAttribute(XNamespace.Xmlns + "pulseid", _original.NamespaceName));
        }
    }

    private void Rewrite(IEnumerable<XDocument> documents, IReadOnlyDictionary<string, string> safe)
    {
        foreach (var attribute in documents.SelectMany(document => document.Descendants()).SelectMany(element => element.Attributes()).ToList())
        {
            if (attribute.IsNamespaceDeclaration || attribute.Name.LocalName == "name") continue;
            attribute.Value = _events.Contains(attribute.Name) ? Events(attribute.Value, safe) : Tokens(attribute.Value, safe);
        }
    }

    private bool NeedsMapping(string id) => id.Contains('.', StringComparison.Ordinal) || !IsName(id);

    private bool IsName(string id)
    {
        try { XmlConvert.VerifyNCName(id); return true; }
        catch (XmlException) { return false; }
    }

    private string Safe(string id)
    {
        var replaced = new string([.. id.Select(c => c == '.' || !XmlConvert.IsNCNameChar(c) ? '-' : c)]);
        return replaced.Length > 0 && XmlConvert.IsStartNCNameChar(replaced[0]) ? replaced : "id-" + replaced;
    }

    private string Free(string candidate, HashSet<string> taken)
    {
        var chosen = candidate;
        for (var number = 2; !taken.Add(chosen); number++) chosen = $"{candidate}-{number}";
        return chosen;
    }

    private string Tokens(string value, IReadOnlyDictionary<string, string> safe)
    {
        if (safe.TryGetValue(value, out var whole)) return whole;
        if (!value.Contains(' ', StringComparison.Ordinal)) return value;
        var tokens = value.Split(' ');
        return tokens.Any(safe.ContainsKey) ? string.Join(' ', tokens.Select(token => safe.TryGetValue(token, out var mapped) ? mapped : token)) : value;
    }

    private string Events(string value, IReadOnlyDictionary<string, string> safe) =>
        string.Join(';', value.Split(';').Select(part => Event(part, safe)));

    private string Event(string part, IReadOnlyDictionary<string, string> safe)
    {
        var trimmed = part.Trim();
        if (safe.TryGetValue(trimmed, out var whole)) return whole;
        for (var dot = trimmed.LastIndexOf('.'); dot > 0; dot = trimmed.LastIndexOf('.', dot - 1))
            if (safe.TryGetValue(trimmed[..dot], out var mapped)) return mapped + trimmed[dot..];
        return part;
    }
}
