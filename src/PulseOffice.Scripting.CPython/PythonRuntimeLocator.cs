namespace PulseOffice.Scripting.CPython;

public sealed class PythonRuntimeLocator(IStandalonePythonStore standalone, IPythonDiscovery discovery, Func<PythonRuntimeDescriptor?>? chosen = null) : IPythonRuntimeLocator
{
    public PythonRuntimeDescriptor? Locate() => chosen?.Invoke() is { MatchesCurrentProcess: true } environment ? environment : Base();

    public PythonRuntimeDescriptor? Base() =>
        standalone.Installed() is { MatchesCurrentProcess: true } installed ? installed : discovery.FindBest();
}
