using Avalonia;
using Avalonia.Controls;

namespace PulseOffice.UI.Theming;

public interface IDensityService
{
    InterfaceDensity Density { get; }

    DesignTokens.Metrics Metrics { get; }

    void Apply(InterfaceDensity density);

    event EventHandler? DensityChanged;
}

public sealed class DensityService(Application application) : IDensityService, IDisposable
{
    private readonly Application _application = application ?? throw new ArgumentNullException(nameof(application));
    private MetricResources? _published;

    public InterfaceDensity Density { get; private set; } = InterfaceDensity.Compact;

    public DesignTokens.Metrics Metrics => DesignTokens.For(Density);

    public event EventHandler? DensityChanged;

    public void Apply(InterfaceDensity density)
    {
        if (density == Density && _published is not null) return;
        Density = density;

        var resources = new MetricResources(Metrics);
        var merged = _application.Resources.MergedDictionaries;
        var at = _published is null ? -1 : merged.IndexOf(_published);
        if (at < 0) merged.Add(resources);
        else merged[at] = resources;
        _published = resources;

        DensityChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        if (_published is null || !Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) return;
        _application.Resources.MergedDictionaries.Remove(_published);
        _published = null;
    }
}
