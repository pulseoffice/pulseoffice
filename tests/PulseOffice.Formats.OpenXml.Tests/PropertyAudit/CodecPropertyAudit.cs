using PulseOffice.Foundation.Diagnostics;

namespace PulseOffice.Formats.OpenXml.Tests.PropertyAudit;

public sealed record CodecAuditFinding(string Format, string Path, object? Expected, object? Actual);

public sealed record CodecAuditShare(int Index, int Count)
{
    public static CodecAuditShare Whole { get; } = new(0, 1);

    public bool Holds(int position) => position % Count == Index;
}

public sealed class CodecPropertyAudit<TModel>(
    ModelPropertyProbe probe,
    Func<object, TModel> place,
    Func<TModel, object?> recover,
    Func<string, object, object>? prepare = null)
{
    public IReadOnlyList<CodecAuditFinding> Silent(
        object baseline,
        string format,
        Func<TModel, FidelityReport> fidelity,
        Func<TModel, TModel> roundTrip,
        CodecAuditShare? share = null)
    {
        var known = Codes(fidelity(place(baseline)));
        return [.. probe.Variants(baseline).Where((_, position) => (share ?? CodecAuditShare.Whole).Holds(position)).ToList().AsParallel().AsOrdered().Select(Finding).OfType<CodecAuditFinding>()];

        CodecAuditFinding? Finding(PropertyVariant variant)
        {
            var instance = prepare?.Invoke(variant.Path, variant.Instance) ?? variant.Instance;
            var model = place(instance);
            var expected = probe.Read(instance, variant.Path);
            var back = recover(roundTrip(model));
            var actual = back is null ? null : probe.Read(back, variant.Path);
            return probe.Same(expected, actual) || !Codes(fidelity(model)).IsSubsetOf(known) ? null : new CodecAuditFinding(format, variant.Path, expected, actual);
        }
    }

    private HashSet<string> Codes(FidelityReport report) => [.. report.Losses.Select(loss => loss.Code)];
}
