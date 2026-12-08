using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace PulseOffice.Diagnostics;

public interface ILogDetail
{
    LogEventLevel Level { get; }

    void Apply(string? code);
}

public sealed class SwitchedLogDetail(LoggingLevelSwitch levelSwitch, LogEventLevel mostDetailedFloor) : ILogDetail
{
    public LogEventLevel Level => levelSwitch.MinimumLevel;

    public void Apply(string? code)
    {
        var chosen = LevelOf(code);
        var effective = chosen < mostDetailedFloor ? chosen : mostDetailedFloor;
        if (effective == levelSwitch.MinimumLevel) return;
        levelSwitch.MinimumLevel = effective;
        Log.Write(effective > LogEventLevel.Information ? effective : LogEventLevel.Information, "Log level set to {Level} (setting {Code})", effective, code ?? "default");
    }

    private static LogEventLevel LevelOf(string? code) => code switch
    {
        "error" => LogEventLevel.Error,
        "warning" => LogEventLevel.Warning,
        "debug" => LogEventLevel.Debug,
        _ => LogEventLevel.Information,
    };
}
