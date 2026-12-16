using PulseOffice.Documents.Editing;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioWordStatus
{
    StatusSegment Segment { get; }

    void Update();
}

public sealed class FolioWordStatus : IFolioWordStatus
{
    public const string SegmentId = "folio.words";

    private readonly IActiveFolioContext _context;
    private readonly IDocumentStatisticsCounter _statistics;
    private readonly IFolioWordTally _tally;
    private readonly ITextCatalog _texts;
    private FolioEditor? _watched;

    public FolioWordStatus(IActiveFolioContext context, IStatusBarService status, IDocumentStatisticsCounter statistics, IFolioWordTally tally, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(status);
        _context = context;
        _statistics = statistics;
        _tally = tally;
        _texts = texts;
        Segment = status.Register(SegmentId, StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Documents);
        Segment.CommandId = "folio.tools.wordCount";
        context.Changed += (_, _) => Watch();
        texts.LanguageChanged += (_, _) => Update();
        Watch();
    }

    public StatusSegment Segment { get; }

    public void Update()
    {
        Segment.Tooltip = _texts["folio.words.tooltip"];
        Segment.AccessibleName = _texts["folio.words.tooltip"];
        if (_context.Target?.Editor is not { } editor)
        {
            Segment.IsVisible = false;
            return;
        }
        var story = editor.Services.Order.StoryOf(editor.Document, editor.Caret.ParagraphId);
        var whole = _tally.Words(editor.Document, story);
        Segment.IsVisible = true;
        Segment.Text = editor.HasSelection
            ? _texts.Format("folio.words.selected", _statistics.Count(editor.SelectedText().Split('\n')).Words, whole)
            : _texts.Format("folio.words.total", whole);
    }

    private void Watch()
    {
        var editor = _context.Target?.Editor;
        if (!ReferenceEquals(editor, _watched))
        {
            if (_watched is not null) _watched.Changed -= OnEditorChanged;
            _watched = editor;
            if (editor is not null) editor.Changed += OnEditorChanged;
        }
        Update();
    }

    private void OnEditorChanged(object? sender, EventArgs e) => Update();
}
