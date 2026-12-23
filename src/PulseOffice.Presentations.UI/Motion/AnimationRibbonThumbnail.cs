using Avalonia;
using Avalonia.Controls;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Icons;

namespace PulseOffice.Presentations.UI.Motion;

public sealed record AnimationRibbonThumbnail(AnimationPresetChoice Choice) : RibbonThumbnail;

public sealed class AnimationRibbonThumbnailPainter(IAnimationMotions preview, PulseOffice.Presentations.UI.Rendering.IRevealClipGeometry clips, IAnimationLooks looks, IIconCatalog icons) : IRibbonThumbnailPainter
{
    public bool Accepts(RibbonThumbnail thumbnail) => thumbnail is AnimationRibbonThumbnail;

    public Control Paint(RibbonThumbnail thumbnail, double width, double height) =>
        new AnimationPresetThumbnail(((AnimationRibbonThumbnail)thumbnail).Choice, preview, clips, looks, icons, new Size(width, height));
}
