using Avalonia.Controls.Primitives;
using PulseOffice.Drawing.Assets;
using PulseOffice.Localization;

namespace PulseOffice.UI.Controls.Formatting;

public interface IPictureCropSession
{
    bool Begin(IFormatTarget target);
}

public sealed class PictureCropSession(ITextCatalog texts, IFormatEditRounds rounds) : IPictureCropSession
{
    private PictureCropOverlay? _active;

    public bool Begin(IFormatTarget target)
    {
        if (target is not IPlacedOnScreenFormatTarget { Place: { } place } || target.Content is not RasterImageObject raster) return false;
        if (place.Bounds.Width < 4 || place.Bounds.Height < 4 || AdornerLayer.GetAdornerLayer(place.Host) is null) return false;
        _active?.Finish(false);

        var crop = new PictureCrop(raster.Crop);
        var full = crop.Full(place.Bounds);
        var overlay = new PictureCropOverlay(full, place.Bounds, texts["format.crop.onPicture"]);
        _active = overlay;
        overlay.Finished += (_, commit) =>
        {
            AdornerLayer.SetAdorner(place.Host, null);
            if (ReferenceEquals(_active, overlay)) _active = null;
            if (!commit) return;
            var chosen = crop.Keeping(full, overlay.Kept);
            if (chosen == crop) return;
            rounds.Close();
            target.ChangeContent("crop", content => content is RasterImageObject image ? image with { Crop = chosen.Values } : content);
            rounds.Close();
        };
        AdornerLayer.SetIsClipEnabled(overlay, false);
        AdornerLayer.SetAdorner(place.Host, overlay);
        return true;
    }
}

public interface IPictureTools
{
    void Crop();

    void Open(string section);
}

public sealed class PictureTools(IFormatSelection selection, IPictureCropSession crop, IFormatPanelOpener panel) : IPictureTools
{
    public void Crop()
    {
        if (selection.Current is { } target && !selection.ReadOnly && crop.Begin(target)) return;
        panel.Open("crop");
    }

    public void Open(string section) => panel.Open(section);
}
