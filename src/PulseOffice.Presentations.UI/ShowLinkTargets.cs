using Avalonia;
using Avalonia.Controls;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

internal sealed class ShowLinkTargets(TopLevel owner, Presentation deck, Action<string, bool>? failed)
{
    public InteractiveAction? MapTarget(PulseOffice.Drawing.Assets.RasterImageObject image, Rect bounds, Point point)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return null;
        if (image.Map.At((point.X - bounds.X) / bounds.Width, (point.Y - bounds.Y) / bounds.Height) is not { Target.Length: > 0 } area) return null;

        if (!area.Target.StartsWith('#'))
            return new InteractiveAction { TargetId = image.Id, Kind = InteractionKind.Hyperlink, Reference = area.Target };

        var name = area.Target[1..];
        var slide = deck.Slides.FirstOrDefault(candidate => candidate.Id == name || candidate.Name == name);
        return slide is null ? null : new InteractiveAction { TargetId = image.Id, Kind = InteractionKind.GoToSlide, Reference = slide.Id };
    }

    public void Open(string? reference)
    {
        if (reference is { Length: > 0 } url && Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto")
            _ = LaunchAsync(url, uri);
        else failed?.Invoke(reference ?? string.Empty, false);
    }

    private async Task LaunchAsync(string address, Uri uri)
    {
        bool opened;
        try
        {
            opened = await owner.Launcher.LaunchUriAsync(uri).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            opened = false;
        }

        if (!opened) failed?.Invoke(address, true);
    }
}
