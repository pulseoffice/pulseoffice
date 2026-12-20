using PulseOffice.Localization;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Spelling;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioLanguageStatus
{
    StatusSegment Segment { get; }

    void Update();
}

public sealed class FolioLanguageStatus : IFolioLanguageStatus
{
    public const string SegmentId = "folio.language";

    private readonly IFolioLanguages _languages;
    private readonly IDictionaryLanguageNames _names;
    private readonly ITextCatalog _texts;
    private readonly IStatusBarService _status;
    private readonly FolioWindowWatch _windows;

    public FolioLanguageStatus(IActiveFolioContext context, IStatusBarService status, IFolioLanguages languages, IDictionaryLanguageNames names, ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(context);
        _status = status ?? throw new ArgumentNullException(nameof(status));
        _languages = languages ?? throw new ArgumentNullException(nameof(languages));
        _names = names ?? throw new ArgumentNullException(nameof(names));
        _texts = texts ?? throw new ArgumentNullException(nameof(texts));
        Segment = status.Register(SegmentId, StatusSegmentKind.Contextual, PulseOffice.Foundation.Modules.ModuleKind.Documents);
        Segment.CommandId = "folio.language.selection";
        _windows = new FolioWindowWatch(context, Write, outsideHistory: false);
        texts.LanguageChanged += (_, _) => Update();
        _windows.Refresh();
    }

    public StatusSegment Segment { get; }

    public void Update() => _windows.Refresh();

    private void Write(FolioWindowTarget window)
    {
        using var writing = _status.WritingFor(window.Owner is { } owner ? Avalonia.Controls.TopLevel.GetTopLevel(owner) : null);
        if (window.Target?.Editor is not { } editor)
        {
            Segment.IsVisible = false;
            return;
        }
        var tag = editor.ContentOf(editor.Caret.ParagraphId) is { } content
            ? _languages.At(editor.Document, content, editor.Caret.Offset)
            : editor.Document.Language;
        Segment.Text = string.IsNullOrEmpty(tag) || tag == FolioLanguages.NoProofing ? _texts["folio.language.none"] : _names.For(tag).Name;
        Segment.Tooltip = _texts["folio.language.status.tip"];
        Segment.AccessibleName = _texts.Format("folio.language.status.name", Segment.Text);
        Segment.IsVisible = true;
    }
}
