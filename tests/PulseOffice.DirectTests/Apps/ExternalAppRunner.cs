using System.Text.RegularExpressions;
using PulseOffice.DirectTests.Displays;
using PulseOffice.DirectTests.Documents;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests.Apps;

public sealed record ExternalApp(string App, int DisplayNumber, string FlatpakId, IReadOnlyList<string> Prefix, IReadOnlyList<string> Suffix, TimeSpan Patience);

public sealed partial class ExternalAppRunner(
    ExternalApp definition,
    DirectTestSettings settings,
    IProcessRunner processes,
    IVirtualDisplayFactory displays,
    IScreenAnalysis screens) : IAppRunner
{
    public string App => definition.App;

    public int DisplayNumber => definition.DisplayNumber;

    public bool Decides => false;

    public async Task RunAsync(DocumentManifest manifest, string document, string shots, AppRun run, CancellationToken ct)
    {
        await AttemptAsync(document, shots, run, ct).ConfigureAwait(false);
        if (run.Opened || !run.Checks.Any(check => check.Actual.StartsWith("app exited", StringComparison.Ordinal))) return;
        run.Notes.Add("the app exited without showing a window; started a second time: " +
            string.Join("; ", run.Checks.Where(check => check.Status == CheckStatus.Fail).Select(check => $"{check.Name}: {check.Actual}")));
        run.Checks.Clear();
        run.Screenshots.Clear();
        await AttemptAsync(document, shots, run, ct).ConfigureAwait(false);
    }

    private async Task AttemptAsync(string document, string shots, AppRun run, CancellationToken ct)
    {
        var profile = Path.Combine(settings.RunFolder, "profiles", definition.App);
        Directory.CreateDirectory(profile);
        await using var display = await displays.StartAsync(DisplayNumber, ct).ConfigureAwait(false);
        List<string> arguments =
        [
            "run", "--no-documents-portal", "--nosocket=wayland", "--socket=x11", $"--filesystem={settings.RunFolder}", $"--filesystem={Path.GetDirectoryName(document)}:ro",
            .. definition.Prefix.Select(argument => argument.Replace("{profile}", profile, StringComparison.Ordinal)),
            definition.FlatpakId,
            .. definition.Suffix.Select(argument => argument.Replace("{profile}", profile, StringComparison.Ordinal)),
            document,
        ];
        var app = processes.Start("flatpak", arguments, new Dictionary<string, string?>
        {
            ["DISPLAY"] = display.Name,
            ["WAYLAND_DISPLAY"] = null,
            ["XDG_SESSION_TYPE"] = null,
        }, Path.Combine(shots, "app-output.log"));
        try
        {
            var stem = Path.GetFileNameWithoutExtension(document);
            var started = DateTime.UtcNow;
            var deadline = started + definition.Patience;
            var names = new List<string>();
            var found = false;
            while (DateTime.UtcNow < deadline && !(app.HasExited && DateTime.UtcNow - started > TimeSpan.FromSeconds(15)))
            {
                names = await NamesAsync(display, ct).ConfigureAwait(false);
                if (names.Any(name => name.Contains(stem, StringComparison.OrdinalIgnoreCase))) { found = true; break; }
                await Task.Delay(1000, ct).ConfigureAwait(false);
            }
            await Task.Delay(TimeSpan.FromSeconds(found ? 6 : 1), ct).ConfigureAwait(false);
            names = await NamesAsync(display, ct).ConfigureAwait(false);
            foreach (var window in await display.WindowsAsync(null, ct).ConfigureAwait(false))
                await display.PlaceAsync(window, ct).ConfigureAwait(false);
            await Task.Delay(1500, ct).ConfigureAwait(false);
            var shot = Path.Combine(shots, "01-opened.png");
            var captured = await display.ScreenshotAsync(shot, ct).ConfigureAwait(false);
            if (captured) run.Screenshots.Add(shot);
            var verdict = captured ? await screens.AnalyseAsync(shot, null, ct).ConfigureAwait(false) : null;
            var alarming = names.Where(name => Alarm().IsMatch(name)).ToList();
            run.Notes.Add("windows: " + (names.Count == 0 ? "none" : string.Join(" | ", names.Distinct())));
            run.Check("window with the document", found, stem, found ? "shown" : app.HasExited ? $"app exited with code {app.ExitCode}" : "not shown within " + definition.Patience.TotalSeconds + " s");
            run.Check("no error dialog", alarming.Count == 0, "none", alarming.Count == 0 ? "none" : string.Join(" | ", alarming));
            run.Check("screen not blank", verdict is { Blank: false }, "content", verdict is null ? "no capture" : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"grey deviation {verdict.Deviation:0.0000}, {verdict.Colours} colours"));
            run.Opened = found && alarming.Count == 0 && verdict is { Blank: false };
        }
        finally
        {
            processes.Stop(app);
            app.Dispose();
        }
    }

    private static async Task<List<string>> NamesAsync(IVirtualDisplay display, CancellationToken ct)
    {
        var names = new List<string>();
        foreach (var window in await display.WindowsAsync(null, ct).ConfigureAwait(false))
            if (await display.WindowNameAsync(window, ct).ConfigureAwait(false) is { Length: > 0 } name) names.Add(name);
        return names;
    }

    [GeneratedRegex("error|warning|repair|corrupt|cannot|could not|failed|recovery|general input/output", RegexOptions.IgnoreCase)]
    private static partial Regex Alarm();
}
