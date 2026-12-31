using Microsoft.Extensions.Logging;
using PulseOffice.Platform;

namespace PulseOffice.Scripting.CPython;

public sealed record PythonEnvironment(string Name, string Folder, PythonRuntimeDescriptor Runtime, bool IsManaged);

public enum PythonEnvironmentProblem
{
    None,
    NoPython,
    NotAnEnvironment,
    InvalidName,
    NameTaken,
    Failed,
}

public sealed record PythonEnvironmentResult(PythonEnvironment? Environment, PythonEnvironmentProblem Problem = PythonEnvironmentProblem.None, string? Detail = null);

public interface IPythonEnvironments
{
    IReadOnlyList<PythonEnvironment> Managed();

    PythonEnvironmentResult Inspect(string folder);

    Task<PythonEnvironmentResult> CreateAsync(string name, IPythonDownloadConsent consent, CancellationToken ct = default);

    bool Remove(PythonEnvironment environment);
}

public sealed class PythonEnvironments(
    string root,
    IPythonRuntimeLocator runtimes,
    IStandalonePythonStore standalone,
    IPythonDiscovery discovery,
    IPythonCommand command,
    IHostSystem host,
    ILogger<PythonEnvironments> logger) : IPythonEnvironments
{
    private const string Marker = "pyvenv.cfg";
    private const int LongestName = 60;

    public IReadOnlyList<PythonEnvironment> Managed() =>
        !Directory.Exists(root) ? [] :
        [
            .. Directory.EnumerateDirectories(root)
                .Order(StringComparer.CurrentCultureIgnoreCase)
                .Select(folder => Inspect(folder).Environment)
                .OfType<PythonEnvironment>(),
        ];

    public PythonEnvironmentResult Inspect(string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !File.Exists(Path.Combine(folder, Marker)))
            return new PythonEnvironmentResult(null, PythonEnvironmentProblem.NotAnEnvironment);

        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        var found = discovery.Inspect(Executable(full));
        return found.Runtime is { } runtime
            ? new PythonEnvironmentResult(new PythonEnvironment(Path.GetFileName(full), full, runtime with { VirtualEnvironmentPath = full }, IsManaged(full)))
            : new PythonEnvironmentResult(null, PythonEnvironmentProblem.NotAnEnvironment, found.RejectionReason);
    }

    public async Task<PythonEnvironmentResult> CreateAsync(string name, IPythonDownloadConsent consent, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(consent);
        var wanted = (name ?? string.Empty).Trim();
        if (!IsName(wanted)) return new PythonEnvironmentResult(null, PythonEnvironmentProblem.InvalidName);
        var folder = Path.Combine(root, wanted);
        if (Directory.Exists(folder)) return new PythonEnvironmentResult(null, PythonEnvironmentProblem.NameTaken);

        var runtime = runtimes.Base() ?? await standalone.InstallAsync(consent, ct).ConfigureAwait(false);
        if (runtime is null) return new PythonEnvironmentResult(null, PythonEnvironmentProblem.NoPython);

        Directory.CreateDirectory(root);
        try
        {
            var made = await command.RunAsync(runtime.ExecutablePath, ["-I", "-m", "venv", folder], ct: ct).ConfigureAwait(false);
            if (made.Succeeded && Inspect(folder) is { Environment: not null } created)
            {
                logger.LogInformation("Python environment created in {Folder} on {Runtime}", folder, runtime);
                return created;
            }

            logger.LogWarning("The Python environment could not be created: {Errors}", made.Errors + made.Output);
            Discard(folder);
            return new PythonEnvironmentResult(null, PythonEnvironmentProblem.Failed, LastLine(made.Errors) ?? LastLine(made.Output));
        }
        catch (OperationCanceledException)
        {
            Discard(folder);
            throw;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            logger.LogError(ex, "The Python environment could not be created");
            Discard(folder);
            return new PythonEnvironmentResult(null, PythonEnvironmentProblem.Failed, ex.Message);
        }
    }

    public bool Remove(PythonEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return IsManaged(environment.Folder) && Discard(environment.Folder);
    }

    private bool IsManaged(string folder) =>
        string.Equals(Path.GetDirectoryName(folder), Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)),
            host.PathComparison);

    private bool IsName(string name) =>
        name.Length is > 0 and <= LongestName && name[0] != '.' && name[^1] != '.' && name.All(letter => char.IsLetterOrDigit(letter) || letter is ' ' or '-' or '_' or '.');

    private string Executable(string folder) =>
        host.IsWindows ? Path.Combine(folder, "Scripts", "python.exe") : Path.Combine(folder, "bin", "python3");

    private bool Discard(string folder)
    {
        try
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "The Python environment in {Folder} could not be deleted", folder);
            return false;
        }
    }

    private string? LastLine(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).LastOrDefault();
}
