using System.Globalization;
using Avalonia.Threading;
using PulseOffice.Localization;

namespace PulseOffice.Desktop.Composition;

public sealed class DispatcherRootCulture : IInterfaceThreadCulture
{
    public void Apply(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        using (ExecutionContext.SuppressFlow())
            Dispatcher.UIThread.Post(() => CultureInfo.CurrentCulture = culture, DispatcherPriority.Send);
    }
}
