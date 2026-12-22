using D = DocumentFormat.OpenXml.Drawing;

namespace PulseOffice.Formats.OpenXml;

internal sealed class OoxmlFormatScheme
{
    public D.FormatScheme Build() =>
        new(new D.FillStyleList(Placeholder(), Placeholder(), Placeholder()),
            new D.LineStyleList(
                new D.Outline(Placeholder()) { Width = 6350 },
                new D.Outline(Placeholder()) { Width = 12700 },
                new D.Outline(Placeholder()) { Width = 19050 }),
            new D.EffectStyleList(
                new D.EffectStyle(new D.EffectList()),
                new D.EffectStyle(new D.EffectList()),
                new D.EffectStyle(new D.EffectList())),
            new D.BackgroundFillStyleList(Placeholder(), Placeholder(), Placeholder()))
        { Name = "Office" };

    private D.SolidFill Placeholder() => new(new D.SchemeColor { Val = D.SchemeColorValues.PhColor });
}
