using Avalonia.Media;
using PulseOffice.Foundation.Loading;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Loading;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell;

public interface IDocumentLoadIndicator
{
    IDocumentLoadSession Begin(string name, CancellationToken ct);

    IDocumentOpenSession BeginOpen(ModuleKind module, string name, CancellationToken ct);

    IDocumentOpenSession BeginOpen(ModuleKind module, string name, string? path, CancellationToken ct) => BeginOpen(module, name, ct);
}

public interface IDocumentOpenSession : IDocumentLoadSession
{
    OpenDocument Placeholder { get; }

    void Present(OpenDocument document);
}

public interface IDocumentLoadSession : IProgress<DocumentLoadProgress>, IDisposable
{
    CancellationToken Token { get; }

    DocumentLoadProgress Current { get; }

    IProgress<double> Stage(DocumentLoadStage stage);
}

public interface IDocumentLoadingSurface
{
    Avalonia.Controls.Control View { get; }

    void Show(string stage, double progress);

    event EventHandler? CancelRequested;
}

public interface IDocumentLoadingSurfaces
{
    IDocumentLoadingSurface Create(ModuleKind module, string name);
}

public sealed class DocumentLoadingSurfaces(ITextCatalog texts) : IDocumentLoadingSurfaces
{
    public IDocumentLoadingSurface Create(ModuleKind module, string name) =>
        new Surface(new DocumentLoadingView(name, texts["status.activity.cancel"],
            Color.Parse(module == ModuleKind.Shell ? DesignTokens.ShellAccent : ModuleIdentity.For(module).AccentHex)));

    private sealed class Surface : IDocumentLoadingSurface
    {
        private readonly DocumentLoadingView _view;

        public Surface(DocumentLoadingView view)
        {
            _view = view;
            _view.CancelRequested += (_, _) => CancelRequested?.Invoke(this, EventArgs.Empty);
        }

        public Avalonia.Controls.Control View => _view;

        public void Show(string stage, double progress)
        {
            if (Avalonia.Threading.Dispatcher.UIThread.CheckAccess()) _view.Show(stage, progress);
            else Avalonia.Threading.Dispatcher.UIThread.Post(() => _view.Show(stage, progress));
        }

        public event EventHandler? CancelRequested;
    }
}

public interface IDocumentLoadStageWeights
{
    (double Start, double End) RangeOf(DocumentLoadStage stage);
}

public sealed class DocumentLoadStageWeights : IDocumentLoadStageWeights
{
    public (double Start, double End) RangeOf(DocumentLoadStage stage) => stage switch
    {
        DocumentLoadStage.Reading => (0, 0.15),
        DocumentLoadStage.Parsing => (0.15, 0.75),
        DocumentLoadStage.Preparing => (0.75, 0.95),
        _ => (0.95, 1),
    };
}

public abstract class DocumentLoadSession : IDocumentLoadSession
{
    private const double Step = 0.01;

    private readonly ITextCatalog _texts;
    private readonly IDocumentLoadStageWeights _weights;
    private readonly SynchronizationContext? _owner = SynchronizationContext.Current;
    private double _shownProgress = -1;
    private DocumentLoadStage? _shownStage;

    protected DocumentLoadSession(ITextCatalog texts, IDocumentLoadStageWeights weights, string name, CancellationToken ct)
    {
        _texts = texts;
        _weights = weights;
        Name = name;
        Cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
    }

    protected string Name { get; }

    protected ITextCatalog Texts => _texts;

    protected CancellationTokenSource Cancellation { get; }

    public CancellationToken Token => Cancellation.Token;

    public DocumentLoadProgress Current { get; private set; } = new(DocumentLoadStage.Reading, 0);

    public IProgress<double> Stage(DocumentLoadStage stage)
    {
        Report(new DocumentLoadProgress(stage, DocumentLoadProgress.Unknown));
        return new StageProgress(this, stage);
    }

    public void Report(DocumentLoadProgress value)
    {
        if (_owner is null || _owner == SynchronizationContext.Current) Accept(value);
        else _owner.Post(_ => Accept(value), null);
    }

    private void Accept(DocumentLoadProgress value)
    {
        if (value.Stage < Current.Stage) return;
        Current = value;
        var (start, end) = _weights.RangeOf(value.Stage);
        var overall = value.IsKnown ? start + (end - start) * Math.Clamp(value.Fraction, 0, 1) : start;
        var stageChanged = _shownStage != value.Stage;
        if (!stageChanged && overall - _shownProgress < Step && overall < 1) return;
        _shownStage = value.Stage;
        _shownProgress = overall;
        Show(_texts[StageKey(value.Stage)], overall, stageChanged);
    }

    protected abstract void Show(string stage, double overall, bool stageChanged);

    private static string StageKey(DocumentLoadStage stage) => stage switch
    {
        DocumentLoadStage.Reading => "status.opening.reading",
        DocumentLoadStage.Parsing => "status.opening.parsing",
        DocumentLoadStage.Preparing => "status.opening.preparing",
        _ => "status.opening.presenting",
    };

    public void Dispose()
    {
        End();
        Cancellation.Dispose();
        GC.SuppressFinalize(this);
    }

    protected abstract void End();

    private sealed class StageProgress(DocumentLoadSession session, DocumentLoadStage stage) : IProgress<double>
    {
        public void Report(double value) => session.Report(new DocumentLoadProgress(stage, value));
    }
}

public sealed class StatusBarDocumentLoadSession : DocumentLoadSession
{
    private readonly IStatusBarService _status;
    private readonly BackgroundActivity _activity;

    public StatusBarDocumentLoadSession(IStatusBarService status, ITextCatalog texts, IDocumentLoadStageWeights weights, string name, CancellationToken ct)
        : base(texts, weights, name, ct)
    {
        _status = status;
        _activity = status.BeginActivity(texts.Format("status.opening", name), Cancellation, texts["status.activity.cancel"]);
        _activity.Progress = 0;
    }

    protected override void Show(string stage, double overall, bool stageChanged)
    {
        if (stageChanged) _activity.Description = Texts.Format("status.opening.stage", Name, stage);
        _activity.Progress = overall;
    }

    protected override void End() => _status.EndActivity(_activity);
}

public sealed class PlaceholderDocumentLoadSession : DocumentLoadSession, IDocumentOpenSession
{
    private readonly IDocumentWorkspace _workspace;
    private readonly IDocumentLoadingSurface _surface;
    private bool _presented;

    public PlaceholderDocumentLoadSession(
        IDocumentWorkspace workspace, IDocumentLoadingSurfaces surfaces, ITextCatalog texts, IDocumentLoadStageWeights weights,
        ModuleKind module, string name, CancellationToken ct, string? path = null)
        : base(texts, weights, name, ct)
    {
        _workspace = workspace;
        _surface = surfaces.Create(module, name);
        _surface.CancelRequested += (_, _) => CancelLoad();
        Placeholder = new OpenDocument(module, Path.GetFileNameWithoutExtension(name), _surface.View, new PulseOffice.Document.Commands.UndoStack()) { IsLoading = true, LoadingPath = path };
        _workspace.DocumentClosed += OnClosed;
        _workspace.Open(Placeholder);
    }

    public OpenDocument Placeholder { get; }


    public void Present(OpenDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        _presented = true;
        _workspace.DocumentClosed -= OnClosed;
        _workspace.Replace(Placeholder, document);
    }

    protected override void Show(string stage, double overall, bool stageChanged) => _surface.Show(stage, overall);

    private void OnClosed(object? sender, OpenDocument document)
    {
        if (ReferenceEquals(document, Placeholder)) CancelLoad();
    }

    private void CancelLoad()
    {
        if (_presented || Cancellation.IsCancellationRequested) return;
        Cancellation.Cancel();
    }

    protected override void End()
    {
        _workspace.DocumentClosed -= OnClosed;
        if (!_presented) _workspace.Close(Placeholder);
    }
}

public sealed class WorkspaceDocumentLoadIndicator(
    IStatusBarService status, IDocumentWorkspace workspace, IDocumentLoadingSurfaces surfaces, ITextCatalog texts, IDocumentLoadStageWeights weights)
    : IDocumentLoadIndicator
{
    public IDocumentLoadSession Begin(string name, CancellationToken ct) =>
        new StatusBarDocumentLoadSession(status, texts, weights, name, ct);

    public IDocumentOpenSession BeginOpen(ModuleKind module, string name, CancellationToken ct) =>
        new PlaceholderDocumentLoadSession(workspace, surfaces, texts, weights, module, name, ct);

    public IDocumentOpenSession BeginOpen(ModuleKind module, string name, string? path, CancellationToken ct) =>
        new PlaceholderDocumentLoadSession(workspace, surfaces, texts, weights, module, name, ct, path);
}
