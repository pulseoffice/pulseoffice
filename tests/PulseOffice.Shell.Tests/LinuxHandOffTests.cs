using Avalonia.Controls;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class LinuxHandOffTests
{
    private sealed class Scripted(params ProcessOutcome[] outcomes) : IExternalProcess, IExecutableLocator
    {
        private readonly Queue<ProcessOutcome> _outcomes = new(outcomes);

        public List<string> Commands { get; } = [];

        public bool Exists(string executable) => true;

        public Task<ProcessOutcome?> RunAsync(string executable, IReadOnlyList<string> arguments,
            IReadOnlyDictionary<string, string>? environment = null, string? input = null, CancellationToken ct = default)
        {
            Commands.Add(string.Join(' ', arguments));
            return Task.FromResult<ProcessOutcome?>(_outcomes.Dequeue());
        }
    }

    private static readonly DiagnosticTexts Texts = new(new TextCatalog(UiLanguage.Italian));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData(3, "MAIL003")]
    [InlineData(4, "MAIL004")]
    public async Task A_mail_failure_is_translated_and_never_shows_the_raw_program_text(int code, string expected)
    {
        var process = new Scripted(new ProcessOutcome(code, string.Empty, "No raw text"));

        var failure = (await new XdgMailComposer(process, process).ComposeAsync(new MailDraft { Subject = "x" }, Ct)).Diagnostics[0];

        Assert.Equal(expected, failure.Code);
        Assert.EndsWith("No raw text", failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("No raw text", Texts.Describe(failure));
    }

    [Fact]
    public async Task A_silent_bluetooth_failure_still_gives_a_reason()
    {
        var process = new Scripted(new ProcessOutcome(1, string.Empty, string.Empty));

        var failure = (await new BluetoothSendToSharing(new SharingProcessRunner(process), process).SendAsync(["a.odt"], Ct)).Diagnostics[0];

        Assert.Contains("bluetooth-sendto", Texts.Describe(failure));
    }

    [Theory]
    [InlineData("", null, "SCAN004")]
    [InlineData("a|Scanner A\n", "b", "SCAN005")]
    public async Task The_scan_asks_for_the_devices_first(string listing, string? device, string expected)
    {
        var process = new Scripted(new ProcessOutcome(0, listing, string.Empty));

        var scan = await new SaneScannerService(process, process).ScanAsync(new ScanRequest { DeviceId = device, TargetPath = "x.png" }, Ct);

        Assert.Equal(expected, scan.Diagnostics[0].Code);
        Assert.Single(process.Commands);
    }

    [Fact]
    public async Task The_exit_code_of_the_opener_decides()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Windows opens through the shell verb, which has no exit code.");

        Assert.Equal("OPEN006", (await new SystemShellLaunch("false").LaunchAsync("x", Ct)).Diagnostics[0].Code);
        Assert.True((await new SystemShellLaunch("true").LaunchAsync("x", Ct)).Succeeded);
        Assert.Equal("OPEN001", (await new SystemShellLaunch("pulse-missing-opener").LaunchAsync("x", Ct)).Diagnostics[0].Code);
    }
}

public sealed class DirectExportTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulseoffice-direct-").FullName;

    private sealed class Answering(DirectExportAnswer answer) : IDialogService
    {
        public int Shown { get; private set; }

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, DialogOptions options, CancellationToken ct = default)
        {
            Shown++;
            return Task.FromResult((TResult?)(object)answer);
        }

        public Task ShowAsync(Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result) { }
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string At(string name) => Path.Combine(_folder, name);

    private static Task<ChosenFile?> Nothing() => Task.FromResult<ChosenFile?>(null);

    [Fact]
    public async Task An_unrelated_file_is_replaced_only_after_asking()
    {
        File.WriteAllText(At("a.pdf"), "other");
        var dialogs = new Answering(DirectExportAnswer.Cancel);
        var export = new DirectExport(dialogs, new TextCatalog(UiLanguage.English));

        Assert.NotNull(await export.TargetAsync(At("b.odt"), At("b.pdf"), Nothing, Ct));
        Assert.Equal(0, dialogs.Shown);
        Assert.Null(await export.TargetAsync(At("a.odt"), At("a.pdf"), Nothing, Ct));
        Assert.Equal(1, dialogs.Shown);

        export.Remember(At("a.odt"), At("a.pdf"));
        Assert.NotNull(await export.TargetAsync(At("a.odt"), At("a.pdf"), Nothing, Ct));
        Assert.Equal(1, dialogs.Shown);
        Assert.Null(await export.TargetAsync(At("a.docx"), At("a.pdf"), Nothing, Ct));
        Assert.Equal(2, dialogs.Shown);
    }

    [Fact]
    public async Task A_refused_folder_offers_the_chooser()
    {
        var asked = 0;
        await new DirectExport(new Answering(DirectExportAnswer.Choose), new TextCatalog(UiLanguage.English))
            .ElsewhereAsync(At("a.pdf"), "no permission", () => { asked++; return Nothing(); }, Ct);

        Assert.Equal(1, asked);
    }

    public void Dispose() => Directory.Delete(_folder, recursive: true);
}
