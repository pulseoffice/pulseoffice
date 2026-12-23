using PulseOffice.Presentations;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public interface ISlideObjectCycle
{
    SlideElement? Next(Slide slide, string? selectedId, bool backwards);
}

public sealed class SlideObjectCycle : ISlideObjectCycle
{
    public SlideElement? Next(Slide slide, string? selectedId, bool backwards)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var order = slide.Elements
            .Where(element => !element.Hidden)
            .OrderBy(element => IsPlaceholder(element) ? 0 : 1)
            .ThenBy(element => element.ZOrder)
            .ToList();
        if (order.Count == 0) return null;
        var at = selectedId is null ? -1 : order.FindIndex(element => element.Id == selectedId);
        if (at < 0) return backwards ? order[^1] : order[0];
        var step = backwards ? order.Count - 1 : 1;
        return order[(at + step) % order.Count];
    }

    private static bool IsPlaceholder(SlideElement element) =>
        element is TextElement { Text.Role: not PlaceholderRole.Free };
}
