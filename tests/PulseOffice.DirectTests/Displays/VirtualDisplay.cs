using System.Diagnostics;
using System.Globalization;

namespace PulseOffice.DirectTests.Displays;

public interface IVirtualDisplay : IAsyncDisposable
{
    string Name { get; }

    Task<IReadOnlyList<string>> WindowsAsync(int? pid, CancellationToken ct);

    Task<string?> WindowNameAsync(string window, CancellationToken ct);

    Task PlaceAsync(string window, CancellationToken ct);

    Task KeysAsync(string? window, CancellationToken ct, params string[] keys);

    Task ClickAsync(int x, int y, CancellationToken ct);

    Task<bool> ScreenshotAsync(string path, CancellationToken ct);
}

public interface IVirtualDisplayFactory
{
    Task<IVirtualDisplay> StartAsync(int number, CancellationToken ct);
}

public sealed class XvfbDisplayFactory(IProcessRunner runner, DirectTestSettings settings) : IVirtualDisplayFactory
{
    public async Task<IVirtualDisplay> StartAsync(int number, CancellationToken ct)
    {
        var name = ":" + number.ToString(CultureInfo.InvariantCulture);
        var socket = $"/tmp/.X11-unix/X{number}";
        Directory.CreateDirectory(settings.RunFolder);
        var log = Path.Combine(settings.RunFolder, $"xvfb-{number}.log");
        var xvfb = runner.Start("Xvfb", [name, "-screen", "0", settings.ScreenSize + "x24", "-nolisten", "tcp"], null, log);
        for (var attempt = 0; attempt < 50 && !File.Exists(socket); attempt++) await Task.Delay(100, ct).ConfigureAwait(false);
        if (xvfb.HasExited) throw new InvalidOperationException($"Xvfb {name} did not start (is the display in use?); see {log}");
        return new XvfbDisplay(name, xvfb, runner, settings);
    }
}

public sealed class XvfbDisplay(string name, Process xvfb, IProcessRunner runner, DirectTestSettings settings) : IVirtualDisplay
{
    private readonly TimeSpan _commandLimit = TimeSpan.FromSeconds(20);

    public string Name => name;

    public async Task<IReadOnlyList<string>> WindowsAsync(int? pid, CancellationToken ct)
    {
        string[] arguments = pid is { } id
            ? ["search", "--onlyvisible", "--pid", id.ToString(CultureInfo.InvariantCulture)]
            : ["search", "--onlyvisible", "--name", "."];
        var result = await XdotoolAsync(arguments, ct).ConfigureAwait(false);
        return result.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    public async Task<string?> WindowNameAsync(string window, CancellationToken ct)
    {
        var result = await XdotoolAsync(["getwindowname", window], ct).ConfigureAwait(false);
        return result.ExitCode == 0 ? result.Output.Trim() : null;
    }

    public async Task PlaceAsync(string window, CancellationToken ct)
    {
        var size = settings.ScreenSize.Split('x');
        await XdotoolAsync(["windowmove", window, "0", "0"], ct).ConfigureAwait(false);
        await XdotoolAsync(["windowsize", window, size[0], size[1]], ct).ConfigureAwait(false);
    }

    public async Task KeysAsync(string? window, CancellationToken ct, params string[] keys)
    {
        if (window is not null) await XdotoolAsync(["windowfocus", "--sync", window], ct).ConfigureAwait(false);
        await XdotoolAsync(["key", "--delay", "80", .. keys], ct).ConfigureAwait(false);
    }

    public async Task ClickAsync(int x, int y, CancellationToken ct)
    {
        await XdotoolAsync(["mousemove", x.ToString(CultureInfo.InvariantCulture), y.ToString(CultureInfo.InvariantCulture), "click", "1"], ct).ConfigureAwait(false);
    }

    public async Task<bool> ScreenshotAsync(string path, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var result = await runner.RunAsync("import", ["-display", name, "-window", "root", path], null, _commandLimit, ct).ConfigureAwait(false);
        return result.ExitCode == 0 && File.Exists(path);
    }

    public ValueTask DisposeAsync()
    {
        runner.Stop(xvfb);
        xvfb.Dispose();
        return ValueTask.CompletedTask;
    }

    private Task<CommandResult> XdotoolAsync(string[] arguments, CancellationToken ct) =>
        runner.RunAsync("xdotool", arguments, new Dictionary<string, string?> { ["DISPLAY"] = name }, _commandLimit, ct);
}
