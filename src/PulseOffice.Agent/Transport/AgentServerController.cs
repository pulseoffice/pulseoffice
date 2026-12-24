using Microsoft.Extensions.Logging;
using PulseOffice.Agent.Security;

namespace PulseOffice.Agent.Transport;

public interface IAgentServerController
{
    Task Settled { get; }

    void Start();
}

public sealed class AgentServerController : IAgentServerController
{
    private readonly IAgentPreferences _preferences;
    private readonly Lazy<IAgentServer> _server;
    private readonly ILogger<AgentServerController> _logger;

    public AgentServerController(IAgentPreferences preferences, IAgentServer server, ILogger<AgentServerController> logger)
        : this(preferences, () => server, logger)
    {
    }

    public AgentServerController(IAgentPreferences preferences, Func<IAgentServer> server, ILogger<AgentServerController> logger)
    {
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        ArgumentNullException.ThrowIfNull(server);
        _server = new Lazy<IAgentServer>(server);
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Lock _state = new();
    private bool _started;
    private int _port;
    private Task _settled = Task.CompletedTask;

    public Task Settled
    {
        get
        {
            lock (_state) return _settled;
        }
    }

    public void Start()
    {
        lock (_state)
        {
            if (_started) return;
            _started = true;
        }

        _preferences.Changed += (_, _) => Apply();
        Apply();
    }

    private void Apply()
    {
        var applying = ApplyAsync();
        lock (_state) _settled = applying;
    }

    private async Task ApplyAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (!_preferences.Enabled)
            {
                if (!_server.IsValueCreated || !_server.Value.IsRunning) return;
                var server = _server.Value;
                _logger.LogInformation("Agent access switched off");
                await server.StopAsync().ConfigureAwait(false);
                return;
            }

            var running = _server.Value;
            if (running.IsRunning && _port == _preferences.Port) return;
            await running.StopAsync().ConfigureAwait(false);
            _port = _preferences.Port;
            running.Start(_port);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "The agent preferences could not be applied");
        }
        finally
        {
            _gate.Release();
        }
    }
}
