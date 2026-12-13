using Avalonia;
using Avalonia.Media;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Text;

public interface ILabelWidth
{
    double Of(string label, double size, FontWeight weight = FontWeight.Normal);

    double WidestWord(string label, double size);
}

public sealed class LabelWidth(IInterfaceFont font) : ILabelWidth
{
    private const double AverageAdvance = 0.55;

    public double Of(string label, double size, FontWeight weight = FontWeight.Normal) => Application.Current is null ? (label ?? string.Empty).Length * size * AverageAdvance : new FormattedText(
        label ?? string.Empty, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
        new Typeface(font.Family, FontStyle.Normal, weight), size, null).WidthIncludingTrailingWhitespace;

    public double WidestWord(string label, double size) =>
        (label ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => Of(word, size)).DefaultIfEmpty(0).Max();
}
