using System.Globalization;
using Microsoft.Extensions.Logging;

namespace PulseOffice.Shell;

public interface IRunMarker
{
    bool PreviousRunCrashed { get; }

    void Begin();

    void End();
}

public sealed class FileRunMarker(string path, ILogger<FileRunMarker> logger) : IRunMarker
{
    private bool _begun;

    public bool PreviousRunCrashed { get; private set; }

    public void Begin()
    {
        if (_begun) return;
        _begun = true;
        PreviousRunCrashed = File.Exists(path);
        if (PreviousRunCrashed) logger.LogWarning("The previous run ended without a clean exit");
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, string.Create(CultureInfo.InvariantCulture, $"{Environment.ProcessId} {DateTimeOffset.UtcNow:O}"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not write the run marker");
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
