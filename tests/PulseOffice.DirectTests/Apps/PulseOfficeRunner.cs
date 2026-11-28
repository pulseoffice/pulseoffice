using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Nodes;
using PulseOffice.DirectTests.Displays;
using PulseOffice.DirectTests.Documents;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests.Apps;

public sealed class PulseOfficeRunner(
    DirectTestSettings settings,
    IProcessRunner processes,
    IVirtualDisplayFactory displays,
    IScreenAnalysis screens,
    IAgentConnector connector,
    IEnumerable<IContentVerifier> verifiers) : IAppRunner
{
    private const string DocumentArea = "1560x620+20+340";

    public string App => "pulseoffice";

    public int DisplayNumber => 101;

    public bool Decides => true;

    public async Task RunAsync(DocumentManifest manifest, string document, string shots, AppRun run, CancellationToken ct)
    {
        if (!File.Exists(settings.PulseOfficeExecutable))
        {
            run.Check("app built", false, settings.PulseOfficeExecutable, "missing: build src/PulseOffice.Desktop first");
            return;
        }
        var verifier = verifiers.FirstOrDefault(candidate => candidate.Handles(manifest.Format));
        if (verifier is null)
        {
            run.Check("format handled", false, manifest.Format, "no module opens this format");
            return;
        }

        var profile = Path.Combine(settings.RunFolder, "profiles", "pulseoffice", manifest.Id.Replace("/", "__", StringComparison.Ordinal));
        Directory.CreateDirectory(profile);
        var port = FreePort();
        Directory.CreateDirectory(Path.Combine(profile, "config"));
        await File.WriteAllTextAsync(Path.Combine(profile, "config", "settings.json"), new JsonObject
        {
            ["agent.enabled"] = true,
            ["agent.level"] = "edit",
            ["agent.port"] = port,
            ["general.language"] = "en",
            ["appearance.theme"] = "light",
            ["updates.automatic"] = false,
        }.ToJsonString(), ct).ConfigureAwait(false);
        run.Notes.Add($"profile {profile}");

        await using var display = await displays.StartAsync(DisplayNumber, ct).ConfigureAwait(false);
        var app = processes.Start("dbus-run-session", ["--config-file=" + Path.Combine(AppContext.BaseDirectory, "session-bus.conf"), "--", settings.PulseOfficeExecutable, document], new Dictionary<string, string?>
        {
            ["DISPLAY"] = display.Name,
            ["WAYLAND_DISPLAY"] = null,
            ["XDG_SESSION_TYPE"] = null,
            ["PULSEOFFICE_DATA_HOME"] = profile,
            ["XDG_CURRENT_DESKTOP"] = "X-DirectTests",
        }, Path.Combine(shots, "app-output.log"));
        try
        {
            await DriveAsync(manifest, document, shots, run, verifier, display, app, profile, port, ct).ConfigureAwait(false);
        }
        finally
        {
            processes.Stop(app);
            app.Dispose();
            CopyLog(profile, shots, run);
        }
    }

    private async Task DriveAsync(DocumentManifest manifest, string document, string shots, AppRun run, IContentVerifier verifier,
        IVirtualDisplay display, Process app, string profile, int port, CancellationToken ct)
    {
        await using var connection = await connector.ConnectAsync(new Uri($"http://127.0.0.1:{port}/mcp"),
            Path.Combine(profile, "config", "agent", "access-code"), TimeSpan.FromSeconds(90), ct).ConfigureAwait(false);
        if (connection is null)
        {
            run.Check("app started with its agent server", false, "agent answering within 90 s", app.HasExited ? $"app exited with code {app.ExitCode}" : "no answer");
            return;
        }
        var agent = new AgentReader(connection, ct);
        var opened = await WaitForDocumentAsync(agent, verifier.Module, document, ct).ConfigureAwait(false);
        run.Check("document opened in the right module", opened.Opened, $"{verifier.Module}: {Path.GetFileName(document)}", opened.Description);
        if (!opened.Opened)
        {
            await display.ScreenshotAsync(Path.Combine(shots, "00-not-opened.png"), ct).ConfigureAwait(false);
            run.Screenshots.Add(Path.Combine(shots, "00-not-opened.png"));
            return;
        }
        run.Opened = true;

        var windows = await display.WindowsAsync(null, ct).ConfigureAwait(false);
        var window = windows.LastOrDefault();
        if (window is not null) await display.PlaceAsync(window, ct).ConfigureAwait(false);
        run.Check("one window on the display (no stray dialog windows)", windows.Count == 1, 1, windows.Count);
        await Task.Delay(TimeSpan.FromSeconds(3), ct).ConfigureAwait(false);
        await ShotAsync(display, Path.Combine(shots, "01-opened.png"), "opened view", run, ct).ConfigureAwait(false);

        try
        {
            await verifier.VerifyAsync(agent, manifest.Expect, run).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is AgentToolException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            run.Check("content readable through the agent", false, "every reader answers", exception.Message);
        }

        await NavigateAsync(verifier.Module, agent, display, window, shots, run, ct).ConfigureAwait(false);
        var exited = app.HasExited;
        run.Check("app still running after the checks", !exited, "running", exited ? $"exited with code {app.ExitCode}" : "running");
        var errors = LogErrors(profile);
        run.Check("no errors in the app log", errors.Count == 0, "no [ERR] or [FTL] lines", errors.Count == 0 ? "none" : string.Join(" | ", errors.Take(5)));
    }

    private async Task NavigateAsync(string module, AgentReader agent, IVirtualDisplay display, string? window, string shots, AppRun run, CancellationToken ct)
    {
        var cap = settings.ScreenshotCap;
        switch (module)
        {
            case "ledger":
            {
                var properties = await agent.JsonAsync("ledger_doc_properties").ConfigureAwait(false);
                var sheets = properties.GetProperty("SheetNames").EnumerateArray().Select(name => name.GetString()!).Take(cap).ToList();
                for (var index = 0; index < sheets.Count; index++)
                {
                    await agent.TextAsync("ledger_doc_Activate", new JsonObject { ["name"] = sheets[index] }).ConfigureAwait(false);
                    await display.KeysAsync(window, ct, "ctrl+Home").ConfigureAwait(false);
                    await Task.Delay(800, ct).ConfigureAwait(false);
                    await ShotAsync(display, Path.Combine(shots, $"sheet-{index + 1:00}.png"), $"sheet \"{sheets[index]}\"", run, ct).ConfigureAwait(false);
                }
                break;
            }
            case "deck":
            {
                var count = (await agent.JsonAsync("deck_deck_properties").ConfigureAwait(false)).GetProperty("SlideCount").GetInt32();
                await agent.TextAsync("deck_deck_GoTo", new JsonObject { ["slide"] = 1 }).ConfigureAwait(false);
                var keyboardMoved = true;
                for (var slide = 1; slide <= Math.Min(count, cap); slide++)
                {
                    if (slide > 1)
                    {
                        await display.KeysAsync(window, ct, "Next").ConfigureAwait(false);
                        await Task.Delay(600, ct).ConfigureAwait(false);
                        var current = (await agent.JsonAsync("deck_deck_properties").ConfigureAwait(false)).GetProperty("CurrentSlide").GetInt32();
                        if (current != slide)
                        {
                            keyboardMoved = false;
                            await agent.TextAsync("deck_deck_GoTo", new JsonObject { ["slide"] = slide }).ConfigureAwait(false);
                            await Task.Delay(600, ct).ConfigureAwait(false);
                        }
                    }
                    await ShotAsync(display, Path.Combine(shots, $"slide-{slide:00}.png"), $"slide {slide}", run, ct).ConfigureAwait(false);
                }
                if (!keyboardMoved) run.Notes.Add("Page Down did not move to the next slide from the focused view; slides were reached with deck_deck_GoTo");
                break;
            }
            default:
            {
                var pages = await agent.PageCountAsync(module).ConfigureAwait(false) ?? 1;
                await display.KeysAsync(window, ct, "ctrl+Home").ConfigureAwait(false);
                for (var page = 1; page <= Math.Min(pages, cap); page++)
                {
                    if (page > 1) await display.KeysAsync(window, ct, "Next").ConfigureAwait(false);
                    await Task.Delay(600, ct).ConfigureAwait(false);
                    await ShotAsync(display, Path.Combine(shots, $"page-{page:00}.png"), $"page view {page}", run, ct).ConfigureAwait(false);
                }
                break;
            }
        }
    }

    private async Task ShotAsync(IVirtualDisplay display, string path, string what, AppRun run, CancellationToken ct)
    {
        if (!await display.ScreenshotAsync(path, ct).ConfigureAwait(false))
        {
            run.Check($"screenshot of {what}", false, "captured", "capture failed");
            return;
        }
        run.Screenshots.Add(path);
        var verdict = await screens.AnalyseAsync(path, DocumentArea, ct).ConfigureAwait(false);
        if (verdict is null) run.Unverifiable($"{what} not blank", "varied pixels", "image analysis failed");
        else run.Check($"{what} not blank", !verdict.Blank, "document area with content", string.Create(System.Globalization.CultureInfo.InvariantCulture, $"grey deviation {verdict.Deviation:0.0000}, {verdict.Colours} colours ({Path.GetFileName(path)})"));
    }

    private static async Task<(bool Opened, string Description)> WaitForDocumentAsync(AgentReader agent, string module, string document, CancellationToken ct)
    {
        var description = "no document open (welcome page)";
        for (var attempt = 0; attempt < 120; attempt++)
        {
            var list = await agent.JsonAsync("list_documents").ConfigureAwait(false);
            var open = list.EnumerateArray().ToList();
            var match = open.FirstOrDefault(item => item.TryGetProperty("path", out var path) && path.GetString() == document);
            if (match.ValueKind == JsonValueKind.Object)
            {
                var actual = match.GetProperty("module").GetString();
                return (actual == module, $"{actual}: {match.GetProperty("title").GetString()}");
            }
            if (open.Count > 0) description = "other documents open: " + string.Join(", ", open.Select(item => item.GetProperty("title").GetString()));
            await Task.Delay(500, ct).ConfigureAwait(false);
        }
        return (false, description);
    }

    private static List<string> LogErrors(string profile)
    {
        var folder = Path.Combine(profile, "logs");
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder, "*.log")
            .SelectMany(file => ReadShared(file))
            .Where(line => line.Contains("[ERR]", StringComparison.Ordinal) || line.Contains("[FTL]", StringComparison.Ordinal))
            .ToList();
    }

    private static void CopyLog(string profile, string shots, AppRun run)
    {
        var folder = Path.Combine(profile, "logs");
        if (!Directory.Exists(folder)) return;
        foreach (var file in Directory.EnumerateFiles(folder, "*.log"))
            File.WriteAllLines(Path.Combine(shots, "app-" + Path.GetFileName(file)), ReadShared(file));
        var warnings = Directory.EnumerateFiles(shots, "app-pulseoffice-*.log").SelectMany(File.ReadLines)
            .Where(line => line.Contains("[WRN]", StringComparison.Ordinal)).Take(5).ToList();
        foreach (var warning in warnings) run.Notes.Add("log warning: " + warning);
    }

    private static IEnumerable<string> ReadShared(string file)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        var lines = new List<string>();
        while (reader.ReadLine() is { } line) lines.Add(line);
        return lines;
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
