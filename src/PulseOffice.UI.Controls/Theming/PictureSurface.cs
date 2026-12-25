using Avalonia.Controls;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Theming;

public abstract class PictureSurface : Control
{
    protected PictureSurface() => this.KeepsLeftToRight();
}

public abstract class ThemedPictureSurface : ThemedSurface
{
    protected ThemedPictureSurface() => this.KeepsLeftToRight();
}
