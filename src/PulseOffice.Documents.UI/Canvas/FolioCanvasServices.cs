using PulseOffice.Foundation.Zoom;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Layout.Queries;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.UI.Controls.Text.Rich;

namespace PulseOffice.Documents.UI.Canvas;

public sealed record FolioCanvasServices(
    IPageDesk Desk,
    IPageRenderer Renderer,
    IPageSurfaceFactory Surfaces,
    ILayoutQueries Queries,
    ILineOffsets Geometry,
    IParagraphOrder Order,
    IFolioProofing Proofing,
    SpellingWaves Waves,
    IFolioObjectHits Objects,
    PulseOffice.Drawing.Shapes.IObjectManipulator Manipulator,
    IFolioObjectMover Mover,
    IFolioViewMarks Marks,
    IFolioChangeBars Bars,
    IFolioCommentMargin Comments,
    Scripting.IFolioFormEvents FormEvents,
    IFolioViewLayout ViewLayout,
    PulseOffice.Documents.Layout.Flow.IContinuousLayout Continuous,
    IFolioLineNumberMarks Lines,
    IFolioSpotlight Spotlight,
    IFolioFieldNames FieldNames,
    PulseOffice.Localization.ITextCatalog Texts,
    IFolioDrawingTools Tools,
    PulseOffice.Drawing.Freeform.IPathAuthoring Authoring,
    Commands.IFolioContentControls ContentControls,
    Editing.IFolioObjectEditing ObjectEditing,
    PulseOffice.UI.Controls.Shapes.IAdjustHandleChrome Adjusting,
    Editing.IFolioObjectLinks ObjectLinks,
    Editing.IFolioLinkTips LinkTips,
    Editing.IFolioFindHighlights Found,
    IFolioRegionTags RegionTags,
    PulseOffice.Platform.ISelectionClipboard Primary,
    Editing.IFolioCommentInPlace CommentInPlace,
    PulseOffice.Documents.Protection.IEditingExceptions? Exceptions = null)
{
    public PulseOffice.Documents.Objects.IGroupMemberText GroupText { get; init; } = new PulseOffice.Documents.Objects.GroupMemberText();

    public PulseOffice.Drawing.Shapes.IObjectSnapping Snapping { get; init; } = new PulseOffice.Drawing.Shapes.ObjectSnapping();

    public ILayoutReadOnlyText ReadOnlyText { get; init; } = new LayoutReadOnlyText();

    public IFolioPendingLayoutNotice PendingLayout { get; init; } = new FolioPendingLayoutNotice(Texts);

    public PulseOffice.UI.Controls.Shapes.IObjectFrameChrome Frame { get; init; } =
        new PulseOffice.UI.Controls.Shapes.ObjectFrameChrome(Manipulator, new PulseOffice.UI.Controls.Shapes.FrameStyles().Dashed);
}
