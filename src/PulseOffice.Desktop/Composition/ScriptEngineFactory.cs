using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PulseOffice.Platform;
using PulseOffice.Scripting;
using PulseOffice.Scripting.CPython;
using PulseOffice.Settings;
using PulseOffice.Shell;

namespace PulseOffice.Desktop.Composition;

public sealed class ScriptEngineFactory(IServiceProvider services)
{
    public IScriptEngine JavaScript() => new PulseOffice.Scripting.JavaScript.JavaScriptEngine();

    public IScriptEngine Python() =>
        services.GetRequiredService<ISettingsService>().Get<string>(ShellSettingKeys.PythonEngine) == "cpython" ? CPython() : IronPython();

    private static IScriptEngine IronPython() => new PulseOffice.Scripting.Python.IronPythonScriptEngine();

    public PulseOffice.UI.Controls.Settings.SettingField EnvironmentField(PulseOffice.UI.Controls.Settings.SettingEditorContext context) =>
        Python3.Field(context);

    private IScriptEngine CPython() => Python3.Engine();

    private CPythonGraph Python3 => _python ??= new CPythonGraph(services);

    private CPythonGraph? _python;
}

internal sealed class CPythonGraph
{
    private readonly IServiceProvider _services;
    private readonly ILoggerFactory _loggers;
    private readonly PythonDiscovery _discovery;
    private readonly StandalonePythonStore _store;
    private readonly PythonRuntimeLocator _locator;
    private readonly PythonEnvironments _environments;
    private readonly PythonCommand _command = new();

    public CPythonGraph(IServiceProvider services)
    {
        _services = services;
        _loggers = services.GetRequiredService<ILoggerFactory>();
        var host = services.GetRequiredService<IHostSystem>();
        var folder = services.GetRequiredService<IUserDataPaths>().ConfigurationDirectory;
        _discovery = new PythonDiscovery(host);
        _store = new StandalonePythonStore(
            Path.Combine(folder, "python-runtime"),
            services.GetRequiredService<HttpClient>(),
            new StandalonePythonCatalog(host),
            _discovery,
            _loggers.CreateLogger<StandalonePythonStore>(),
            host);
        _locator = new PythonRuntimeLocator(_store, _discovery, Chosen);
        _environments = new PythonEnvironments(
            Path.Combine(folder, "python-environments"), _locator, _store, _discovery, _command, host, _loggers.CreateLogger<PythonEnvironments>());
    }

    public IScriptEngine Engine() => new CPythonScriptEngine(
        new CPythonHost(_loggers.CreateLogger<CPythonHost>()), _locator, _store, Consent(), _loggers.CreateLogger<CPythonScriptEngine>());

    public PulseOffice.UI.Controls.Settings.SettingField Field(PulseOffice.UI.Controls.Settings.SettingEditorContext context)
    {
        var settings = _services.GetRequiredService<ISettingsService>();
        return new PulseOffice.Scripting.Editor.PythonEnvironmentField(context, new PulseOffice.Scripting.Editor.PythonEnvironmentServices(
            _environments,
            new PythonPackages(_command, new PythonPackageRequirement(), _loggers.CreateLogger<PythonPackages>()),
            new PythonPackageRequirement(),
            Consent(),
            _services.GetRequiredService<PulseOffice.UI.Controls.Services.IDialogService>(),
            _services.GetRequiredService<IFileDialogService>(),
            () => settings.Get<string>(ShellSettingKeys.PythonEngine) == "cpython"));
    }

    private PythonRuntimeDescriptor? Chosen()
    {
        if (_services.GetRequiredService<ISettingsService>().Get<string>(ShellSettingKeys.PythonEnvironment) is not { Length: > 0 } folder) return null;
        var found = _environments.Inspect(folder);
        if (found.Environment is null)
            _loggers.CreateLogger<PythonEnvironments>().LogWarning("The chosen Python environment in {Folder} cannot be used: {Reason}", folder, found.Detail ?? found.Problem.ToString());
        return found.Environment?.Runtime;
    }

    private PulseOffice.Scripting.Editor.PythonDownloadConsent Consent() => new(
        _services.GetRequiredService<PulseOffice.UI.Controls.Services.IDialogService>(),
        _services.GetRequiredService<PulseOffice.UI.Controls.Services.IStatusBarService>(),
        _services.GetRequiredService<PulseOffice.Localization.ITextCatalog>());
}
