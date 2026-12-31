using System.Diagnostics;
using System.Text;

namespace PulseOffice.Scripting.CPython;

public sealed record PythonCommandResult(int ExitCode, string Output, string Errors)
{
    public bool Succeeded => ExitCode == 0;
}

public interface IPythonCommand
{
    Task<PythonCommandResult> RunAsync(string executable, IReadOnlyList<string> arguments, Action<string>? onLine = null, CancellationToken ct = default);
}

public sealed class PythonCommand : IPythonCommand
{
    private readonly IReadOnlyList<string> _unwanted = ["PYTHONHOME", "PYTHONPATH", "PYTHONSTARTUP", "VIRTUAL_ENV", "PIP_REQUIREMENT", "PIP_TARGET", "PIP_USER", "PIP_PREFIX"];

    public async Task<PythonCommandResult> RunAsync(string executable, IReadOnlyList<string> arguments, Action<string>? onLine = null, CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(executable);
        ct.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(executable, arguments)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var name in _unwanted) start.Environment.Remove(name);
        start.Environment["PYTHONIOENCODING"] = "utf-8";

        using var process = Process.Start(start) ?? throw new InvalidOperationException("The interpreter could not be started");
        process.StandardInput.Close();
        using var cancelled = ct.Register(() => Kill(process));
        var output = CollectAsync(process.StandardOutput, onLine);
        var errors = CollectAsync(process.StandardError, null);
        await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
        var result = new PythonCommandResult(process.ExitCode, await output.ConfigureAwait(false), await errors.ConfigureAwait(false));
        ct.ThrowIfCancellationRequested();
        return result;
    }

    private async Task<string> CollectAsync(StreamReader reader, Action<string>? onLine)
    {
        var text = new StringBuilder();
        while (await reader.ReadLineAsync().ConfigureAwait(false) is { } line)
        {
            text.Append(line).Append('\n');
            onLine?.Invoke(line);
        }
        return text.ToString();
    }

    private void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }
}
