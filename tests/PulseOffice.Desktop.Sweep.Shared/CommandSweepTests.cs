using Avalonia.VisualTree;
using PulseOffice.UI.Controls;
using PulseOffice.Testing;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Modules;
using PulseOffice.Platform;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard1(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 0)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard2(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 1)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard3(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 2)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard4(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 3)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard5(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 4)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard6(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 5)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard7(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 6)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard8(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 7)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard9(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 8)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

[Collection(HeadlessDesktopCollection.Name)]
public sealed class CommandSweepShard10(HeadlessDesktopSession headless) : CommandSweepTests(headless)
{
    [Theory]
    [MemberData(nameof(Slices), 9)]
    public Task Ogni_comando_abilitato_fa_qualcosa_o_rifiuta_con_un_motivo(string module, string context, int part) => Sweep(module, context, part);
}

public abstract class CommandSweepTests : IDisposable
{
    private readonly UiThreadSession Session;

    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-sweep-" + Guid.NewGuid().ToString("N"));

    protected CommandSweepTests(HeadlessDesktopSession headless)
    {
        Session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private readonly SweepHost _host = new();

    private NoFileDialogs FileDialogs => _host.FileDialogs;

    public sealed record SweepRow(string Command, string Outcome, string Effect, string Detail);

    private static readonly IReadOnlySet<string> Unsafe = new HashSet<string>(StringComparer.Ordinal)
    {
        "shell.file.quit",
    };

    private static readonly IReadOnlySet<string> VolatileParts = new HashSet<string>(StringComparer.Ordinal) { "settings.xml" };

    private static readonly System.Text.RegularExpressions.Regex VolatileManifestEntries = new(
        "<manifest:file-entry manifest:full-path=\"(settings\\.xml|Thumbnails/[^\"]*)\"[^>]*/>", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static readonly System.Text.RegularExpressions.Regex VolatileMeta = new(
        "<(meta:creation-date|dc:date|meta:editing-duration|meta:print-date)>[^<]*</\\1>", System.Text.RegularExpressions.RegexOptions.Compiled);

    private static string Diff(string expected, string actual)
    {
        var start = 0;
        while (start < expected.Length && start < actual.Length && expected[start] == actual[start]) start++;
        var from = Math.Max(0, start - 60);
        string Around(string text) => text.Length <= from ? string.Empty : text.Substring(from, Math.Min(200, text.Length - from));
        return $"at {start}: expected «{Around(expected)}» but was «{Around(actual)}»";
    }

    private static readonly CommandId RepeatCommand = new("shell.edit.repeat");

    private const double SliceSeconds = 6;

    private const double GrowthHeadroom = 1.25;

    private const int UnrecordedParts = 4;

    private static readonly IReadOnlyDictionary<string, double> RecordedSeconds = new Dictionary<string, double>(StringComparer.Ordinal)
    {
        ["sheets/typical"] = 187,
        ["sheets/object"] = 22,
        ["sheets/shapeText"] = 35,
        ["sheets/cellEdit"] = 7,
        ["sheets/readOnly"] = 46,
        ["sheets/protectedSheet"] = 112,
        ["documents/typical"] = 138,
        ["documents/object"] = 18,
        ["documents/readOnly"] = 33,
        ["documents/protectedSection"] = 95,
        ["presentations/typical"] = 100,
        ["presentations/object"] = 20,
        ["presentations/shapeText"] = 98,
        ["presentations/readOnly"] = 22,
        ["presentations/presenting"] = 3,
    };

    private static int PartsOf(string module, ISweepScenario scenario) =>
        RecordedSeconds.TryGetValue($"{module}/{scenario.Name}", out var seconds)
            ? Math.Max(1, (int)Math.Ceiling(seconds * GrowthHeadroom / SliceSeconds))
            : UnrecordedParts;

    private const int RenderingNoise = 40;

    private static readonly ClipboardContent SweepClipboard = new() { Text = "sweep" };

    private const int Shards = 10;

    private static readonly IReadOnlyDictionary<string, string> AlreadyInThatState = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["ledger.view.zoomReset"] = "the zoom is already 100%",
        ["ledger.view.zoom100"] = "the zoom is already 100%",
        ["ledger.view.normal"] = "the view is already normal",
        ["ledger.data.sortAscending"] = "the selection is already in ascending order",
        ["ledger.format.optimalRowHeight"] = "the rows already have their optimal height",
        ["ledger.clipboard.pasteStyles"] = "plain text carries no formatting, as in other office suites",
        ["ledger.zoom.pageWidth"] = "the headless window already shows the page width",
        ["deck.zoom.width"] = "the headless window shows the slide at the same scale for fit and width",
        ["folio.edit.goToPage"] = "focuses the page field of the status bar, which the headless window does not activate",
        ["ledger.select.dataArea"] = "the selection already is the data area",
        ["ledger.text.katakana"] = "Latin text has no kana to convert, as in other office suites",
        ["ledger.text.hiragana"] = "Latin text has no kana to convert, as in other office suites",
        ["ledger.text.halfWidth"] = "the text is already half width",
        ["folio.view.singlePage"] = "the view already shows one page at a time",
        ["folio.view.printLayout"] = "the view is already the print layout",
        ["folio.view.selectionStandard"] = "the selection mode is already standard",
        ["deck.spelling.hyphenation"] = "a short word has no hyphenation points",
        ["folio.object.alignTop"] = "a new frame already sits at the top of its anchor",
        ["folio.object.wrap.parallel"] = "a new frame already wraps in parallel",
        ["folio.object.anchor.character"] = "a new frame is already anchored to the character",
        ["folio.page.portrait"] = "the page is already portrait",
        ["ledger.draw.polygon"] = "arms the tool for the next drag on the grid",
        ["ledger.draw.polygonFilled"] = "arms the tool for the next drag on the grid",
        ["ledger.draw.polygonConstrained"] = "arms the tool for the next drag on the grid",
        ["ledger.draw.polygonConstrainedFilled"] = "arms the tool for the next drag on the grid",
        ["ledger.draw.curve"] = "arms the tool for the next drag on the grid",
        ["ledger.draw.curveFilled"] = "arms the tool for the next drag on the grid",
        ["ledger.draw.freehand"] = "arms the tool for the next drag on the grid",
        ["ledger.draw.freehandFilled"] = "arms the tool for the next drag on the grid",
        ["folio.case.katakana"] = "Latin text has no kana to convert, as in other office suites",
        ["folio.case.hiragana"] = "Latin text has no kana to convert, as in other office suites",
        ["folio.case.halfWidth"] = "the text is already half width",
        ["folio.case.sentence"] = "the text already starts with a capital and goes on in lower case",
        ["folio.format.clear"] = "the text carries no direct formatting",
        ["folio.charStyle.none"] = "the text has no character style",
    };

    private static IReadOnlyList<ISweepScenario> Scenarios => SweepScenarios.All;

    public static TheoryData<string, string, int> Slices(int shard)
    {
        var data = new TheoryData<string, string, int>();
        var slice = 0;
        var assemblyModule = typeof(CommandSweepTests).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false)
            .Cast<System.Reflection.AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "PulseOffice.SweepModule").Value;
        foreach (var scenario in Scenarios)
            foreach (var module in new[] { "sheets", "documents", "presentations" }.Where(scenario.Modules.Contains).Where(module => module == assemblyModule))
                for (var part = 0; part < PartsOf(module, scenario); part++)
                    if (slice++ % Shards == shard) data.Add(module, scenario.Name, part);
        return data;
    }

    protected Task Sweep(string module, string context, int part) => Session.Dispatch(async () =>
    {
        var whole = System.Diagnostics.Stopwatch.StartNew();
        var undoWatch = new System.Diagnostics.Stopwatch();
        var scenario = Scenarios.Single(candidate => candidate.Name == context);
        await using var provider = _host.Register().BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var executor = provider.GetRequiredService<CommandExecutor>();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        var panel = provider.GetRequiredService<PulseOffice.UI.Controls.ISidePanelHost>();
        var host = Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<PulseOffice.UI.Controls.DialogHost>().Single();
        var kind = module switch { "sheets" => ModuleKind.Sheets, "documents" => ModuleKind.Documents, _ => ModuleKind.Presentations };

        var steps = new System.Diagnostics.Stopwatch();
        var prepareSteps = string.Empty;
        async Task Prepare(bool arrange = true)
        {
            steps.Restart();
            while (host.IsDialogOpen) { host.Close(null); Dispatcher.UIThread.RunJobs(); }
            if (panel.IsOpen) panel.Toggle();
            var previous = workspace.Documents.ToList();
            Dispatcher.UIThread.RunJobs();
            var closed = steps.ElapsedMilliseconds;
            var create = registry.Find(new CommandId($"shell.file.new.{module}"))!;
            await executor.ExecuteAsync(create, workspace.Context);
            Dispatcher.UIThread.RunJobs();
            if (workspace.Active is null || previous.Contains(workspace.Active))
            {
                foreach (var open in workspace.Documents.ToList()) workspace.Close(open);
                Dispatcher.UIThread.RunJobs();
                await executor.ExecuteAsync(create, workspace.Context);
                Dispatcher.UIThread.RunJobs();
            }
            else
            {
                foreach (var open in previous) workspace.Close(open);
                Dispatcher.UIThread.RunJobs();
            }
            ((PulseOffice.UI.Controls.Services.IDocumentFocusTarget)workspace.Active!.View).FocusDocument();
            Dispatcher.UIThread.RunJobs();
            var created = steps.ElapsedMilliseconds;
            foreach (var line in module == "sheets" ? new[] { "10", "20", "=A1+A2", "Testo DI prova" } : module == "documents" ? new[] { "Uno due tre" } : [])
            {
                window.KeyTextInput(line);
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                Dispatcher.UIThread.RunJobs();
            }
            if (module == "sheets")
            {
                for (var step = 0; step < 4; step++) window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
                for (var step = 0; step < 3; step++) window.KeyPress(Key.Down, RawInputModifiers.Shift, PhysicalKey.ArrowDown, null);
            }
            else if (module == "documents")
            {
                window.KeyPress(Key.Up, RawInputModifiers.None, PhysicalKey.ArrowUp, null);
                window.KeyPress(Key.Home, RawInputModifiers.None, PhysicalKey.Home, null);
                window.KeyPress(Key.End, RawInputModifiers.Shift, PhysicalKey.End, null);
            }
            Dispatcher.UIThread.RunJobs();
            var typed = steps.ElapsedMilliseconds;
            if (arrange) await scenario.ArrangeAsync(new SweepStage(provider, window, workspace), executor, registry);
            prepareSteps = $"{closed}/{created - closed}/{typed - created}/{steps.ElapsedMilliseconds - typed}";
        }

        var clipboard = new ClipboardProbe(provider.GetRequiredService<PulseOffice.Exchange.IExchangeClipboard>());
        async Task<string> Clipboard()
        {
            var content = await clipboard.GetAsync();
            return $"{content.Text}|{content.Html?.Length}|{content.Native?.Length}|{content.Png?.Length}";
        }

        string? settledFrame = null;
        byte[] framePixels = [];
        byte[] preparedPixels = [];
        string Frame()
        {
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);
            Dispatcher.UIThread.RunJobs();
            using var frame = window.CaptureRenderedFrame();
            if (frame is null) return string.Empty;
            using var pixels = frame.Lock();
            var bytes = new byte[pixels.RowBytes * pixels.Size.Height];
            System.Runtime.InteropServices.Marshal.Copy(pixels.Address, bytes, 0, bytes.Length);
            if (frame.AlphaFormat == Avalonia.Platform.AlphaFormat.Opaque && pixels.Format.BitsPerPixel == 32)
                for (var alpha = 3; alpha < bytes.Length; alpha += 4) bytes[alpha] = 0;
            framePixels = bytes;
            return $"{pixels.Size.Width}x{pixels.Size.Height}:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes));
        }

        PulseOffice.Documents.UI.Editing.FolioEditor? FolioEditor() =>
            provider.GetRequiredService<PulseOffice.Documents.UI.IActiveFolioContext>().Target?.Editor;

        (PulseOffice.Documents.Editing.DocumentPosition Anchor, PulseOffice.Documents.Editing.DocumentPosition Caret)? FolioSelection() =>
            FolioEditor() is { SelectedObjectId: null } editor ? (editor.Anchor, editor.Caret) : null;

        string Objects()
        {
            var sheetContext = provider.GetRequiredService<PulseOffice.Sheets.UI.IActiveSheetContext>();
            var folio = provider.GetRequiredService<PulseOffice.Documents.UI.IActiveFolioContext>().Target?.Editor;
            var deck = provider.GetRequiredService<PulseOffice.Presentations.UI.IActiveDeckContext>().Target;
            return string.Join("|",
                sheetContext.HasTarget ? sheetContext.SelectedObject?.Id : null,
                sheetContext.ShapeText?.IsActive,
                folio?.SelectedObjectId,
                deck?.Selected()?.Id,
                deck?.IsTyping());
        }

        List<PulseOffice.UI.Controls.Shapes.ShapeTextEditor> ShapeTextEditors() =>
            Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(window).OfType<PulseOffice.UI.Controls.Shapes.ShapeTextEditor>().ToList();

        var phases = new System.Diagnostics.Stopwatch();
        var timings = new List<string>();
        long prepareMs = 0, beforeMs = 0;
        void Trace(SweepRow row, TimeSpan elapsed) =>
            timings.Add($"{module}\t{context}\t{part}\t{row.Command}\t{row.Outcome}\t{prepareMs}\t{beforeMs}\t{elapsed.TotalMilliseconds:0}\t{phases.ElapsedMilliseconds}\t{prepareSteps}");

        string Fingerprint()
        {
            var active = workspace.Active;
            var frame = settledFrame = Frame();
            var current = workspace.Context;
            var sheetContext = provider.GetRequiredService<PulseOffice.Sheets.UI.IActiveSheetContext>();
            return string.Join("\n",
                workspace.Documents.Count,
                active?.IsReadOnly,
                active?.History.CanRedo,
                host.IsDialogOpen,
                panel.IsOpen,
                window.FocusManager?.GetFocusedElement()?.GetType().FullName,
                sheetContext.HasTarget ? sheetContext.Selection.ToString() : null,
                FolioSelection() is { } folioSelection ? $"{folioSelection.Anchor}-{folioSelection.Caret}" : null,
                Objects(),
                string.Join(",", ShapeTextEditors().Select(editor => editor.HasPendingFormat)),
                string.Join(",", registry.All.Where(command => command.Id != RepeatCommand).Select(command => (command.IsEnabled(current) ? "+" : "-") + (command.CheckedWhen?.Invoke(current) is true ? "!" : ""))),
                frame);
        }

        var contentWatch = new System.Diagnostics.Stopwatch();
        IReadOnlyDictionary<string, string> Content()
        {
            contentWatch.Start();
            try { return ContentCore(); } finally { contentWatch.Stop(); }
        }

        IReadOnlyDictionary<string, string> ContentCore()
        {
            var model = workspace.Active?.Model;
            using var stream = new MemoryStream();
            var written = model switch
            {
                PulseOffice.Sheets.Workbook workbook => provider.GetRequiredService<PulseOffice.Formats.ISpreadsheetFormatRegistry>() is var sheets
                    ? sheets.WriterFor(sheets.Native)!.Write(workbook, stream) : null,
                PulseOffice.Documents.TextDocument text => provider.GetRequiredService<PulseOffice.Formats.ITextDocumentFormatRegistry>() is var texts
                    ? texts.WriterFor("content" + texts.Native.Extensions[0])!.Write(text, stream) : null,
                PulseOffice.Presentations.Presentation deck => provider.GetRequiredService<PulseOffice.Formats.IPresentationFormatRegistry>() is var decks
                    ? decks.WriterFor("content" + decks.Native.Extensions[0])!.Write(deck, stream) : null,
                _ => null,
            };
            if (written is null) return new Dictionary<string, string>();
            if (!written.Succeeded) return new Dictionary<string, string> { ["write"] = string.Join(" ", written.Diagnostics.Select(note => note.Message)) };
            stream.Position = 0;
            using var archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read);
            var parts = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var entry in archive.Entries.Where(entry => !VolatileParts.Contains(entry.FullName) && !entry.FullName.StartsWith("Thumbnails/", StringComparison.Ordinal)))
            {
                using var reader = new StreamReader(entry.Open());
                var text = reader.ReadToEnd();
                parts[entry.FullName] = entry.FullName switch
                {
                    "meta.xml" => VolatileMeta.Replace(text, string.Empty),
                    "META-INF/manifest.xml" => VolatileManifestEntries.Replace(text, string.Empty),
                    _ => text,
                };
            }
            return parts;
        }

        OpenDocument? prepared = null;
        object? preparedPoint = null;
        (PulseOffice.Documents.Editing.DocumentPosition Anchor, PulseOffice.Documents.Editing.DocumentPosition Caret)? preparedSelection = null;
        string? preparedPrint = null;
        IReadOnlyDictionary<string, string>? preparedContent = null;
        var undoChecked = 0;
        var undoUnreachable = 0;
        var undoFailures = new List<string>();
        var restores = 0;
        var restoreMisses = new List<string>();
        var rebuilds = 0;

        var notificationCenter = provider.GetRequiredService<PulseOffice.UI.Controls.Notifications.INotificationCenter>();
        var notificationHistory = provider.GetRequiredService<PulseOffice.UI.Controls.Notifications.INotificationHistory>();
        void ShowCurrentContext()
        {
            window.UpdateForContext(workspace.Context);
            Dispatcher.UIThread.RunJobs();
        }

        void DismissNotifications()
        {
            foreach (var entry in notificationCenter.Visible.ToList()) notificationCenter.Dismiss(entry.Id);
            notificationHistory.Clear();
            Dispatcher.UIThread.RunJobs();
        }

        async Task Rebuild(bool arrangeOnly = false)
        {
            if (arrangeOnly) await scenario.ArrangeAsync(new SweepStage(provider, window, workspace), executor, registry);
            else await Prepare();
            DismissNotifications();
            await clipboard.SetAsync(SweepClipboard);
            ShowCurrentContext();
            rebuilds++;
            prepared = workspace.Active;
            preparedPoint = prepared?.History.StatePoint;
            preparedSelection = FolioSelection();
            preparedPrint = Fingerprint();
            preparedPixels = framePixels;
            preparedContent = null;
        }

        static bool WithinRenderingNoise(byte[] actual, byte[] expected)
        {
            if (actual.Length != expected.Length) return false;
            for (var index = 0; index < actual.Length; index++)
                if (Math.Abs(actual[index] - expected[index]) > RenderingNoise) return false;
            return true;
        }

        bool OnlyFrameDiffers(string print) =>
            preparedPrint is not null && print[..print.LastIndexOf('\n')] == preparedPrint[..preparedPrint.LastIndexOf('\n')];

        async Task<bool> Restore()
        {
            while (host.IsDialogOpen) { host.Close(null); Dispatcher.UIThread.RunJobs(); }
            if (panel.IsOpen) panel.Toggle();
            if (prepared is null || workspace.Documents.Count != 1 || !ReferenceEquals(workspace.Active, prepared)) { restoreMisses.Add("document"); return false; }
            var history = prepared.History;
            for (var guard = 0; guard < 64 && !ReferenceEquals(history.StatePoint, preparedPoint) && history.CanUndo; guard++)
            {
                history.Undo();
                Dispatcher.UIThread.RunJobs();
            }
            if (!ReferenceEquals(history.StatePoint, preparedPoint)) { restoreMisses.Add("history"); return false; }
            history.DiscardRedo();
            if (preparedSelection is { } selection && FolioEditor() is { SelectedObjectId: null } folio && FolioSelection() != selection)
            {
                folio.Select(selection.Anchor, selection.Caret);
                Dispatcher.UIThread.RunJobs();
            }
            DismissNotifications();
            await clipboard.SetAsync(SweepClipboard);
            ((PulseOffice.UI.Controls.Services.IDocumentFocusTarget)prepared.View).FocusDocument();
            Dispatcher.UIThread.RunJobs();
            var now = Fingerprint();
            for (var settle = 0; settle < 2 && now != preparedPrint && OnlyFrameDiffers(now); settle++)
            {
                if (WithinRenderingNoise(framePixels, preparedPixels)) now = preparedPrint!;
                else
                {
                    AvaloniaHeadlessPlatform.ForceRenderTimerTick(8);
                    now = Fingerprint();
                }
            }
            if (now != preparedPrint)
            {
                var actual = now.Split('\n');
                var expected = preparedPrint!.Split('\n');
                restoreMisses.Add("fingerprint:" + string.Join(",", Enumerable.Range(0, actual.Length).Where(line => line >= expected.Length || actual[line] != expected[line])));
                return false;
            }
            restores++;
            return true;
        }

        var composed = whole.ElapsedMilliseconds;
        await Prepare(arrange: false);
        var typical = registry.All.Where(command => command.IsEnabled(workspace.Context)).Select(command => command.Id).ToHashSet();
        await Rebuild(arrangeOnly: true);
        var createCommand = executor.LastRepeatable?.Id;
        var setUp = whole.ElapsedMilliseconds;
        var pristine = true;
        var restorable = false;
        var rows = new List<SweepRow>();
        var unannounced = new List<string>();
        var ids = registry.All
            .Where(command => command.Module == kind || command.Module == ModuleKind.Shell)
            .Where(command => scenario.Covers(command, typical.Contains(command.Id)))
            .Select(command => command.Id)
            .Where((_, index) => index % PartsOf(module, scenario) == part)
            .ToList();
        foreach (var id in ids)
        {
            if (Unsafe.Contains(id.Value)) continue;
            phases.Restart();
            if (id != RepeatCommand && !pristine && !restorable) restoreMisses.Add("not restorable");
            if (id == RepeatCommand ? !pristine || executor.LastRepeatable?.Id != createCommand : !pristine && (!restorable || !await Restore())) await Rebuild();
            pristine = true;
            prepareMs = phases.ElapsedMilliseconds;
            var command = registry.Find(id)!;
            var context = workspace.Context;
            if (!command.IsEnabled(context)) continue;
            pristine = false;
            restorable = false;

            var document = workspace.Active;
            var changes = 0;
            void Count(object? sender, EventArgs e) => changes++;
            var notices = 0;
            void Notice(object? sender, PulseOffice.UI.Controls.Notifications.NotificationChange e) => notices++;
            var notifications = provider.GetRequiredService<PulseOffice.UI.Controls.Notifications.INotificationCenter>();
            notifications.Changed += Notice;
            var pendings = 0;
            void Pending(object? sender, EventArgs e) => pendings++;
            var editors = ShapeTextEditors();
            foreach (var editor in editors) editor.PendingChanged += Pending;
            var outsideHistory = 0;
            void Outside(object? sender, EventArgs e) => outsideHistory++;
            var pointBefore = document?.History.StatePoint;
            if (document is not null && preparedContent is null && ReferenceEquals(pointBefore, preparedPoint)) preparedContent = Content();
            if (document is not null) { document.History.Changed += Count; document.History.ChangedOutsideHistory += Outside; }
            var before = settledFrame ?? Frame();
            var beforePixels = framePixels;
            settledFrame = null;
            var checkedBefore = command.CheckedWhen?.Invoke(context);
            var documents = workspace.Documents.Count;
            var asked = FileDialogs.Asked;
            var panelBefore = panel.IsOpen;
            var focusBefore = window.FocusManager?.GetFocusedElement();
            var sheet = provider.GetRequiredService<PulseOffice.Sheets.UI.IActiveSheetContext>();
            var selectionBefore = sheet.HasTarget ? sheet.Selection.ToString() : null;
            var objectsBefore = Objects();
            await clipboard.SetAsync(SweepClipboard);
            var clipped = await Clipboard();
            beforeMs = phases.ElapsedMilliseconds - prepareMs;
            var waited = new List<string>();
            var running = executor.ExecuteAsync(command, context);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!running.IsCompleted && watch.Elapsed < TimeSpan.FromSeconds(5))
            {
                Dispatcher.UIThread.RunJobs();
                if (host.IsDialogOpen)
                {
                    waited.Add("dialog");
                    if (!host.GetVisualDescendants().Any(control => control is ChoicePromptView or FormPromptView)) waited.Add("surface");
                    host.Close(null);
                }
                else if (watch.Elapsed > TimeSpan.FromSeconds(1) && panel.IsOpen)
                {
                    waited.Add("panel");
                    panel.Toggle();
                }
                else if (watch.Elapsed > TimeSpan.FromSeconds(1))
                {
                    waited.Add("escape");
                    window.KeyPress(Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null);
                    Thread.Sleep(50);
                }
                else Thread.Sleep(2);
                Dispatcher.UIThread.RunJobs();
            }

            if (document is not null) { document.History.Changed -= Count; document.History.ChangedOutsideHistory -= Outside; }
            notifications.Changed -= Notice;
            foreach (var editor in editors) editor.PendingChanged -= Pending;
            while (host.IsDialogOpen) { waited.Add("dialog"); host.Close(null); Dispatcher.UIThread.RunJobs(); }

            Assert.True(window.PlatformImpl is not null, $"{id} closed the window");
            if (!running.IsCompleted)
            {
                rows.Add(new SweepRow(id.Value, "Hang", string.Join("+", waited.Distinct()), ""));
                Trace(rows[^1], watch.Elapsed);
                continue;
            }

            var outcome = await running;
            restorable = waited.All(step => step is "dialog" or "surface");
            var effects = waited.Distinct().ToList();
            if (changes > 0) effects.Add("history");
            if (workspace.Documents.Count != documents || !ReferenceEquals(workspace.Active, document)) effects.Add("workspace");
            if (outcome.Notes.Count > 0) effects.Add("message");
            if (notices > 0) effects.Add("notification");
            if (pendings > 0) effects.Add("pending format");
            if (FileDialogs.Asked != asked) effects.Add("file");
            if (FileDialogs.Asked != asked && provider.GetRequiredService<IScriptableCommandPolicy>().Allows(command)) unannounced.Add($"{id}: opens a file chooser but a macro may run it; declare ReachesOutsideDocument");
            if (panel.IsOpen != panelBefore) effects.Add("panel");
            if ((waited.Contains("surface") || panel.IsOpen && !panelBefore) && !SurfaceCommands.Opens(registry, command, context)) unannounced.Add($"{id}: opens a dialog or a panel; end its title with an ellipsis or add it to SurfaceCommands, so that the density sweep looks at it");
            Dispatcher.UIThread.RunJobs();
            if (!ReferenceEquals(window.FocusManager?.GetFocusedElement(), focusBefore)) effects.Add("focus");
            if ((sheet.HasTarget ? sheet.Selection.ToString() : null) != selectionBefore) effects.Add("selection");
            if (Objects() != objectsBefore) effects.Add("objects");
            if (await Clipboard() != clipped) effects.Add("clipboard");
            if (command.CheckedWhen?.Invoke(workspace.Context) != checkedBefore) effects.Add("checked");
            if (effects.Count == 0 && Frame() != before && !WithinRenderingNoise(framePixels, beforePixels)) effects.Add("screen");
            if (effects.Count == 0 && AlreadyInThatState.TryGetValue(id.Value, out var reason)) effects.Add(reason);
            rows.Add(new SweepRow(id.Value, outcome.Kind.ToString(), string.Join("+", effects), outcome.Reason ?? string.Empty));
            Trace(rows[^1], watch.Elapsed);
            if (document is not null && ReferenceEquals(workspace.Active, document) && workspace.Documents.Count == documents && !command.OutsideHistory && outsideHistory == 0
                && preparedContent is not null && ReferenceEquals(pointBefore, preparedPoint) && !ReferenceEquals(document.History.StatePoint, pointBefore))
            {
                undoWatch.Start();
                CheckUndo(id.Value, document);
                undoWatch.Stop();
            }
        }

        void CheckUndo(string command, OpenDocument document)
        {
            while (host.IsDialogOpen) { host.Close(null); Dispatcher.UIThread.RunJobs(); }
            if (panel.IsOpen) panel.Toggle();
            Dispatcher.UIThread.RunJobs();
            var after = Content();
            var stack = document.History;
            var count = 0;
            for (; count < 64 && !ReferenceEquals(stack.StatePoint, preparedPoint) && stack.CanUndo; count++) stack.Undo();
            Dispatcher.UIThread.RunJobs();
            if (!ReferenceEquals(stack.StatePoint, preparedPoint)) { undoUnreachable++; return; }
            undoChecked++;
            Report("undo", Content(), preparedContent!);
            for (var step = 0; step < count && stack.CanRedo; step++) stack.Redo();
            Dispatcher.UIThread.RunJobs();
            Report("redo", Content(), after);

            void Report(string what, IReadOnlyDictionary<string, string> actual, IReadOnlyDictionary<string, string> expected)
            {
                var differing = actual.Keys.Union(expected.Keys).Where(key => actual.GetValueOrDefault(key) != expected.GetValueOrDefault(key)).ToList();
                if (differing.Count == 0) return;
                restorable = false;
                undoFailures.Add($"{command} [{module}/{context}]: {what} does not restore the content: " + string.Join("; ", differing.Select(key => $"{key} {Diff(expected.GetValueOrDefault(key) ?? "", actual.GetValueOrDefault(key) ?? "")}")));
            }
        }

        await clipboard.SetAsync(new ClipboardContent { Text = string.Empty });
        if (Environment.GetEnvironmentVariable("PULSEOFFICE_SWEEP_OUT") is { Length: > 0 } output)
        {
            Directory.CreateDirectory(output);
            File.WriteAllLines(Path.Combine(output, $"{module}-{context}-{part}.tsv"), rows.Select(row => $"{row.Command}\t{row.Outcome}\t{row.Effect}\t{row.Detail.Replace('\t', ' ').Replace('\n', ' ')}"));
            File.WriteAllLines(Path.Combine(output, $"{module}-{context}-{part}.timings.tsv"), timings.Append($"#\trestores\t{restores}\trebuilds\t{rebuilds}\tundoChecked\t{undoChecked}\tundoUnreachable\t{undoUnreachable}").Append("#restore misses\t" + string.Join(" ", restoreMisses)).Append($"#time\tcomposed\t{composed}\tsetUp\t{setUp}\tundo\t{undoWatch.ElapsedMilliseconds}\twhole\t{whole.ElapsedMilliseconds}\tcontent\t{contentWatch.ElapsedMilliseconds}"));
        }

        Assert.True(rows.Count > 0 || scenario is not TypicalScenario, "the typical context runs no command");
        var failed = rows.Where(row => row.Outcome is "Failed" or "Hang").Select(row => $"{row.Command}: {row.Outcome} {row.Effect} {row.Detail}").ToList();
        var undoBroken = undoFailures;
        var silent = rows.Where(row => row.Outcome == "Ran" && row.Effect.Length == 0).Select(row => $"{row.Command}: no effect and no reason").ToList();
        Assert.True(failed.Count + silent.Count + undoBroken.Count + unannounced.Count == 0, string.Join("\n", failed.Concat(silent).Concat(undoBroken).Concat(unannounced)));
        window.Close();
    }, CancellationToken.None);
}
