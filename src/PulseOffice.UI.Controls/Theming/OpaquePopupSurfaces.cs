using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace PulseOffice.UI.Controls.Theming;

public sealed class OpaquePopupSurfaces
{
    public const string OpaqueClass = "opaque";

    public void Attach()
    {
        Control.LoadedEvent.AddClassHandler<PopupRoot>((root, _) => Fit(root), RoutingStrategies.Direct);
        TopLevel.ActualTransparencyLevelProperty.Changed.AddClassHandler<PopupRoot>((root, _) => Fit(root));
    }

    public void Fit(TopLevel root)
    {
        ArgumentNullException.ThrowIfNull(root);
        var opaque = root.ActualTransparencyLevel == WindowTransparencyLevel.None;
        root.Classes.Set(OpaqueClass, opaque);
        if (!opaque) return;
        foreach (var card in root.GetVisualDescendants().OfType<Border>().Where(border => border.BoxShadow.Count > 0))
        {
            card.SetCurrentValue(Layoutable.MarginProperty, default(Thickness));
            card.SetCurrentValue(Border.CornerRadiusProperty, default(CornerRadius));
            card.SetCurrentValue(Border.BoxShadowProperty, default(BoxShadows));
        }
        foreach (var presenter in root.GetVisualDescendants().OfType<TemplatedControl>().Where(control => control is FlyoutPresenter or MenuFlyoutPresenter or ToolTip))
            presenter.SetCurrentValue(TemplatedControl.CornerRadiusProperty, default(CornerRadius));
    }
}
