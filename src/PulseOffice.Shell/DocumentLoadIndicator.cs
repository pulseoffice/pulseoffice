using PulseOffice.Foundation.Loading;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public interface IDocumentLoadIndicator
{
    IDocumentLoadSession Begin(string name, CancellationToken ct);
}

public interface IDocumentLoadSession : IProgress<DocumentLoadProgress>, IDisposable
{
    CancellationToken Token { get; }

    DocumentLoadProgress Current { get; }

    IProgress<double> Stage(DocumentLoadStage stage);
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

public sealed class StatusBarDocumentLoadIndicator(IStatusBarService status, ITextCatalog texts, IDocumentLoadStageWeights weights)
    : IDocumentLoadIndicator
{
    public IDocumentLoadSession Begin(string name, CancellationToken ct) => new Session(status, texts, weights, name, ct);

    private sealed class Session : IDocumentLoadSession
    {
        private const double Step = 0.01;

        private readonly IStatusBarService _status;
        private readonly ITextCatalog _texts;
        private readonly IDocumentLoadStageWeights _weights;
        private readonly string _name;
        private readonly CancellationTokenSource _cancellation;
        private readonly BackgroundActivity _activity;
        private readonly SynchronizationContext? _owner = SynchronizationContext.Current;
        private DocumentLoadStage? _shownStage;

        public Session(IStatusBarService status, ITextCatalog texts, IDocumentLoadStageWeights weights, string name, CancellationToken ct)
        {
            _status = status;
            _texts = texts;
            _weights = weights;
            _name = name;
            _cancellation = CancellationTokenSource.CreateLinkedTokenSource(ct);
            _activity = status.BeginActivity(texts.Format("status.opening", name), _cancellation, texts["status.activity.cancel"]);
            _activity.Progress = 0;
        }

        public CancellationToken Token => _cancellation.Token;

        public DocumentLoadProgress Current { get; private set; } = new(DocumentLoadStage.Reading, 0);

        public IProgress<double> Stage(DocumentLoadStage stage)
        {
            Report(new DocumentLoadProgress(stage, DocumentLoadProgress.Unknown));
            return new StageProgress(this, stage);
        }

        public void Report(DocumentLoadProgress value)
        {
            if (_owner is null || _owner == SynchronizationContext.Current) Show(value);
            else _owner.Post(_ => Show(value), null);
        }

        private void Show(DocumentLoadProgress value)
        {
            if (value.Stage < Current.Stage) return;
            Current = value;
            var (start, end) = _weights.RangeOf(value.Stage);
            var overall = value.IsKnown ? start + (end - start) * Math.Clamp(value.Fraction, 0, 1) : start;
            if (_shownStage != value.Stage)
            {
                _shownStage = value.Stage;
                _activity.Description = _texts.Format("status.opening.stage", _name, _texts[StageKey(value.Stage)]);
            }
            if (overall - _activity.Progress >= Step || overall >= 1) _activity.Progress = overall;
        }

        private static string StageKey(DocumentLoadStage stage) => stage switch
        {
            DocumentLoadStage.Reading => "status.opening.reading",
            DocumentLoadStage.Parsing => "status.opening.parsing",
            DocumentLoadStage.Preparing => "status.opening.preparing",
            _ => "status.opening.presenting",
        };

        public void Dispose()
        {
            _status.EndActivity(_activity);
            _cancellation.Dispose();
        }

        private sealed class StageProgress(Session session, DocumentLoadStage stage) : IProgress<double>
        {
            public void Report(double value) => session.Report(new DocumentLoadProgress(stage, value));
        }
    }
}
