using System.Text;
using PulseOffice.Formats;
using PulseOffice.Formats.Intake;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Shell;
using PulseOffice.Typography.Embedding;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class ModuleDocumentServiceTests : IDisposable
{
    private readonly string _folder = PulseOffice.Testing.TestTemp.CreateFolder("pulseoffice-servizio-").FullName;
    private readonly Recents _recents = new();
    private readonly Dialogs _dialogs = new();
    private readonly DocumentWorkspace _workspace = new();
    private readonly NotificationCenter _notifications = new(TimeProvider.System);
    private readonly NotificationHistory _history = new(TimeProvider.System);
    private readonly InterfaceLock _lock = new();
    private readonly NoPasswords _passwords = new();
    private readonly FormatPrompt _formatPrompt = new();
    private readonly UnattendedOpening _unattended = new();
    private IDefaultSaveFormat _defaultFormat = new FixedDefaultSaveFormat(false);

    public void Dispose()
    {
        _notifications.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private sealed class Probe
    {
        public string Text { get; set; } = string.Empty;

        public string? OpenedFrom { get; set; }

        public bool Loaded { get; set; }

        public IInterfaceLock? Watched { get; set; }

        public bool LockedWhileWriting { get; set; }

        public int WritingThread { get; set; }

        public IReadOnlyList<Diagnostic> Losses { get; set; } = [];

        public string? StampedName { get; set; }

        public string? WrittenName { get; set; }
    }

    private sealed class Recents : IRecentDocuments
    {
        public List<string> Remembered { get; } = [];

        public event EventHandler? Changed { add { } remove { } }

        public IReadOnlyList<RecentDocument> Items => [];

        public void Remember(string path, string name) => Remembered.Add(path);

        public void Forget(string path) { }

        public void Clear() { }
    }

    private sealed class Dialogs : IFileDialogService
    {
        public string? Suggested { get; private set; }

        public IReadOnlyList<FileFilter> Filters { get; private set; } = [];

        public string? Target { get; set; }

        public ChosenFile? Chosen { get; set; }

        public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) => Task.FromResult(Chosen);

        public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default)
        {
            Suggested = suggestedName;
            Filters = filters;
            if (Target is not { } target) return Task.FromResult<ChosenFile?>(null);
            return Task.FromResult<ChosenFile?>(new ChosenFile(target, Path.GetFileName(target))
            {
                OpenRead = _ => Task.FromResult<Stream>(File.OpenRead(target)),
                OpenWrite = _ => Task.FromResult<Stream>(File.Create(target)),
            });
        }
    }

    private sealed class NoFonts : IDocumentFontEmbedder
    {
        public Task<FontEmbeddingReport> PrepareAsync(object model, CancellationToken ct = default) => Task.FromResult(FontEmbeddingReport.Nothing);
    }

    private sealed class FormatPrompt : ISaveFormatPrompt
    {
        public SaveFormatChoice Answer { get; set; } = SaveFormatChoice.KeepCurrent;

        public List<string> Asked { get; } = [];

        public List<PulseOffice.Formats.FidelityReport> Reports { get; } = [];

        public Task<SaveFormatChoice> AskAsync(string path, PulseOffice.Formats.FidelityReport fidelity, CancellationToken ct = default)
        {
            Asked.Add(path);
            Reports.Add(fidelity);
            return Task.FromResult(Answer);
        }
    }

    private sealed class Unsigned : ISignedSaveGuard
    {
        public Task<bool> ConfirmOverwriteAsync(string path, CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class UnencryptedAnswer : IUnencryptedSaveGuard
    {
        public UnencryptedSaveAnswer Answer { get; set; }

        public int Asked { get; private set; }

        public Task<UnencryptedSaveAnswer> AskSaveAsync(OpenDocument document, string path, CancellationToken ct = default)
        {
            Asked++;
            return Task.FromResult(Answer);
        }

        public Task<bool> AskOpenDocumentAsync(string documentName, CancellationToken ct = default) => Task.FromResult(false);
    }

    private readonly UnencryptedAnswer _unencrypted = new();

    private readonly Conflicts _conflicts = new();

    private sealed class Conflicts : ISaveConflictGuard
    {
        public Func<OpenDocument, string, SaveConflictAnswer> Answer { get; set; } = (_, _) => SaveConflictAnswer.Proceed;

        public Task<SaveConflictAnswer> AskAsync(OpenDocument document, string path, CancellationToken ct = default) => Task.FromResult(Answer(document, path));

        public Task<SaveConflictAnswer> AskEditAsync(OpenDocument document, CancellationToken ct = default) => Task.FromResult(SaveConflictAnswer.Proceed);
    }

    [Theory]
    [InlineData(UnencryptedSaveAnswer.Cancel, false)]
    [InlineData(UnencryptedSaveAnswer.Proceed, true)]
    public async Task A_protected_document_is_written_unencrypted_only_after_consent(UnencryptedSaveAnswer answer, bool written)
    {
        _unencrypted.Answer = answer;
        var document = Untitled("segreto");
        document.Protection = new PulseOffice.Formats.Packaging.Encryption.PasswordProtection("x");
        var target = Path.Combine(_folder, "segreto.xlsx");

        await Service().SaveToAsync(document, target, TestContext.Current.CancellationToken);

        Assert.Equal(1, _unencrypted.Asked);
        Assert.Equal(written, File.Exists(target));
    }

    private sealed class NoPasswords : IDocumentPasswordGate
    {
        public Action? DuringCommit { get; set; }

        public Func<MemoryStream, (UnlockOutcome, UnlockedDocument?)>? Locked { get; set; }

        public int Asked { get; private set; }

        public bool IsProtected(string path) => false;

        public Task<(UnlockOutcome Outcome, UnlockedDocument? Document)> UnlockAsync(MemoryStream buffer, string documentName, CancellationToken ct)
        {
            Asked++;
            return Task.FromResult<(UnlockOutcome, UnlockedDocument?)>(Locked?.Invoke(buffer)
                ?? (UnlockOutcome.Unlocked, new UnlockedDocument(new MemoryStream(buffer.ToArray()), null)));
        }

        public Task<ProtectionChoice?> ChooseProtectionAsync(string documentName, bool isProtected, bool allowsRecipients, CancellationToken ct) => Task.FromResult<ProtectionChoice?>(null);

        public bool CanProtect(MemoryStream package, PulseOffice.Formats.Packaging.Encryption.OdfProtection protection) => false;

        public bool CanProtectFile(string path) => false;

        public MemoryStream Protect(MemoryStream package, PulseOffice.Formats.Packaging.Encryption.OdfProtection protection) => package;

        public async Task<bool> CommitAsync(MemoryStream package, PulseOffice.Formats.Packaging.Encryption.OdfProtection? protection, Func<MemoryStream, Task> commit)
        {
            package.Position = 0;
            DuringCommit?.Invoke();
            await commit(package).ConfigureAwait(false);
            return true;
        }
    }

    private sealed class ProbeFormats : IModuleFormats<Probe>, IModuleWriter<Probe>
    {
        public IReadOnlyList<FileFilter> ReadableFilters => [];

        public IReadOnlyList<FileFilter> WritableFilters => [new FileFilter("ODS", [".ods"]), new FileFilter("CSV", [".csv"]), new FileFilter("XLSX", [".xlsx"])];

        public string NativeExtension => ".ods";

        public string InterchangeExtension => ".xlsx";

        public bool CanRead(string path) => path.EndsWith(".ods", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ots", StringComparison.OrdinalIgnoreCase);

        public IModuleWriter<Probe>? WriterFor(string path) =>
            CanRead(path) || path.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) ? this : null;

        public IModuleWriter<Probe>? NativeWriter => this;

        public OperationResult<Probe> Read(string path, Stream stream)
        {
            var text = new StreamReader(stream, Encoding.UTF8).ReadToEnd();
            return OperationResult<Probe>.Ok(new Probe { Text = text },
                text.StartsWith("warn", StringComparison.Ordinal) ? [Diagnostic.Warning("ODS999", "The macro library was skipped.")] : null);
        }

        public FidelityReport CheckFidelity(Probe model) => new(model.Losses);

        public OperationResult<bool> Write(Probe model, Stream stream)
        {
            model.LockedWhileWriting = model.Watched?.IsLocked == true;
            model.WritingThread = Environment.CurrentManagedThreadId;
            model.WrittenName = model.StampedName;
            stream.Write(Encoding.UTF8.GetBytes(model.Text));
            return OperationResult<bool>.Ok(true);
        }
    }

    private sealed class ProbeService(DocumentServiceContext context) : ModuleDocumentService<Probe>(new ProbeFormats(), context)
    {
        public override ModuleKind Module => ModuleKind.Sheets;

        protected override OpenDocument CreateDocument(Probe model, string name) =>
            new(ModuleKind.Sheets, name, new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack()) { Model = model };

        protected override Action Stamp(Probe model, string fileName)
        {
            var previous = model.StampedName;
            model.StampedName = fileName;
            return () => model.StampedName = previous;
        }

        protected override void Opened(Probe model, string path) => model.OpenedFrom = path;

        protected override void Loaded(Probe model) => model.Loaded = true;

        protected override string? LanguageOf(Probe model) => "it-IT";

        public Action<CancellationToken>? Preparing { get; set; }

        public int PreparingThread { get; private set; }

        protected override Func<string, OpenDocument> Prepare(Probe model, string name, IProgress<double> progress, CancellationToken ct)
        {
            PreparingThread = Environment.CurrentManagedThreadId;
            Preparing?.Invoke(ct);
            return base.Prepare(model, name, progress, ct);
        }
    }

    private sealed class RecordingLoadIndicator(IDocumentWorkspace workspace) : IDocumentLoadIndicator, IDocumentOpenSession
    {
        public OpenDocument Placeholder { get; } =
            new(ModuleKind.Sheets, "loading", new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack()) { IsLoading = true };

        public IDocumentOpenSession BeginOpen(ModuleKind module, string name, CancellationToken ct)
        {
            Token = ct;
            return this;
        }

        public void Present(OpenDocument document) => workspace.Open(document);

        public List<PulseOffice.Foundation.Loading.DocumentLoadStage> Stages { get; } = [];

        public bool Ended { get; private set; }

        public CancellationToken Token { get; private set; }

        public PulseOffice.Foundation.Loading.DocumentLoadProgress Current { get; private set; }

        public IDocumentLoadSession Begin(string name, CancellationToken ct)
        {
            Token = ct;
            return this;
        }

        public IProgress<double> Stage(PulseOffice.Foundation.Loading.DocumentLoadStage stage)
        {
            Report(new(stage, PulseOffice.Foundation.Loading.DocumentLoadProgress.Unknown));
            return new Progress<double>();
        }

        public void Report(PulseOffice.Foundation.Loading.DocumentLoadProgress value)
        {
            Current = value;
            if (Stages.Count == 0 || Stages[^1] != value.Stage) Stages.Add(value.Stage);
        }

        public void Dispose() => Ended = true;
    }

    private sealed class WatchedStream(byte[] content) : MemoryStream(content)
    {
        public bool Closed { get; private set; }

        protected override void Dispose(bool disposing)
        {
            Closed = true;
            base.Dispose(disposing);
        }
    }

    private ProbeService Service(long maximumBytes = 1L << 30, IDocumentLoadIndicator? indicator = null)
    {
        var texts = new FakeTextCatalog();
        texts.Add("status.saved.losses", "{0} salvato — {1} funzionalità non conservate dal formato: {2}");
        var status = new StatusBarService(TimeProvider.System, _notifications, _history);
        return new ProbeService(new DocumentServiceContext(
            _dialogs, new AtomicFileWriter(), new DocumentBuffer(new IncomingDocumentLimits { MaximumFileBytes = maximumBytes }),
            _workspace, status, texts, new DiagnosticTexts(texts), _recents, new Unsigned(), _conflicts, new FileStamps(), _unencrypted, new NoFonts(), _passwords, _lock, new PulseOffice.Foundation.Identity.SystemUserIdentity(), new FileErrorTexts(new FileFailureClassifier(), texts), _formatPrompt, _defaultFormat, new FileWriteAccess(new FileFailureClassifier()), new OpenFileHolders(_workspace, new RuntimeHostSystem()), _unattended, indicator ?? new WorkspaceDocumentLoadIndicator(status, _workspace, new RecordingLoadingSurfaces(), texts, new DocumentLoadStageWeights()), _preload, new FileChooserFilters(texts), Microsoft.Extensions.Logging.Abstractions.NullLogger<DocumentServiceContext>.Instance));
    }

    private readonly RecordingPreload _preload = new();

    private sealed class RecordingPreload : PulseOffice.Foundation.Loading.ILanguageResourcesPreload
    {
        public List<(string? Language, int Thread)> Preloaded { get; } = [];

        public void Preload(string? language) => Preloaded.Add((language, Environment.CurrentManagedThreadId));
    }

    [Fact]
    public async Task Language_resources_are_preloaded_on_the_preparation_worker()
    {
        var path = Path.Combine(_folder, "lingua.ods");
        await File.WriteAllTextAsync(path, "dati", TestContext.Current.CancellationToken);
        var service = Service();

        await service.OpenAsync(path, TestContext.Current.CancellationToken);

        var (language, thread) = Assert.Single(_preload.Preloaded);
        Assert.Equal("it-IT", language);
        Assert.Equal(service.PreparingThread, thread);
    }

    private OpenDocument Untitled(string title) =>
        new(ModuleKind.Sheets, title, new Avalonia.Controls.Panel(), new PulseOffice.Document.Commands.UndoStack()) { Model = new Probe { Text = "dati" } };

    [Fact]
    public async Task Opening_reports_the_load_stages_in_order_and_ends_the_session()
    {
        var path = Path.Combine(_folder, "fasi.ods");
        await File.WriteAllTextAsync(path, "dati", TestContext.Current.CancellationToken);
        var indicator = new RecordingLoadIndicator(_workspace);

        await Service(indicator: indicator).OpenAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(
            [PulseOffice.Foundation.Loading.DocumentLoadStage.Reading, PulseOffice.Foundation.Loading.DocumentLoadStage.Parsing,
             PulseOffice.Foundation.Loading.DocumentLoadStage.Preparing, PulseOffice.Foundation.Loading.DocumentLoadStage.Presenting],
            indicator.Stages);
        Assert.True(indicator.Ended);
        Assert.Single(_workspace.Documents);
    }

    [Fact]
    public async Task Cancelling_while_preparing_opens_nothing_remembers_nothing_and_says_so()
    {
        var path = Path.Combine(_folder, "lento.ods");
        await File.WriteAllTextAsync(path, "dati", TestContext.Current.CancellationToken);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = Service();
        service.Preparing = ct =>
        {
            entered.SetResult();
            ct.WaitHandle.WaitOne();
            ct.ThrowIfCancellationRequested();
        };
        using var cancel = new CancellationTokenSource();

        var opening = service.OpenAsync(path, cancel.Token);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        Assert.False(opening.IsCompleted);
        Assert.NotEqual(Environment.CurrentManagedThreadId, service.PreparingThread);
        await cancel.CancelAsync();
        await opening.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Empty(_workspace.Documents);
        Assert.Empty(_recents.Remembered);
        Assert.Contains(_history.Entries, entry => entry.Notification.Severity == NotificationSeverity.Info);
    }

    [Fact]
    public async Task Closing_the_loading_tab_while_preparing_cancels_the_open()
    {
        var path = Path.Combine(_folder, "chiuso.ods");
        await File.WriteAllTextAsync(path, "dati", TestContext.Current.CancellationToken);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var service = Service();
        service.Preparing = ct =>
        {
            entered.SetResult();
            ct.WaitHandle.WaitOne();
            ct.ThrowIfCancellationRequested();
        };

        var opening = service.OpenAsync(path, TestContext.Current.CancellationToken);
        await entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        var placeholder = Assert.Single(_workspace.Documents);
        Assert.True(placeholder.IsLoading);
        _workspace.Close(placeholder);
        await opening.WaitAsync(TestContext.Current.CancellationToken);

        Assert.Empty(_workspace.Documents);
        Assert.Empty(_recents.Remembered);
    }

    [Fact]
    public async Task A_finished_open_replaces_its_loading_tab()
    {
        var path = Path.Combine(_folder, "pronto.ods");
        await File.WriteAllTextAsync(path, "dati", TestContext.Current.CancellationToken);
        var opened = new List<OpenDocument>();
        _workspace.DocumentOpened += (_, document) => opened.Add(document);

        await Service().OpenAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(2, opened.Count);
        Assert.True(opened[0].IsLoading);
        Assert.Same(opened[1], Assert.Single(_workspace.Documents));
        Assert.Same(opened[1], _workspace.Active);
    }

    [Fact]
    public async Task A_template_opened_as_new_goes_through_the_same_stages()
    {
        var path = Path.Combine(_folder, "modello.ots");
        await File.WriteAllTextAsync(path, "dati", TestContext.Current.CancellationToken);
        var indicator = new RecordingLoadIndicator(_workspace);

        Assert.True(await Service(indicator: indicator).OpenAsNewAsync(path, TestContext.Current.CancellationToken));

        Assert.Contains(PulseOffice.Foundation.Loading.DocumentLoadStage.Preparing, indicator.Stages);
        Assert.Null(Assert.Single(_workspace.Documents).Path);
    }

    [Fact]
    public async Task The_read_handle_is_closed_before_the_opened_document_is_announced()
    {
        var stream = new WatchedStream(Encoding.UTF8.GetBytes("dati"));
        _dialogs.Chosen = new ChosenFile(Path.Combine(_folder, "aperto.ods"), "aperto.ods") { OpenRead = _ => Task.FromResult<Stream>(stream), OpenWrite = _ => throw new InvalidOperationException() };
        bool? closedWhenAnnounced = null;
        _workspace.DocumentOpened += (_, opened) => { if (!opened.IsLoading) closedWhenAnnounced = stream.Closed; };

        await Service().OpenAsync(TestContext.Current.CancellationToken);

        Assert.True(closedWhenAnnounced);
    }

    [Fact]
    public async Task Opening_from_a_path_leaves_the_file_writable_while_the_document_is_announced()
    {
        var path = Path.Combine(_folder, "scrivibile.ods");
        await File.WriteAllTextAsync(path, "dati", TestContext.Current.CancellationToken);
        bool? writable = null;
        _workspace.DocumentOpened += (_, opened) => { if (!opened.IsLoading) writable = new FileWriteAccess(new FileFailureClassifier()).Blocker(path) == FileWriteBlock.None; };

        await Service().OpenAsync(path, TestContext.Current.CancellationToken);

        Assert.True(writable);
    }

    [Fact]
    public async Task Opening_an_encrypted_template_as_new_goes_through_the_password_gate()
    {
        var template = Path.Combine(_folder, "cifrato.ots");
        await File.WriteAllTextAsync(template, "cifrato", TestContext.Current.CancellationToken);
        _passwords.Locked = _ => (UnlockOutcome.Unlocked, new UnlockedDocument(new MemoryStream(Encoding.UTF8.GetBytes("in chiaro")), null));

        var opened = await Service().OpenAsNewAsync(template, TestContext.Current.CancellationToken);

        Assert.True(opened);
        Assert.Equal(1, _passwords.Asked);
        Assert.Equal("in chiaro", ((Probe)Assert.Single(_workspace.Documents).Model!).Text);
    }

    [Fact]
    public async Task Cancelling_the_password_of_a_template_opens_nothing()
    {
        var template = Path.Combine(_folder, "cifrato.ots");
        await File.WriteAllTextAsync(template, "cifrato", TestContext.Current.CancellationToken);
        _passwords.Locked = _ => (UnlockOutcome.Cancelled, null);

        var opened = await Service().OpenAsNewAsync(template, TestContext.Current.CancellationToken);

        Assert.False(opened);
        Assert.Empty(_workspace.Documents);
    }

    [Fact]
    public async Task Il_salvataggio_scrive_fuori_dal_thread_chiamante_con_l_interfaccia_bloccata()
    {
        _dialogs.Target = Path.Combine(_folder, "grande.ods");
        var document = Untitled("grande");
        var probe = (Probe)document.Model!;
        probe.Watched = _lock;
        await Service().SaveAsAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.True(probe.LockedWhileWriting);
        Assert.False(_lock.IsLocked);
    }

    [Fact]
    public async Task Salva_una_copia_scrive_il_file_e_lascia_il_documento_modificato_sul_suo_percorso()
    {
        var original = Path.Combine(_folder, "originale.ods");
        _dialogs.Target = Path.Combine(_folder, "copia.ods");
        var document = Untitled("originale");
        document.RestoreLocation(original);
        document.MarkModified();

        var written = await Service().SaveCopyAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.True(written);
        Assert.Equal("dati", await File.ReadAllTextAsync(_dialogs.Target, TestContext.Current.CancellationToken));
        Assert.Equal(original, document.Path);
        Assert.True(document.IsModified);
    }

    [Fact]
    public async Task Salva_con_nome_ricorda_il_file_fra_i_recenti()
    {
        _dialogs.Target = Path.Combine(_folder, "conti.ods");
        var document = Untitled("conti");
        await Service().SaveAsAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.Equal("dati", await File.ReadAllTextAsync(_dialogs.Target, TestContext.Current.CancellationToken));
        Assert.Contains(_dialogs.Target, _recents.Remembered);
        Assert.Equal(_dialogs.Target, document.Path);
    }

    [Fact]
    public async Task Salva_in_formato_Office_propone_il_nome_e_il_filtro_OOXML()
    {
        var target = Path.Combine(_folder, "conti.xlsx");
        _dialogs.Target = target;
        var document = Untitled("conti");
        await Service().SaveInterchangeAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.Equal("conti.xlsx", _dialogs.Suggested);
        Assert.Equal("XLSX", _dialogs.Filters[0].Name);
        Assert.Equal(target, document.Path);
        Assert.True(File.Exists(target));

        await Service().SaveAsAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.Equal("XLSX", _dialogs.Filters[0].Name);
    }

    [Fact]
    public async Task With_office_formats_as_default_an_untitled_document_is_offered_as_office_open_xml()
    {
        _defaultFormat = new FixedDefaultSaveFormat(true);
        await Service().SaveAsync(Untitled("conti"), TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.Equal("conti.xlsx", _dialogs.Suggested);
        Assert.Equal("XLSX", _dialogs.Filters[0].Name);
    }

    [Fact]
    public async Task Salva_con_nome_non_raddoppia_l_estensione()
    {
        await Service().SaveAsAsync(Untitled("conti.ods"), TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        Assert.Equal("conti.ods", _dialogs.Suggested);
    }

    [Fact]
    public async Task An_opening_warning_is_named_in_the_messages_and_not_only_counted()
    {
        var path = Path.Combine(_folder, "macro.ods");
        await File.WriteAllTextAsync(path, "warn", TestContext.Current.CancellationToken);

        await Service().OpenAsync(path, TestContext.Current.CancellationToken);

        Assert.Contains(_history.Entries, entry => entry.Notification.Severity == NotificationSeverity.Warning
            && entry.Notification.Message.Contains("The macro library was skipped.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task La_rilettura_rispetta_il_limite_dei_documenti_in_ingresso()
    {
        var path = Path.Combine(_folder, "grande.ods");
        await File.WriteAllTextAsync(path, new string('x', 4096), TestContext.Current.CancellationToken);
        Assert.Null(await Service(maximumBytes: 1024).ReadAsync(path, TestContext.Current.CancellationToken));
        Assert.NotNull(await Service().ReadAsync(path, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Un_file_illeggibile_non_fa_cadere_la_rilettura()
    {
        Assert.Null(await Service().ReadAsync(Path.Combine(_folder, "manca.ods"), TestContext.Current.CancellationToken));
        Assert.False(await Service().OpenAsNewAsync(Path.Combine(_folder, "manca.ots"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Un_modello_si_apre_come_documento_nuovo_con_gli_stessi_passi_dell_apertura()
    {
        var path = Path.Combine(_folder, "fattura.ots");
        await File.WriteAllTextAsync(path, "modello", TestContext.Current.CancellationToken);
        Assert.True(await Service().OpenAsNewAsync(path, TestContext.Current.CancellationToken));
        var document = Assert.Single(_workspace.Documents);
        var probe = Assert.IsType<Probe>(document.Model);
        Assert.Equal("fattura", document.Title);
        Assert.Null(document.Path);
        Assert.Equal(path, probe.OpenedFrom);
        Assert.True(probe.Loaded);
        Assert.Empty(_recents.Remembered);
    }

    [Fact]
    public async Task Il_salvataggio_con_perdite_dice_quali_funzionalita_si_perdono()
    {
        _dialogs.Target = Path.Combine(_folder, "relazione.ods");
        var document = Untitled("relazione");
        ((Probe)document.Model!).Losses = [Diagnostic.Warning("DOCX001", "Commenti risolti non conservati")];

        await Service().SaveAsAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Contains(_history.Entries, entry => entry.Notification.Message.Contains("Commenti risolti non conservati", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Le_perdite_elencate_non_raddoppiano_la_punteggiatura()
    {
        _dialogs.Target = Path.Combine(_folder, "bilancio.xlsx");
        var document = Untitled("bilancio");
        ((Probe)document.Model!).Losses =
        [
            Diagnostic.Warning("OOX1", "La pivot si perde."),
            Diagnostic.Warning("OOX2", "Il commento non porta la data."),
        ];

        await Service().SaveAsAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Contains(_history.Entries, entry => entry.Notification.Message.EndsWith("La pivot si perde; Il commento non porta la data.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Save_as_with_an_extension_no_writer_knows_writes_nothing_and_says_so()
    {
        _dialogs.Target = Path.Combine(_folder, "conti.txt");
        var document = Untitled("conti");

        await Service().SaveAsAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.False(File.Exists(_dialogs.Target));
        Assert.Null(document.Path);
        Assert.Contains(_history.Entries, entry => entry.Notification.Severity == NotificationSeverity.Error);
    }

    [Fact]
    public async Task Save_as_to_a_new_path_lifts_read_only()
    {
        _dialogs.Target = Path.Combine(_folder, "copia-libera.ods");
        var document = Untitled("conti");
        document.RestoreLocation(Path.Combine(_folder, "bloccato.ods"));
        document.IsReadOnly = true;

        await Service().SaveAsAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Equal(_dialogs.Target, document.Path);
        Assert.False(document.IsReadOnly);
    }

    private sealed class Edit : PulseOffice.Document.Commands.IUndoableAction
    {
        public string Description => "edit";

        public void Undo() { }

        public void Redo() { }

        public bool TryMergeWith(PulseOffice.Document.Commands.IUndoableAction previous) => false;
    }

    [Fact]
    public async Task An_edit_made_while_the_file_is_being_written_stays_unsaved()
    {
        _dialogs.Target = Path.Combine(_folder, "corsa.ods");
        var document = Untitled("corsa");
        _passwords.DuringCommit = () => document.History.Push(new Edit());

        await Service().SaveAsAsync(document, TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);

        Assert.Equal(_dialogs.Target, document.Path);
        Assert.True(document.IsModified);
    }

    private async Task<OpenDocument> SavedAs(string name)
    {
        var path = Path.Combine(_folder, name);
        await File.WriteAllTextAsync(path, "vecchio", TestContext.Current.CancellationToken);
        var document = Untitled(Path.GetFileNameWithoutExtension(name));
        document.MarkSaved(path, name);
        return document;
    }

    [Fact]
    public async Task Saving_a_foreign_format_asks_and_cancel_writes_nothing()
    {
        var document = await SavedAs("conti.xlsx");
        _formatPrompt.Answer = SaveFormatChoice.Cancel;

        await Service().SaveAsync(document, TestContext.Current.CancellationToken);

        Assert.Equal([document.Path!], _formatPrompt.Asked);
        Assert.Equal("vecchio", await File.ReadAllTextAsync(document.Path!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Round410_a_save_that_replaces_characters_shows_the_loss_before_writing_and_leaves_the_document_modified()
    {
        var document = await SavedAs("conti.csv");
        ((Probe)document.Model!).Losses = [Diagnostic.Warning("CSV007", "Characters are written as '?'.").With("2", "windows-1252").Destructive()];

        await Service().SaveAsync(document, TestContext.Current.CancellationToken);

        Assert.Contains(Assert.Single(_formatPrompt.Reports).Losses, loss => loss.DestroysContent);
        Assert.True(document.IsModified);
    }

    [Fact]
    public async Task Choosing_the_native_format_on_save_offers_an_ods_name()
    {
        var document = await SavedAs("conti.xlsx");
        _formatPrompt.Answer = SaveFormatChoice.UseNative;

        await Service().SaveAsync(document, TestContext.Current.CancellationToken);

        Assert.Equal("conti.ods", _dialogs.Suggested);
    }

    [Fact]
    public async Task Save_as_and_save_a_copy_default_to_the_current_format()
    {
        var document = await SavedAs("conti.xlsx");
        var service = Service();

        await service.SaveAsAsync(document, TestContext.Current.CancellationToken);
        Assert.Equal("conti.xlsx", _dialogs.Suggested);
        Assert.Equal("XLSX", _dialogs.Filters[0].Name);

        await service.SaveCopyAsync(document, TestContext.Current.CancellationToken);
        Assert.Equal("conti.xlsx", _dialogs.Suggested);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_write_protected_file_is_left_alone_and_leads_to_save_as(bool unattended)
    {
        var document = await SavedAs("protetto.ods");
        var original = document.Path!;
        File.SetAttributes(original, File.GetAttributes(original) | FileAttributes.ReadOnly);
        _dialogs.Target = Path.Combine(_folder, "copia.ods");
        try
        {
            using (unattended ? _unattended.Begin(new Dictionary<string, string>()) : null)
                await Service().SaveAsync(document, TestContext.Current.CancellationToken);

            Assert.Equal("vecchio", await File.ReadAllTextAsync(original, TestContext.Current.CancellationToken));
            Assert.Equal(unattended ? original : _dialogs.Target, document.Path);
            Assert.Equal(!unattended, File.Exists(_dialogs.Target));
            Assert.Contains(_history.Entries, entry => entry.Notification.Severity == NotificationSeverity.Warning && entry.Notification.Message == "protected");
        }
        finally
        {
            File.SetAttributes(original, File.GetAttributes(original) & ~FileAttributes.ReadOnly);
        }
    }

    [Fact]
    public async Task Saving_to_the_path_of_another_open_document_is_refused()
    {
        var other = await SavedAs("altro.ods");
        _workspace.Open(other);
        var document = Untitled("conti");

        Assert.False(await Service().SaveToAsync(document, other.Path!, TestContext.Current.CancellationToken));
        Assert.Equal("vecchio", await File.ReadAllTextAsync(other.Path!, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Round406_save_a_copy_writes_the_copy_name_and_leaves_the_open_document_named_as_before()
    {
        var original = Path.Combine(_folder, "originale.ods");
        _dialogs.Target = Path.Combine(_folder, "copia.ods");
        var document = Untitled("originale");
        document.RestoreLocation(original);
        var model = (Probe)document.Model!;
        model.StampedName = "originale.ods";

        Assert.True(await Service().SaveCopyAsync(document, TestContext.Current.CancellationToken));

        Assert.Equal("copia.ods", model.WrittenName);
        Assert.Equal("originale.ods", model.StampedName);
    }

    private async Task<(ProbeService Service, OpenDocument Document, string Path)> Opened(string name)
    {
        var path = Path.Combine(_folder, name);
        await File.WriteAllTextAsync(path, "dati", TestContext.Current.CancellationToken);
        var service = Service();
        await service.OpenAsync(path, TestContext.Current.CancellationToken);
        return (service, Assert.Single(_workspace.Documents), path);
    }

    [Fact]
    public async Task Round418_the_stamp_follows_our_own_saves_and_sees_the_changes_of_others()
    {
        var stamps = new FileStamps();
        var (service, document, path) = await Opened("timbro.ods");
        Assert.False(await stamps.ChangedAsync(path, document.Stamp!, TestContext.Current.CancellationToken));

        ((Probe)document.Model!).Text = "nostro";
        await service.SaveAsync(document, TestContext.Current.CancellationToken);
        Assert.False(await stamps.ChangedAsync(path, document.Stamp!, TestContext.Current.CancellationToken));

        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(2));
        Assert.False(await stamps.ChangedAsync(path, document.Stamp!, TestContext.Current.CancellationToken));

        await File.WriteAllTextAsync(path, "altrui", TestContext.Current.CancellationToken);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(4));
        Assert.True(await stamps.ChangedAsync(path, document.Stamp!, TestContext.Current.CancellationToken));

        File.Delete(path);
        Assert.False(await stamps.ChangedAsync(path, document.Stamp!, TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData(SaveConflictAnswer.Cancel)]
    [InlineData(SaveConflictAnswer.SaveElsewhere)]
    [InlineData(SaveConflictAnswer.Reload)]
    [InlineData(SaveConflictAnswer.Proceed)]
    public async Task Round418_a_conflict_is_settled_as_answered(SaveConflictAnswer answer)
    {
        var (service, document, path) = await Opened("conflitto.ods");
        ((Probe)document.Model!).Text = "nostro";
        document.MarkModified();
        await File.WriteAllTextAsync(path, "altrui", TestContext.Current.CancellationToken);
        _dialogs.Target = Path.Combine(_folder, "copia.ods");
        _conflicts.Answer = (_, target) => target == path ? answer : SaveConflictAnswer.Proceed;

        await service.SaveAsync(document, TestContext.Current.CancellationToken);

        Assert.Equal(answer == SaveConflictAnswer.Proceed ? "nostro" : "altrui", await File.ReadAllTextAsync(path, TestContext.Current.CancellationToken));
        Assert.Equal(answer == SaveConflictAnswer.SaveElsewhere, File.Exists(_dialogs.Target));
        var open = Assert.Single(_workspace.Documents);
        Assert.Equal(answer == SaveConflictAnswer.Reload, !ReferenceEquals(open, document));
        Assert.Equal(answer == SaveConflictAnswer.Reload ? "altrui" : "nostro", ((Probe)open.Model!).Text);
        Assert.Equal(answer == SaveConflictAnswer.Cancel, open.IsModified);
    }

    private sealed class HeldBy(ShareClaim? holder) : IDocumentLocks
    {
        private bool _accepted;

        public void Start()
        {
        }

        public ShareClaim? Obstacle(OpenDocument document, string path) => _accepted ? null : holder;

        public void Accept(OpenDocument document, string path, ShareClaim accepted) => _accepted = true;

        public void ReleaseAll()
        {
        }
    }

    private sealed class Answering(object? answer) : IDialogService
    {
        public List<string> Titles { get; } = [];

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default)
        {
            Titles.Add(options.TitleKey);
            return Task.FromResult((TResult?)answer);
        }

        public Task ShowAsync(Avalonia.Controls.Control content, DialogOptions options, CancellationToken ct = default) => Task.CompletedTask;

        public void Close(object? result)
        {
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Round418_the_guard_asks_once_per_holder_and_refuses_for_an_agent(bool unattended)
    {
        var (_, document, path) = await Opened("occupato.ods");
        var texts = new FakeTextCatalog();
        var dialogs = new Answering(SaveConflictAnswer.Proceed);
        var guard = new SaveConflictGuard(new HeldBy(new ShareClaim("Mario", "PC", DateTimeOffset.Now)), new FileStamps(), dialogs, _unattended,
            new StatusBarService(TimeProvider.System, _notifications, _history), new LockHolderTexts(texts), new RuntimeHostSystem(), texts);
        await File.WriteAllTextAsync(path, "cambiato", TestContext.Current.CancellationToken);

        using (unattended ? _unattended.Begin(new Dictionary<string, string>()) : null)
        {
            var answer = await guard.AskAsync(document, path, TestContext.Current.CancellationToken);
            Assert.Equal(unattended ? SaveConflictAnswer.Cancel : SaveConflictAnswer.Proceed, answer);
        }

        Assert.Equal(unattended ? [] : ["save.held.heading", "save.changed.heading"], dialogs.Titles);
        if (!unattended) Assert.Equal(SaveConflictAnswer.Proceed, await guard.AskEditAsync(document, TestContext.Current.CancellationToken));
    }
}
