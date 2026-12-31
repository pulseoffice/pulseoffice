using PulseOffice.UI.Icons;
using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.UI;
using PulseOffice.UI.Commands;

namespace PulseOffice.Desktop.Composition;

public sealed class ShellComposition(IServiceProvider services)
{
    private readonly IServiceProvider _services = services;

    public CommandRegistry Compose()
    {
        var registry = Start();
        foreach (var stage in Stages) stage.Register(registry);
        return registry;
    }

    public IReadOnlyList<(Startup.StartupStep Step, Action<CommandRegistry> Register)> Stages =>
    [
        (Startup.StartupStep.ShellCommands, RegisterShell),
        (Startup.StartupStep.FolioCommands, RegisterFolio),
        (Startup.StartupStep.DeckCommands, RegisterDeck),
        (Startup.StartupStep.LedgerCommands, RegisterLedgerAndPanels),
    ];

    public CommandRegistry Start()
    {
        var registry = _services.GetRequiredService<CommandRegistry>();
        registry.Use(CommandSurface.Menu, PulseMenuLayout.Build());
        registry.Use(CommandSurface.Ribbon, PulseRibbonLayout.Build());
        registry.Use(CommandSurface.ContextMenu, PulseContextLayout.Build());
        return registry;
    }

    private void RegisterShell(CommandRegistry registry)
    {
        registry.RegisterRange(_services.GetRequiredService<ShellCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellHistoryCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellInterfaceCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellWindowCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellAutoCorrectCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellDictionaryCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellPrintCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellDocumentCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellPasswordCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellSendCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellRemoteCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellSignatureCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellFormCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellFontCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellMacroRecorderCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellSessionCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ShellTemplateCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<ILedgerAreaCommands>().Prepared(_services.GetRequiredService<LedgerCommands>().GetCommands()));
    }

    private void RegisterFolio(CommandRegistry registry)
    {
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioEditCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioZoomCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioDialogCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioListCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioStyleCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioSectionCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioReviewCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioEditingExceptionCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioExportCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioMailMergeCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioLabelCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Scripting.FolioMacroCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioMasterCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioToolCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioViewCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioClipboardCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioBreakCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioNavigationCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioTextToolCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioShapeCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioShapeColourCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioSendCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioCellCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioAccessibilityCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioAutoTextCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioDrawCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioSpellingCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioTitlePageCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioCharacterCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioParagraphCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioRibbonCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioInsertCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioPageCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioFindCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioTableCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioObjectCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioObjectInsertCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioImageCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioChartCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioContentControlCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioFieldCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioObjectLinkCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioIndexCommands>().GetCommands());
    }

    private void RegisterDeck(CommandRegistry registry)
    {
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckEditCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckFieldCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckCharacterCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckFormatCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckRibbonCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckTextDialogCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckTextFrameCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckZoomCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckSlideSetupCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.ObjectDialogs.DeckObjectDialogCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckInsertCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckConnectorCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckSlideCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckNavigationCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckFormControlCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckDrawCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckImageCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckClipboardCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckFindCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckSpellingCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckViewCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckArrangeCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckMergeCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckReplaceFontsCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckActionButtonCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.Remote.DeckRemoteCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckAnimatedImageCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckMediaCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckMediaPlaybackCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckLinkCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckFormFieldCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckFontworkCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckMotionCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckMotionTimingCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckStyleCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckPanelCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckExtraInsertCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.Themes.DeckThemeCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.Design.DeckLayoutCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckMasterCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckConvertCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckObjectCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckExportCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckTableCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckToolCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckMacroCommands>().GetCommands());
        registry.RegisterRange(_services.GetRequiredService<PulseOffice.Presentations.UI.DeckFormCommands>().GetCommands());
    }

    private void RegisterLedgerAndPanels(CommandRegistry registry)
    {
        var areas = _services.GetRequiredService<ILedgerAreaCommands>();
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerPrintCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerCompareCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerWorkbookLinkCommands>().GetCommands()));
        registry.RegisterRange(_services.GetRequiredService<ShellScannerCommands>().GetCommands());
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerWebCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerObjectFileCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerRedactionCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerPanelCommands>().GetCommands()));

        var panel = _services.GetRequiredService<PulseOffice.UI.Controls.ISidePanelHost>();

        var styleSources = _services.GetRequiredService<PulseOffice.Shell.StylePanels.ModuleStylesSource>();
        styleSources.Register(ModuleKind.Sheets, new Sheets.UI.LedgerStylesSource(
            _services.GetRequiredService<Sheets.UI.IActiveSheetContext>(),
            _services.GetRequiredService<LedgerStyleCommands>(),
            _services.GetRequiredService<ITextCatalog>()));
        styleSources.Register(ModuleKind.Presentations, new PulseOffice.Presentations.UI.DeckStylesSource(
            _services.GetRequiredService<PulseOffice.Presentations.UI.IActiveDeckContext>(),
            _services.GetRequiredService<PulseOffice.Presentations.UI.DeckStyleCommands>(),
            _services.GetRequiredService<ITextCatalog>()));
        styleSources.Register(ModuleKind.Documents, _services.GetRequiredService<PulseOffice.Documents.UI.StyleCatalog.FolioStylesSource>());
        var navigatorSources = _services.GetRequiredService<PulseOffice.Shell.Navigation.ModuleNavigatorSource>();
        navigatorSources.Register(ModuleKind.Documents, _services.GetRequiredService<PulseOffice.Documents.UI.Editing.FolioNavigatorSource>());
        navigatorSources.Register(ModuleKind.Presentations, _services.GetRequiredService<PulseOffice.Presentations.UI.DeckNavigatorSource>());
        navigatorSources.Register(ModuleKind.Sheets, _services.GetRequiredService<Sheets.UI.LedgerNavigatorSource>());
        panel.Register(new PulseOffice.UI.Controls.SidePanelPage("navigator", () => new PulseOffice.UI.Controls.Navigation.NavigatorPanel(
            navigatorSources, _services.GetRequiredService<IIconCatalog>(), _services.GetRequiredService<ITextCatalog>())));
        var formatSources = _services.GetRequiredService<PulseOffice.Shell.Formatting.IModuleFormatSources>();
        formatSources.Register(ModuleKind.Documents, _services.GetRequiredService<PulseOffice.Documents.UI.ObjectFormatting.FolioFormatSource>());
        formatSources.Register(ModuleKind.Sheets, _services.GetRequiredService<Sheets.UI.ObjectFormatting.LedgerFormatSource>());
        formatSources.Register(ModuleKind.Presentations, _services.GetRequiredService<PulseOffice.Presentations.UI.ObjectFormatting.DeckFormatSource>());
        panel.Register(new PulseOffice.UI.Controls.SidePanelPage(PulseOffice.UI.Controls.Formatting.FormatPanel.PageKey, () => new PulseOffice.UI.Controls.Formatting.FormatPanel(
            new PulseOffice.UI.Controls.Formatting.FormatPanelServices(
                _services.GetRequiredService<PulseOffice.UI.Controls.Formatting.IFormatSelection>(),
                [.. _services.GetServices<PulseOffice.UI.Controls.Formatting.IFormatSectionProvider>()],
                _services.GetRequiredService<PulseOffice.UI.Controls.Formatting.IFormatEditRounds>(),
                _services.GetRequiredService<PulseOffice.UI.Controls.Formatting.IFormatPanelRequests>(),
                _services.GetRequiredService<ITextCatalog>()))));
        var findSources = _services.GetRequiredService<PulseOffice.Shell.Navigation.ModuleFindPanelSource>();
        findSources.Register(ModuleKind.Documents, () => _services.GetRequiredService<PulseOffice.Documents.UI.Commands.FolioFindCommands>().PanelSource());
        findSources.Register(ModuleKind.Sheets, () => _services.GetRequiredService<Sheets.UI.LedgerEditDataCommands>().PanelSource());
        findSources.Register(ModuleKind.Presentations, () => _services.GetRequiredService<PulseOffice.Presentations.UI.DeckFindCommands>().PanelSource());
        var reviewSources = _services.GetRequiredService<PulseOffice.Shell.Navigation.ModuleReviewSource>();
        reviewSources.Register(ModuleKind.Documents, _services.GetRequiredService<PulseOffice.Documents.UI.Editing.FolioReviewSource>());
        reviewSources.Register(ModuleKind.Sheets, _services.GetRequiredService<Sheets.UI.LedgerReviewSource>());
        reviewSources.Register(ModuleKind.Presentations, _services.GetRequiredService<PulseOffice.Presentations.UI.DeckReviewSource>());
        panel.Register(new PulseOffice.UI.Controls.SidePanelPage("review", () => new PulseOffice.UI.Controls.Review.ReviewPanel(
            reviewSources, _services.GetRequiredService<IIconCatalog>(), _services.GetRequiredService<ITextCatalog>(),
            requests: _services.GetRequiredService<PulseOffice.UI.Controls.Review.IReviewPanelRequests>(),
            mentions: _services.GetRequiredService<PulseOffice.UI.Controls.Review.IMentionPickers>().Create())));
        _services.GetRequiredService<ITextReviewEditWatch>().Start();
        panel.Register(new PulseOffice.UI.Controls.SidePanelPage(PulseOffice.UI.Controls.Spelling.TextReviewSession.PageKey, () => new PulseOffice.UI.Controls.Spelling.TextReviewPanel(
            _services.GetRequiredService<PulseOffice.UI.Controls.Spelling.ITextReviewSession>(), _services.GetRequiredService<ITextCatalog>(), _services.GetRequiredService<IIconCatalog>(),
            openDictionaries: () => OpenDictionaries(registry))));
        panel.Register(new PulseOffice.UI.Controls.SidePanelPage(PulseOffice.UI.Controls.History.HistoryPanel.PageKey, () => new PulseOffice.UI.Controls.History.HistoryPanel(
            _services.GetRequiredService<PulseOffice.UI.Controls.History.IHistoryTimeline>(), _services.GetRequiredService<ITextCatalog>(),
            _services.GetRequiredService<PulseOffice.UI.Controls.History.IHistoryStepNames>(),
            timelines: _services.GetRequiredService<PulseOffice.UI.Controls.History.IHistoryTimelines>())));
        panel.Register(new PulseOffice.UI.Controls.SidePanelPage("styles", () => new PulseOffice.UI.Controls.StylePanels.StylesPanel(
            styleSources, new PulseOffice.UI.Controls.StylePanels.StylesPanelServices(
                _services.GetRequiredService<PulseOffice.UI.Controls.StylePanels.IStyleRecents>(),
                _services.GetRequiredService<IIconCatalog>(),
                _services.GetRequiredService<ITextCatalog>())
            {
                Fonts = _services.GetService<PulseOffice.UI.Controls.Fonts.IDisplayFonts>(),
            })));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerPivotCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerPivotLevelCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<Sheets.UI.Slicers.LedgerSlicerCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerStructureCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerSheetCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerDataCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerExternalDataCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerMergeCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerImageCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerShapeMergeCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerImageCommands>().GetDialogCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerFillCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerFillCommands>().GetDialogCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerPasteCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerSelectionCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerFilterCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerFormatDialogCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerConditionCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerRibbonCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerFunctionCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerTextCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerScriptCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerNameCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerAccessibilityCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerViewCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerCalculationCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerCellShiftCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerSheetToolsCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerSheetToolsCommands>().GetDialogCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerInsertCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerInsertCommands>().GetDialogCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerDataDialogCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerSparklineCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerFormCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerFormDialogCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerDrawCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerSpellingCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerSignatureCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerMiscCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerSheetExtraCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerDocumentExtraCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerGalleryCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerFinalCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerSelectionExtraCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerTailCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerPartialCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerDatabaseRangeCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerTableResizeCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerTableInsertCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerTableDesignCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerObjectCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerObjectCommands>().GetDialogCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerLinkCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerChangeCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerChangeCommands>().GetDialogCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerMacroCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerShellViewCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerZoomCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerCommentCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerAnalysisCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerToolCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerFlashFillCommands>().GetCommands()));
        registry.RegisterRange(areas.Prepared(_services.GetRequiredService<LedgerStyleCommands>().GetCommands()));
        registry.RegisterRange(_services.GetRequiredService<ObjectNudgeCommandSets>().GetCommands());
    }

    private void OpenDictionaries(CommandRegistry registry)
    {
        if (registry.Find(new CommandId("shell.tools.dictionaries")) is not { } command) return;
        _ = _services.GetRequiredService<PulseOffice.Shell.CommandExecutor>().ExecuteAsync(command, _services.GetRequiredService<PulseOffice.Shell.IDocumentWorkspace>().Context);
    }
}
