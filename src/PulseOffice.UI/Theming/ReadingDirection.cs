using Avalonia.Media;
using PulseOffice.Foundation.Languages;

namespace PulseOffice.UI.Theming;

public static class ReadingDirection
{
    public static FlowDirection Of(string? text) =>
        FirstStrongLetter.IsRightToLeft(text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}
