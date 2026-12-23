using D = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class OoxmlFormatScheme
{
    public D.FormatScheme Build() => Build([]);

    public D.FormatScheme Build(IReadOnlyList<D.EffectList?> effects) =>
        new(new D.FillStyleList(Placeholder(), Placeholder(), Placeholder()),
            new D.LineStyleList(
                new D.Outline(Placeholder()) { Width = 6350 },
                new D.Outline(Placeholder()) { Width = 12700 },
                new D.Outline(Placeholder()) { Width = 19050 }),
            new D.EffectStyleList(Enumerable.Range(0, 3).Select(index => new D.EffectStyle(effects.ElementAtOrDefault(index) ?? new D.EffectList()))),
            new D.BackgroundFillStyleList(Placeholder(), Placeholder(), Placeholder()))
        { Name = "Office" };

    private D.SolidFill Placeholder() => new(new D.SchemeColor { Val = D.SchemeColorValues.PhColor });
}
