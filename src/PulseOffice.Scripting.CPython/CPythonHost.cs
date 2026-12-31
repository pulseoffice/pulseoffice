using Microsoft.Extensions.Logging;
using Python.Runtime;

namespace PulseOffice.Scripting.CPython;

public interface ICPythonHost
{
    PythonRuntimeDescriptor? Active { get; }

    bool Start(PythonRuntimeDescriptor runtime);
}

public sealed class CPythonHost(ILogger<CPythonHost> logger) : ICPythonHost
{
    private readonly Lock _gate = new();

    public PythonRuntimeDescriptor? Active { get; private set; }

    private const string EnterEnvironment = """
        import os, sys, site, sysconfig
        __before = list(sys.path)
        __scheme = 'venv' if 'venv' in sysconfig.get_scheme_names() else ('nt' if os.name == 'nt' else 'posix_prefix')
        __folders = [sysconfig.get_path(kind, __scheme, vars={'base': __folder, 'platbase': __folder}) for kind in ('purelib', 'platlib')]
        for __path in {os.path.realpath(path): path for path in __folders}.values():
            site.addsitedir(__path)
        sys.path[:] = [entry for entry in sys.path if entry not in __before] + [entry for entry in __before if 'site-packages' not in entry and 'dist-packages' not in entry]
        sys.prefix = sys.exec_prefix = __folder
        """;

    private void Enter(string environment)
    {
        using var scope = Py.CreateScope();
        scope.Set("__folder", environment);
        scope.Exec(EnterEnvironment);
        logger.LogInformation("CPython uses the environment in {Folder}", environment);
    }

    public bool Start(PythonRuntimeDescriptor runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);

        lock (_gate)
        {
            if (Active is { } active) return active.Home == runtime.Home && active.VirtualEnvironmentPath == runtime.VirtualEnvironmentPath;

            try
            {
                Runtime.PythonDLL = runtime.LibraryPath;
                PythonEngine.PythonHome = runtime.Home;
                PythonEngine.Initialize();
                if (runtime.VirtualEnvironmentPath is { } environment) Enter(environment);
                PythonEngine.BeginAllowThreads();
                Active = runtime;
                logger.LogInformation("CPython started: {Runtime}", runtime);
                return true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                logger.LogError(ex, "CPython could not start from {Library}", runtime.LibraryPath);
                return false;
            }
        }
    }
}
