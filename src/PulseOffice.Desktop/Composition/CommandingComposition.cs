using PulseOffice.Formats.Intake;
using PulseOffice.Documents;
using PulseOffice.Foundation.Pages;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using PulseOffice.Diagnostics;
using PulseOffice.Platform;
using PulseOffice.Remote;
using PulseOffice.Remote.Cloud;
using PulseOffice.Sheets;
using PulseOffice.Settings;
using PulseOffice.Foundation.Windowing;
using PulseOffice.Shell;
using PulseOffice.Shell.Surfaces;
using PulseOffice.Sheets.Engine.Evaluation.Functions;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Formats;
using PulseOffice.Formats.Odf;
using PulseOffice.Formats.OpenXml;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Formats.Pdf;
using PulseOffice.Printing;
using PulseOffice.Sheets.Pivot;
using PulseOffice.Document.Forms;
using PulseOffice.Security;
using PulseOffice.Text.Scripts;
using PulseOffice.Text.Spelling;
using PulseOffice.Text.Spelling.Hunspell;
using PulseOffice.Sheets.UI;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shortcuts;
using PulseOffice.UI.Theming;
using PulseOffice.UI.Controls.Forms;
using PulseOffice.Text.Rich;
using Avalonia;

namespace PulseOffice.Desktop.Composition;

internal static class CommandingComposition
{
    public static IServiceCollection AddCommanding(this IServiceCollection services, IUserDataPaths paths)
    {
        services.AddSingleton<LanguageCoordinator>();
        services.AddSingleton<IRecentDocuments>(provider => new RecentDocuments(
            provider.GetRequiredService<ILoggerFactory>().CreateLogger<RecentDocuments>(), paths.Configuration("recent.json"),
            () => (int)Math.Clamp(provider.GetRequiredService<ISettingsService>().Get<long>(ShellSettingKeys.RecentDocuments), 0L, 100L)));

        services.AddSingleton<IWindowPlacementStore>(provider => new WindowPlacementStore(
            provider.GetRequiredService<ILoggerFactory>().CreateLogger<WindowPlacementStore>(), paths.Configuration("window-pixels.json")));

        services.AddKeyedSingleton<IWindowPlacementStore>(WindowPlacementStoreKeys.TornOff, (provider, _) => new WindowPlacementStore(
            provider.GetRequiredService<ILoggerFactory>().CreateLogger<WindowPlacementStore>(), paths.Configuration("window-pixels-torn-off.json")));
        services.AddSingleton<ITornOffWindowSizing, TornOffWindowSizing>();
        services.AddSingleton<IPlacementPolicy, PlacementPolicy>();
        services.AddSingleton<IPlacementPixelMapper, PlacementPixelMapper>();
        services.AddSingleton<WindowPlacementCoordinator>();
        services.AddSingleton<PulseOffice.UI.Commands.Shortcuts.IDefaultGestureChoice>(provider =>
            provider.GetRequiredService<PulseOffice.Platform.IHostSystem>().IsMacOS
                ? new PulseOffice.UI.Commands.Shortcuts.MacDefaultGestureChoice()
                : new PulseOffice.UI.Commands.Shortcuts.PcDefaultGestureChoice());
        services.AddSingleton<CommandRegistry>();
        services.AddSingleton<ICommandEffectChecks, CommandEffectChecks>();
        services.AddSingleton<IGuardedEdits, GuardedEdits>();
        services.AddSingleton<PulseOffice.UI.Controls.Services.IDialogResultAdmission, PulseOffice.Shell.WorkspaceDialogAdmission>();
        services.AddSingleton<CommandExecutor>();
        services.AddSingleton<RibbonProjection>(provider => new RibbonProjection(
            provider.GetRequiredService<CommandRegistry>(), provider.GetRequiredService<IRibbonDisplayMap>(),
            provider.GetRequiredService<IRibbonContextualTabs>()));
        services.AddSingleton<IRibbonContextualTabs>(_ => PulseContextualTabs.Build());
        services.AddSingleton<IRibbonDisplayMap>(_ => PulseRibbonDisplays.Displays());
        services.AddSingleton<IRibbonPaletteBuilder, RibbonPaletteBuilder>();
        services.AddSingleton<IRibbonReductionPlanner, RibbonReductionPlanner>();
        services.AddSingleton<IRibbonStripLayout, RibbonStripLayout>();
        services.AddSingleton<IRibbonBandLayout, RibbonBandLayout>();
        services.AddSingleton<PulseOffice.UI.Controls.IColorDialog, PulseOffice.UI.Controls.ColorDialog>();
        services.AddSingleton<PulseOffice.Charts.IChartFamilyCatalog, PulseOffice.Charts.ChartFamilyCatalog>();
        services.AddSingleton<PulseOffice.Charts.IChartRecommender>(_ => new PulseOffice.Charts.ChartRecommender());
        services.AddSingleton(provider => new PulseOffice.UI.Controls.Charts.ChartRenderer(provider.GetRequiredService<ITextCatalog>()));
        services.AddSingleton<PulseOffice.UI.Controls.Charts.IChartSampleData, PulseOffice.UI.Controls.Charts.ChartSampleData>();
        services.AddSingleton<PulseOffice.UI.Controls.Charts.IChartTypeTiles, PulseOffice.UI.Controls.Charts.ChartTypeTiles>();
        services.AddSingleton<PulseOffice.UI.Controls.Charts.IChartPicker, PulseOffice.UI.Controls.Charts.ChartPicker>();
        services.AddSingleton<PulseOffice.UI.Controls.Charts.IEmbeddedChartPrompt, PulseOffice.UI.Controls.Charts.EmbeddedChartPrompt>();
        services.AddSingleton<PulseOffice.UI.Controls.Charts.IChartDataText, PulseOffice.UI.Controls.Charts.ChartDataText>();
        services.AddSingleton<PulseOffice.UI.Controls.Charts.IChartDataEditor>(provider => new PulseOffice.UI.Controls.Charts.ChartDataEditor(
            provider.GetRequiredService<PulseOffice.UI.Controls.Services.IDialogService>(), provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Charts.IChartDataText>(), provider.GetRequiredService<PulseOffice.UI.Controls.Charts.ChartRenderer>(),
            provider.GetService<PulseOffice.UI.Controls.Services.ISystemClipboardText>()));
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IPackagedFilePrompt, PulseOffice.UI.Controls.Objects.PackagedFilePrompt>();
        services.AddSingleton<PulseOffice.Drawing.Assets.IRasterMediaTypes, PulseOffice.Drawing.Assets.RasterMediaTypes>();
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IRasterImageOperations, PulseOffice.UI.Controls.Objects.RasterImageOperations>();
        services.TryAddSingleton<PulseOffice.Drawing.Assets.Filters.IPixelFilterCatalog, PulseOffice.Drawing.Assets.Filters.PixelFilterCatalog>();
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IImageContourTracer, PulseOffice.UI.Controls.Objects.ImageContourTracer>();
        services.AddSingleton<PulseOffice.Charts.IChartSettingsMapper, PulseOffice.Charts.ChartSettingsMapper>();
        services.AddSingleton<PulseOffice.UI.Controls.Charts.IInlineChartData, PulseOffice.UI.Controls.Charts.InlineChartData>();
        services.AddSingleton<PulseOffice.Sheets.Engine.Operations.IChartSeriesNames, PulseOffice.Sheets.UI.LocalizedSeriesNames>();
        services.AddSingleton<PulseOffice.Sheets.Engine.Operations.IChartDataExtractor>(provider =>
            new PulseOffice.Sheets.Engine.Operations.ChartDataExtractor(provider.GetRequiredService<PulseOffice.Sheets.Engine.Operations.IChartSeriesNames>(),
                new PulseOffice.Sheets.Engine.Operations.PresentedChartCellText(provider.GetRequiredService<ICellPresenter>()),
                provider.GetRequiredService<PulseOffice.Sheets.Addressing.ISelectionWorkArea>()));
        services.AddSingleton<PulseOffice.UI.Controls.Services.IRibbonStateNotifier, PulseOffice.UI.Controls.Services.RibbonStateNotifier>();
        services.AddSingleton<PulseOffice.UI.Controls.Services.IRibbonMemory>(_ => new PulseOffice.UI.Controls.Services.RibbonMemory(paths.Configuration("ribbon.json")));
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.MenuSlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.ColorSplitSlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.FontFamilySlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.NumberBoxSlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.SplitGallerySlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.HistoryListSlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.BandGallerySlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.ChoiceSlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.BorderGallerySlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.TableGridSlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory, PulseOffice.UI.Controls.Ribbon.CommandSlotFactory>();
        services.AddSingleton<PulseOffice.UI.Controls.Ribbon.IRibbonSlotCatalog>(provider =>
            new PulseOffice.UI.Controls.Ribbon.RibbonSlotCatalog(
                [.. provider.GetServices<PulseOffice.UI.Controls.Ribbon.IRibbonSlotFactory>()]));
        services.AddSingleton(provider => new PulseOffice.UI.Controls.Ribbon.RibbonServices(
            provider.GetRequiredService<IIconCatalog>(),
            provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
            provider.GetService<PulseOffice.UI.Controls.Fonts.IFontPickerFactory>(),
            provider.GetRequiredService<IRibbonStripLayout>(),
            provider.GetRequiredService<IRibbonReductionPlanner>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Ribbon.IRibbonSlotCatalog>(),
            [.. provider.GetServices<PulseOffice.UI.Controls.Ribbon.IRibbonThumbnailPainter>()],
            provider.GetService<PulseOffice.UI.Controls.Fonts.IDisplayFonts>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.IFlyoutDismissal>()));
        services.AddSingleton<PulseOffice.UI.Controls.IFlyoutDismissal, PulseOffice.UI.Controls.FlyoutDismissal>();
        services.AddTransient<PulseOffice.UI.Controls.IAnchoredPanelPopup, PulseOffice.UI.Controls.AnchoredPanelPopup>();
        services.AddSingleton<IMenuPlanner>(_ => new MenuPlanner(alwaysFolded: ["menu.file.new", "menu.file.remote", "menu.file.export", "menu.file.send", "menu.tools.forms"]));
        services.AddSingleton<CommandSurfaceFactory>();
        services.AddSingleton<IContextMenuFactory>(s => s.GetRequiredService<CommandSurfaceFactory>());
        services.TryAddSingleton<IContextMenuKey, ContextMenuKey>();
        services.TryAddSingleton<PulseOffice.UI.Controls.Services.IContextMenuKeyRouting, PulseOffice.UI.Controls.Services.ContextMenuKeyRouting>();
        services.TryAddSingleton<PulseOffice.UI.Controls.Services.IInterfaceArrowKeys, PulseOffice.UI.Controls.Services.InterfaceArrowKeys>();
        services.AddSingleton<ShellCommands>();
        services.AddSingleton<ShellHistoryCommands>();
        services.AddSingleton<PulseOffice.UI.Controls.History.IHistoryStepNames, PulseOffice.UI.Controls.History.HistoryStepNames>();
        services.AddSingleton<PulseOffice.UI.Controls.History.IHistoryTimeline, PulseOffice.Shell.WorkspaceHistoryTimeline>();
        services.AddSingleton<PulseOffice.UI.Controls.History.IHistoryTimelines, PulseOffice.Shell.WindowHistoryTimelines>();
        services.AddSingleton<ShellInterfaceCommands>();
        services.AddSingleton<ShellWindowCommands>();
        services.AddSingleton<IDocumentWindows, DocumentWindows>();
        services.AddSingleton<ShellPrintCommands>();
        services.AddSingleton<IDocumentPrintFlow>(provider => provider.GetRequiredService<ShellPrintCommands>());
        services.TryAddSingleton<PulseOffice.Document.Metadata.ICustomPropertyValueText, PulseOffice.Document.Metadata.CustomPropertyValueText>();
        services.TryAddSingleton<PulseOffice.Localization.IInterfaceCulture>(provider => new PulseOffice.Localization.InterfaceCulture(provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>()));
        services.AddSingleton<ShellDocumentCommands>();
        services.AddSingleton<ShellPasswordCommands>();
        services.AddSingleton<IDocumentCopyWriter, DocumentCopyWriter>();
        services.AddSingleton<ShellSendCommands>();
        services.AddSingleton<ShellRemoteCommands>();
        services.AddSingleton<ShellSignatureCommands>();
        services.AddSingleton<ShellFormCommands>();
        services.AddSingleton<ShellMacroRecorderCommands>();
        services.AddSingleton<IWorkSessionStore>(provider => new JsonWorkSessionStore(
            paths.Configuration("sessions.json"), provider.GetRequiredService<ILoggerFactory>().CreateLogger<JsonWorkSessionStore>()));
        services.AddSingleton<IOpenDocumentPaths, WindowOpenDocumentPaths>();
        services.AddSingleton<IRunMarker>(provider => new FileRunMarker(
            paths.Configuration("running.marker"), provider.GetRequiredService<ILoggerFactory>().CreateLogger<FileRunMarker>(),
            new PulseOffice.Platform.MachineSession(provider.GetRequiredService<PulseOffice.Platform.IHostSystem>()).Identifier));
        services.AddSingleton<TerminationSignals>();
        services.AddSingleton<UncleanExitNotice>();
        services.AddSingleton<IRecentFileProbe, RecentFileProbe>();
        services.AddSingleton<IWorkSessionPrompts, WorkSessionPrompts>();
        services.AddSingleton<IWorkSessionRecorder, LiveWorkSessionRecorder>();
        services.AddSingleton<IDocumentWindowPlacement>(provider => new DocumentWindowPlacement(provider.GetRequiredService<IShellWindowHost>));
        services.AddSingleton<WorkSessionCoordinator>();
        services.AddSingleton<IWorkSessions>(provider => provider.GetRequiredService<WorkSessionCoordinator>());
        services.AddSingleton<IQuitListener>(provider => provider.GetRequiredService<WorkSessionCoordinator>());
        services.AddSingleton<ShellSessionCommands>();
        services.AddSingleton<PulseOffice.Shell.IScriptableCommandPolicy, PulseOffice.Shell.ScriptableCommandPolicy>();
        services.AddSingleton<PulseOffice.Shell.INewDocumentNames, PulseOffice.Shell.NewDocumentNames>();
        services.AddSingleton<PulseOffice.Shell.IRecordedPlace, PulseOffice.Sheets.UI.Scripting.LedgerRecordedPlace>();
        services.AddSingleton<PulseOffice.Shell.IRecordedPlace, PulseOffice.Documents.UI.Scripting.FolioRecordedPlace>();
        services.AddSingleton<PulseOffice.Shell.IRecordedPlace, PulseOffice.Presentations.UI.Scripting.DeckRecordedPlace>();
        services.AddSingleton<PulseOffice.Shell.ICommandRecorder, PulseOffice.Shell.CommandRecorder>();
        services.AddSingleton<PulseOffice.Shell.IMacroScriptWriter, PulseOffice.Shell.JavaScriptMacroWriter>();
        services.AddSingleton<PulseOffice.Scripting.Editor.Facades.IScriptCommands, ScriptCommands>();
        services.AddSingleton<ShellTemplateCommands>();
        services.AddSingleton<PulseOffice.Shell.IPrintPreferences>(provider => new PulseOffice.Shell.JsonPrintPreferences(
            paths.Configuration("printing.json"), provider.GetRequiredService<ILoggerFactory>().CreateLogger<PulseOffice.Shell.JsonPrintPreferences>()));
        services.AddSingleton<PulseOffice.Shell.IDocumentOperationsCatalog, PulseOffice.Shell.DocumentOperationsCatalog>();
        services.AddSingleton<PulseOffice.Shell.IDocumentOperations, LedgerDocumentOperations>();
        services.AddSingleton<PulseOffice.Shell.IDocumentOperations, PulseOffice.Presentations.UI.DeckDocumentOperations>();
        services.TryAddSingleton<PulseOffice.Printing.ITextWrapper, PulseOffice.Printing.TextWrapper>();
        services.AddSingleton<PulseOffice.Presentations.UI.IDeckPublisher, PulseOffice.Presentations.UI.DeckPublisher>();
        services.AddSingleton<DocumentWorkspace>();
        services.AddSingleton<IDocumentWorkspace, FocusedDocumentWorkspace>();

        return services;
    }
}
