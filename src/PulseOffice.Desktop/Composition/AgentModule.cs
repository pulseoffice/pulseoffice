using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Settings;
using PulseOffice.UI.Controls.Settings;

namespace PulseOffice.Desktop.Composition;

public sealed class AgentModule(IServiceProvider shell, IUserDataPaths paths, ISettingsService settings) : IDisposable, IAsyncDisposable
{
    private ServiceProvider? _services;
    private bool _started;

    public IServiceProvider Services => _services ??= Compose();

    public bool IsComposed => _services is not null;

    public void Start()
    {
        if (_started) return;
        _started = true;
        settings.Changed += StartWhenEnabled;
        StartWhenEnabled(this, null);
    }

    public void Dispose()
    {
        settings.Changed -= StartWhenEnabled;
        _services?.Dispose();
    }

    public ValueTask DisposeAsync()
    {
        settings.Changed -= StartWhenEnabled;
        return _services?.DisposeAsync() ?? ValueTask.CompletedTask;
    }

    private void StartWhenEnabled(object? sender, SettingChangedEventArgs? change)
    {
        if (change is not null && change.Key != AgentSettingKeys.Enabled || !settings.Get<bool>(AgentSettingKeys.Enabled)) return;
        settings.Changed -= StartWhenEnabled;
        StartServices();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void StartServices() => new AgentGraph().Start(Services);

    [MethodImpl(MethodImplOptions.NoInlining)]
    private ServiceProvider Compose() => new AgentGraph().Compose(shell, paths);
}

public sealed class DeferredAgentSettingEditor(AgentModule agent) : ISettingEditor
{
    public bool Handles(SettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Key == AgentSettingKeys.Connection;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public SettingField Create(SettingEditorContext context) => new AgentGraph().ConnectionField(agent.Services, context);
}
