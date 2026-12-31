using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;

namespace PulseOffice.Scripting.CPython;

public sealed record PythonPackage(string Name, string Version);

public enum PythonPackageProblem
{
    None,
    InvalidName,
    NotFound,
    Offline,
    NoSpace,
    Failed,
}

public sealed record PythonPackageResult(PythonPackageProblem Problem, string? Detail = null)
{
    public bool Succeeded => Problem == PythonPackageProblem.None;
}

public interface IPythonPackageRequirement
{
    bool IsValid(string requirement);
}

public sealed partial class PythonPackageRequirement : IPythonPackageRequirement
{
    public bool IsValid(string requirement) => !string.IsNullOrWhiteSpace(requirement) && Pattern().IsMatch(requirement.Trim());

    [GeneratedRegex(@"^[A-Za-z0-9]([A-Za-z0-9._-]*[A-Za-z0-9])?(\[[A-Za-z0-9._, -]+\])?(\s*(==|>=|<=|!=|~=|>|<)\s*[A-Za-z0-9.*+!_-]+(\s*,\s*(==|>=|<=|!=|~=|>|<)\s*[A-Za-z0-9.*+!_-]+)*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}

public interface IPythonPackages
{
    Task<IReadOnlyList<PythonPackage>> ListAsync(PythonEnvironment environment, CancellationToken ct = default);

    Task<PythonPackageResult> InstallAsync(PythonEnvironment environment, string requirement, Action<string>? onLine = null, CancellationToken ct = default);

    Task<PythonPackageResult> RemoveAsync(PythonEnvironment environment, string package, CancellationToken ct = default);
}

public sealed class PythonPackages(IPythonCommand command, IPythonPackageRequirement requirements, ILogger<PythonPackages> logger) : IPythonPackages
{
    private readonly IReadOnlyList<string> _pip = ["-I", "-m", "pip", "--no-input", "--disable-pip-version-check", "--no-color"];

    private readonly IReadOnlyList<(PythonPackageProblem Problem, string Text)> _signs =
    [
        (PythonPackageProblem.NoSpace, "No space left on device"),
        (PythonPackageProblem.NoSpace, "not enough space on the disk"),
        (PythonPackageProblem.Offline, "Failed to establish a new connection"),
        (PythonPackageProblem.Offline, "Failed to resolve"),
        (PythonPackageProblem.Offline, "NameResolutionError"),
        (PythonPackageProblem.Offline, "getaddrinfo failed"),
        (PythonPackageProblem.Offline, "Temporary failure in name resolution"),
        (PythonPackageProblem.Offline, "Network is unreachable"),
        (PythonPackageProblem.Offline, "Connection refused"),
        (PythonPackageProblem.Offline, "Read timed out"),
        (PythonPackageProblem.Offline, "ConnectTimeoutError"),
        (PythonPackageProblem.NotFound, "No matching distribution found"),
        (PythonPackageProblem.NotFound, "Could not find a version that satisfies"),
    ];

    public async Task<IReadOnlyList<PythonPackage>> ListAsync(PythonEnvironment environment, CancellationToken ct = default)
    {
        var listed = await RunAsync(environment, ["list", "--format=json"], null, ct).ConfigureAwait(false);
        if (listed is not { Succeeded: true }) return [];
        try
        {
            using var document = JsonDocument.Parse(listed.Output);
            return
            [
                .. document.RootElement.EnumerateArray()
                    .Select(package => new PythonPackage(package.GetProperty("name").GetString() ?? string.Empty, package.GetProperty("version").GetString() ?? string.Empty))
                    .Where(package => package.Name.Length > 0)
                    .OrderBy(package => package.Name, StringComparer.OrdinalIgnoreCase),
            ];
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            logger.LogWarning(ex, "Unreadable package list");
            return [];
        }
    }

    public Task<PythonPackageResult> InstallAsync(PythonEnvironment environment, string requirement, Action<string>? onLine = null, CancellationToken ct = default) =>
        ChangeAsync(environment, requirement, ["install", "--only-binary", ":all:", "--progress-bar", "off", "--retries", "1", "--timeout", "15"], onLine, ct);

    public Task<PythonPackageResult> RemoveAsync(PythonEnvironment environment, string package, CancellationToken ct = default) =>
        ChangeAsync(environment, package, ["uninstall", "--yes"], null, ct);

    private async Task<PythonPackageResult> ChangeAsync(
        PythonEnvironment environment, string requirement, IReadOnlyList<string> arguments, Action<string>? onLine, CancellationToken ct)
    {
        if (!requirements.IsValid(requirement)) return new PythonPackageResult(PythonPackageProblem.InvalidName);
        var result = await RunAsync(environment, [.. arguments, "--", requirement.Trim()], onLine, ct).ConfigureAwait(false);
        if (result is { Succeeded: true })
        {
            logger.LogInformation("Python package {Action}: {Package} in {Folder}", arguments[0], requirement.Trim(), environment.Folder);
            return new PythonPackageResult(PythonPackageProblem.None);
        }

        var text = result is null ? string.Empty : result.Errors + result.Output;
        logger.LogWarning("Python package {Action} failed for {Package}: {Text}", arguments[0], requirement.Trim(), text);
        var problem = _signs.Where(sign => text.Contains(sign.Text, StringComparison.OrdinalIgnoreCase)).Select(sign => sign.Problem).FirstOrDefault(PythonPackageProblem.Failed);
        return new PythonPackageResult(problem, Reason(text));
    }

    private async Task<PythonCommandResult?> RunAsync(PythonEnvironment environment, IReadOnlyList<string> arguments, Action<string>? onLine, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(environment);
        try
        {
            return await command.RunAsync(environment.Runtime.ExecutablePath, [.. _pip, .. arguments], onLine, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            logger.LogError(ex, "pip could not be started in {Folder}", environment.Folder);
            return new PythonCommandResult(-1, string.Empty, ex.Message);
        }
    }

    private string? Reason(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var line = lines.LastOrDefault(line => line.StartsWith("ERROR:", StringComparison.Ordinal)) ?? lines.LastOrDefault();
        return line?.StartsWith("ERROR:", StringComparison.Ordinal) == true ? line["ERROR:".Length..].Trim() : line;
    }
}
