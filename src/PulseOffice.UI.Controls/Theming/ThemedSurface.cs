using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace PulseOffice.UI.Controls.Theming;

public abstract class ThemedSurface : Control
{
    protected ThemedSurface()
    {
        foreach (var key in AccentKeys)
            this.GetResourceObservable(key).Subscribe(new Avalonia.Reactive.AnonymousObserver<object?>(_ => InvalidateVisual()));
    }

    private static readonly string[] AccentKeys =
        [PulseOffice.UI.Theming.AccentService.AccentKey, PulseOffice.UI.Theming.AccentService.AccentTextKey];

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ThemeVariantScope.ActualThemeVariantProperty) InvalidateVisual();
    }

    protected IBrush Themed(string key, IBrush fallback) =>
        this.FindResource(key) as IBrush ?? fallback;
}
