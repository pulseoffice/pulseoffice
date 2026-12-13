using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.TextFormat;

namespace PulseOffice.Sheets.UI.CellFormat;

public sealed class CellFontSampleLayout(ICharacterSampleLayout inner) : ICharacterSampleLayout
{
    private const double Enlargement = 1.5;
    private const double Smallest = 18;
    private const double Largest = 60;

    public Avalonia.Media.FontFamily Family(string font) => inner.Family(font);

    public string Transform(string sample, TextCase textCase) => inner.Transform(sample, textCase);

    public IReadOnlyList<(string Text, bool Reduced)> Pieces(string text, bool smallCaps) => inner.Pieces(text, smallCaps);

    public double DisplaySize(double points) => Math.Clamp(inner.DisplaySize(points) * Enlargement, Smallest, Largest);

    public double BaselineShift(TextBaseline baseline, double displaySize) => inner.BaselineShift(baseline, displaySize);

    public double GlyphSize(TextBaseline baseline, double displaySize) => inner.GlyphSize(baseline, displaySize);

    public double ReducedSize(double glyphSize) => inner.ReducedSize(glyphSize);
}
