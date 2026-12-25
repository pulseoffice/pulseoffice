using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Presentations.UI;

public interface IDeckDocumentFactory
{
    OpenDocument CreateEmpty();

    OpenDocument CreateFrom(Presentation deck, string title);
}

public sealed class DeckDocumentFactory(
    ISlideFactory slides,
    INewDocumentNames names,
    IMasterFactory masters,
    INewMasters newMasters,
    IThemeCatalog themes,
    IAnimationScheduler scheduler,
    IDrawingObjectRenderer objectRenderer,
    ITextCatalog texts,
    IContextMenuFactory contextMenus,
    IActiveDeckContext deckContext,
    IDeckConnectors connectors,
    IDeckDrawingState drawing,
    PulseOffice.UI.Controls.Objects.IRasterImageFiles images,
    ICanvasContextChooser contextChooser,
    PulseOffice.Text.Spelling.IAutoCorrect autoCorrect,
    PulseOffice.Text.Spelling.IAutoCorrectSettings autoCorrectSettings,
    IDeckSpelling spelling,
    PulseOffice.Text.Spelling.IAutoSpellSettings autoSpell,
    PulseOffice.Text.Spelling.IUserDictionary userWords,
    PulseOffice.UI.Controls.Forms.IFormDesignMode design,
    PulseOffice.Document.Forms.IFormControlInteraction forms,
    PulseOffice.Document.Forms.IOptionGroups optionGroups,
    Rendering.ITextFrameFitting fitting,
    Rendering.ISlideTableFrames tableFrames,
    PulseOffice.UI.Controls.Text.Editing.InlineEditingServices editing,
    IRibbonStateNotifier ribbonState,
    ObjectDialogs.IDeckObjectEditing objectEditing,
    PulseOffice.Text.Spelling.Dictionaries.IDictionaryChanges dictionaryChanges,
    PulseOffice.Text.Rich.IRichTextFormatter formatter,
    PulseOffice.UI.Controls.Zoom.IZoomLadder zoomLadder,
    PulseOffice.Text.Rich.IRichTextInsertion richInsertion,
    ISlideGroupEditing groupEditing,
    Motion.IDeckMotionEditors motionEditors,
    PulseOffice.Drawing.Assets.IImageExtents extents,
    IInterfaceCulture culture,
    IDeckLinkTips linkTips,
    PulseOffice.UI.Controls.Shapes.IObjectNudgeKeys nudges,
    PulseOffice.UI.Controls.Search.ITextFindHighlights findHighlights,
    IDeckPaneSizes paneSizes,
    IDocumentWorkspace workspace,
    Themes.IThemeNames themeNames,
    PulseOffice.UI.Controls.Formatting.IChartPartFocus? chartParts = null,
    PulseOffice.UI.Commands.IGuardedEdits? guardedEdits = null,
    PulseOffice.UI.Controls.Text.ITextBoxPrimarySelection? primarySelection = null,
    PulseOffice.UI.Controls.Forms.IFormControlFieldEditor? fieldEditor = null,
    PulseOffice.Document.Forms.IFormFocusOrder? focusOrder = null,
    PulseOffice.UI.Controls.Review.ICommentInPlace? commentInPlace = null,
    PulseOffice.UI.Controls.Spelling.ISpellingMenu? spellingMenu = null,
    ICommandRecorder? recorder = null,
    IDeckPosterFill? posters = null,
    IDeckFileInsertion? fileInsertion = null,
    IAnimationPainting? painting = null,
    IMotionPaths? motionPaths = null) : IDeckDocumentFactory, IDocumentViewSource
{
    public PulseOffice.Foundation.Modules.ModuleKind Module => PulseOffice.Foundation.Modules.ModuleKind.Presentations;

    public OpenDocument? CreateSecondView(OpenDocument document, string title)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrEmpty(title);
        if (document.Model is not Presentation deck) return null;
        OpenDocument? open = null;
        var view = CreateView(deck, document.History, () => open?.IsReadOnly == true);
        open = document.CreateWindow(view, title);
        open.Changed += (_, _) => view.ApplyReadOnly();
        return open;
    }


    public OpenDocument CreateEmpty()
    {
        var deck = new DeckBlankPresentation(slides, newMasters, themes, themeNames).Create();
        return Build(deck, names.Next(ModuleIdentity.Presentations.BrandName));
    }

    public OpenDocument CreateFrom(Presentation deck, string title) =>
        Build(deck, System.IO.Path.GetFileNameWithoutExtension(title));

    private OpenDocument Build(Presentation deck, string title)
    {
        if (string.IsNullOrEmpty(deck.TextLanguage))
            deck.DefaultLanguages = deck.DefaultLanguages with { Western = culture.Culture.Name };
        var history = new UndoStack();
        OpenDocument? document = null;
        var view = CreateView(deck, history, () => document?.IsReadOnly == true);

        document = new OpenDocument(ModuleKind.Presentations, title, view, history)
        {
            Model = deck,
        };
        document.Changed += (_, _) => view.ApplyReadOnly();

        return document;
    }

    private DeckView CreateView(Presentation deck, UndoStack history, Func<bool> readOnly)
    {
        var actions = new DeckActions(deck, history, slides, texts, readOnly, optionGroups: optionGroups, fitting: fitting, groupEditing: groupEditing, tableFrames: tableFrames);
        var renderer = new SlideRenderer(objectRenderer, texts);
        var view = new DeckView(deck, actions, renderer, masters, scheduler, texts, contextMenus, deckContext, connectors, drawing, images, contextChooser, autoCorrect, autoCorrectSettings, spelling, autoSpell, userWords, design, forms, editing, formatter, zoomLadder, nudges: nudges, extents: extents, linkTips: linkTips, paneSizes: paneSizes, guardedEdits: guardedEdits, painting: painting, motionPaths: motionPaths)
        {
            RibbonState = ribbonState,
            FieldEditor = fieldEditor,
            FocusOrder = focusOrder,
            CommentInPlace = commentInPlace,
            SpellingMenu = spellingMenu,
            ObjectEditing = objectEditing,
            FileInsertion = fileInsertion,
            ChartParts = chartParts,
            DictionaryChanges = dictionaryChanges,
            RichInsertion = richInsertion,
            MotionEditors = motionEditors,
            FindHighlights = findHighlights,
            Workspace = workspace,
            PrimarySelection = primarySelection,
            Recorder = recorder,
        };
        if (posters is not null)
            Avalonia.Threading.Dispatcher.UIThread.Post(() => _ = posters.FillAsync(deck), Avalonia.Threading.DispatcherPriority.Background);
        return view;
    }
}

public sealed class DeckBlankPresentation(ISlideFactory slides, INewMasters masters, IThemeCatalog themes, Themes.IThemeNames themeNames) : IBlankDocumentModel<Presentation>
{
    public Presentation Create()
    {
        var theme = themes.Default;
        var master = masters.Create(theme, SlideSize.Widescreen) with { Name = themeNames.Display(theme) };
        var deck = new Presentation { Theme = theme, Master = master };
        deck.AddExisting(slides.Create(deck.NextId(), master, SlideLayout.TitleSlide));
        return deck;
    }
}
