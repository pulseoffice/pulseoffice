using System.Globalization;
using Microsoft.Extensions.Logging;

namespace PulseOffice.Shell;

public interface IRunMarker
{
    bool PreviousRunCrashed { get; }

    void Begin();

    void End();
}

public sealed class FileRunMarker(string path, ILogger<FileRunMarker> logger, string? machineSession = null) : IRunMarker
{
    private bool _begun;

    public bool PreviousRunCrashed { get; private set; }

    public void Begin()
    {
        if (_begun) return;
        _begun = true;
        var interrupted = File.Exists(path);
        PreviousRunCrashed = interrupted && !MachineRestartedSince();
        if (interrupted && !PreviousRunCrashed) logger.LogInformation("The previous run was cut short by a restart of the machine");
        if (PreviousRunCrashed) logger.LogWarning("The previous run ended without a clean exit");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, string.Create(CultureInfo.InvariantCulture, $"{Environment.ProcessId} {DateTimeOffset.UtcNow:O} {machineSession}").TrimEnd());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not write the run marker");
        }
    }

    private bool MachineRestartedSince()
    {
        try
        {
            return machineSession is not null && File.ReadAllText(path).Split(' ') is [_, _, var session] && session != machineSession;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not read the run marker");
            return false;
        }
    }

    public void End()
    {
        if (!_begun) return;
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not remove the run marker");
        }
    }
}
