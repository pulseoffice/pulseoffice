using PulseOffice.Documents.Blocks;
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

    private readonly IDocumentStatisticsCounter _statistics;
    private readonly IFolioWordTally _tally;
    private readonly ITextCatalog _texts;
    private readonly IStatusBarService _status;
    private readonly FolioWindowWatch _windows;
    private readonly IBlockTree _tree;

    public FolioWordStatus(IActiveFolioContext context, IStatusBarService status, IDocumentStatisticsCounter statistics, IFolioWordTally tally, ITextCatalog texts, IBlockTree tree)
    {
        _tree = tree;
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(status);
        _status = status;
        _statistics = statistics;
        _tally = tally;
        _texts = texts;
        Segment = status.Register(SegmentId, StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Documents);
        Segment.CommandId = "folio.tools.wordCount";
        _windows = new FolioWindowWatch(context, Write, outsideHistory: false);
        texts.LanguageChanged += (_, _) => Update();
        _windows.Refresh();
    }

    public StatusSegment Segment { get; }

    public void Update() => _windows.Refresh();

    private void Write(FolioWindowTarget window)
    {
        using var writing = _status.WritingFor(window.Owner is { } owner ? Avalonia.Controls.TopLevel.GetTopLevel(owner) : null);
        Segment.Tooltip = _texts["folio.words.tooltip"];
        Segment.AccessibleName = _texts["folio.words.tooltip"];
        if (window.Target?.Editor is not { } editor)
        {
            Segment.IsVisible = false;
            return;
        }
        var whole = _tally.Words(editor.Document, [.. _tree.Paragraphs(editor.Document.Body)]);
        Segment.IsVisible = true;
        Segment.Text = editor.HasSelection
            ? _texts.Format("folio.words.selected", _statistics.Count(editor.SelectedText().Split('\n')).Words, whole)
            : _texts.Format("folio.words.total", whole);
    }
}
