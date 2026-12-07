using Avalonia;
using Microsoft.Extensions.DependencyInjection;

namespace PulseOffice.Desktop.Startup;

public interface IStartupLaunch
{
    bool Stepped { get; }

    IStartupProgress Begin(Application application);

    Task YieldAsync();

    void Contribute(IServiceCollection services);
}
