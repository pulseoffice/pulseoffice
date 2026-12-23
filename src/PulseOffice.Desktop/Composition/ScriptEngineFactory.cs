using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PulseOffice.Platform;
using PulseOffice.Scripting;
using PulseOffice.Settings;
using PulseOffice.Shell;

namespace PulseOffice.Desktop.Composition;

public sealed class ScriptEngineFactory(IServiceProvider services)
{
    public IScriptEngine JavaScript() => new PulseOffice.Scripting.JavaScript.JavaScriptEngine();

    public IScriptEngine Python() =>
        services.GetRequiredService<ISettingsService>().Get<string>(ShellSettingKeys.PythonEngine) == "cpython" ? CPython() : IronPython();

    private static IScriptEngine IronPython() => new PulseOffice.Scripting.Python.IronPythonScriptEngine();

    private IScriptEngine CPython()
    {
        var host = services.GetRequiredService<IHostSystem>();
        var loggers = services.GetRequiredService<ILoggerFactory>();
        var discovery = new PulseOffice.Scripting.CPython.PythonDiscovery(host);
        var store = new PulseOffice.Scripting.CPython.StandalonePythonStore(
            Path.Combine(services.GetRequiredService<IUserDataPaths>().ConfigurationDirectory, "python-runtime"),
            services.GetRequiredService<HttpClient>(),
            new PulseOffice.Scripting.CPython.StandalonePythonCatalog(host),
            discovery,
            loggers.CreateLogger<PulseOffice.Scripting.CPython.StandalonePythonStore>(),
            host);
        return new PulseOffice.Scripting.CPython.CPythonScriptEngine(
            new PulseOffice.Scripting.CPython.CPythonHost(loggers.CreateLogger<PulseOffice.Scripting.CPython.CPythonHost>()),
            new PulseOffice.Scripting.CPython.PythonRuntimeLocator(store, discovery),
            store,
            new PulseOffice.Scripting.Editor.PythonDownloadConsent(
                services.GetRequiredService<PulseOffice.UI.Controls.Services.IDialogService>(),
                services.GetRequiredService<PulseOffice.UI.Controls.Services.IStatusBarService>(),
                services.GetRequiredService<PulseOffice.Localization.ITextCatalog>()),
            loggers.CreateLogger<PulseOffice.Scripting.CPython.CPythonScriptEngine>());
    }
}
