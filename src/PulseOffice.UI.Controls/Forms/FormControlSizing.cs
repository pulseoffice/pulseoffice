using PulseOffice.UI.Theming;
using System.Globalization;
using Avalonia.Media;
using PulseOffice.Document.Forms;
using PulseOffice.Foundation.Units;

namespace PulseOffice.UI.Controls.Forms;

public interface IFormControlSizing
{
    DocumentSize InitialSize(FormControlDescriptor descriptor, FormControlProperties properties);
}

public sealed class FormControlSizing : IFormControlSizing
{
    private const double CaptionFontPixels = 12;
    private const double PointsPerPixel = 0.75;
    private const double LabelPadding = 8;
    private const double ChoicePadding = 28;

    public DocumentSize InitialSize(FormControlDescriptor descriptor, FormControlProperties properties)
    {
        ArgumentNullException.ThrowIfNull(descriptor);
        ArgumentNullException.ThrowIfNull(properties);

        var padding = descriptor.Kind switch
        {
            FormControlKind.Label => LabelPadding,
            FormControlKind.CheckBox or FormControlKind.OptionButton => ChoicePadding,
            _ => -1,
        };
        var caption = properties.Label ?? properties.Name;
        if (padding < 0 || string.IsNullOrEmpty(caption)) return descriptor.DefaultSize;

        var measured = new FormattedText(caption, CultureInfo.CurrentCulture, ReadingDirection.Of(caption), Typeface.Default, CaptionFontPixels, null);
        var width = Twip.FromPoints(Math.Ceiling(measured.WidthIncludingTrailingWhitespace + padding) * PointsPerPixel);
        return width.Value > descriptor.DefaultSize.Width.Value ? descriptor.DefaultSize with { Width = width } : descriptor.DefaultSize;
    }
}
