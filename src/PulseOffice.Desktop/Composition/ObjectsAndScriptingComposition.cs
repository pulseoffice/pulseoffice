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

internal static class ObjectsAndScriptingComposition
{
    public static IServiceCollection AddObjectsAndScripting(this IServiceCollection services)
    {
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IChosenFileReader, PulseOffice.UI.Controls.Objects.ChosenFileReader>();
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IRasterImageFiles, PulseOffice.UI.Controls.Objects.RasterImageFiles>();
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IPictureCompression, PulseOffice.UI.Controls.Objects.PictureCompression>();
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IBitmapPixels, PulseOffice.UI.Controls.Objects.BitmapPixels>();
        services.TryAddSingleton<PulseOffice.Drawing.Assets.IImageExtents, PulseOffice.Drawing.Assets.ImageExtents>();
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IRasterRecolor, PulseOffice.UI.Controls.Objects.RasterRecolor>();
        services.AddSingleton<ISheetImageInsertion, SheetImageInsertion>();
        services.AddSingleton<IScannerServiceProvider, ScannerServiceProvider>();
        services.AddSingleton<ShellScannerCommands>();
        services.AddSingleton<IShellLaunch, SystemShellLaunch>();
        services.AddSingleton<IShellOpener, ShellOpener>();
        services.AddSingleton<PulseOffice.UI.Controls.Opening.IReportedOpening, PulseOffice.UI.Controls.Opening.ReportedOpening>();
        services.AddSingleton<PulseOffice.Platform.ITemporaryFiles, PulseOffice.Platform.TemporaryFiles>();
        services.AddSingleton<PulseOffice.UI.Controls.Objects.IExternalEditWatcher, PulseOffice.UI.Controls.Objects.ExternalEditWatcher>();
        services.AddSingleton(provider => new Formats.Interchange.HtmlSpreadsheetWriter(
            provider.GetRequiredService<Sheets.Formatting.ICellPresenter>()));
        services.AddSingleton<LedgerWebCommands>();
        services.AddSingleton<LedgerObjectFileCommands>();
        services.AddSingleton<PulseOffice.UI.Embedding.IPackagedPreviewSource, PulseOffice.Sheets.UI.Exchange.SheetPreviewSource>();
        services.AddSingleton<PulseOffice.UI.Embedding.IPackagedPreviewSource, PulseOffice.Presentations.UI.Exchange.SlidePreviewSource>();
        services.AddSingleton<PulseOffice.UI.Embedding.IPackagedPreviewSource, PulseOffice.Documents.UI.Exchange.TextPreviewSource>();
        services.AddSingleton<PulseOffice.UI.Embedding.IPackagedObjectUpdate, PulseOffice.UI.Embedding.PackagedObjectUpdate>();
        services.AddSingleton<PulseOffice.Text.Redaction.ITextRedactor, PulseOffice.Text.Redaction.TextRedactor>();
        services.AddSingleton<PulseOffice.UI.Controls.Prompts.IRedactionPrompt, PulseOffice.UI.Controls.Prompts.RedactionPrompt>();
        services.AddSingleton<PulseOffice.UI.Controls.Prompts.IZoomPrompt, PulseOffice.UI.Controls.Prompts.ZoomPrompt>();
        services.AddSingleton<PulseOffice.UI.Controls.Prompts.IProtectionPasswordFields, PulseOffice.UI.Controls.Prompts.ProtectionPasswordFields>();
        services.AddSingleton<PulseOffice.UI.Controls.Zoom.IZoomChoice, PulseOffice.UI.Controls.Zoom.ZoomChoice>();
        services.AddSingleton<PulseOffice.Drawing.Assets.IQrVersionTable, PulseOffice.Drawing.Assets.QrVersionTable>();
        services.AddSingleton<PulseOffice.Drawing.Assets.IQrReedSolomon, PulseOffice.Drawing.Assets.QrReedSolomon>();
        services.AddSingleton<PulseOffice.Drawing.Assets.IQrPenalty, PulseOffice.Drawing.Assets.QrPenalty>();
        services.AddSingleton<PulseOffice.Drawing.Assets.IQrEncoder>(provider => new PulseOffice.Drawing.Assets.QrEncoder(
            provider.GetRequiredService<PulseOffice.Drawing.Assets.IQrVersionTable>(),
            provider.GetRequiredService<PulseOffice.Drawing.Assets.IQrReedSolomon>(),
            provider.GetRequiredService<PulseOffice.Drawing.Assets.IQrPenalty>()));
        services.AddSingleton<PulseOffice.UI.Controls.Prompts.IQrCodePrompt, PulseOffice.UI.Controls.Prompts.QrCodePrompt>();
        services.AddSingleton<PulseOffice.UI.Controls.Prompts.ITextConversionPrompt, PulseOffice.UI.Controls.Prompts.TextConversionPrompt>();
        services.AddSingleton<ISheetRedaction, SheetRedaction>();
        services.TryAddSingleton<IRecoveryOwnership, ProcessRecoveryOwnership>();
        services.AddSingleton<ISharingLockFile, SharingLockFile>();
        services.AddSingleton<PulseOffice.Platform.IHiddenFiles, PulseOffice.Platform.HiddenFiles>();
        services.AddSingleton<IOfficeOwnerNames, OfficeOwnerNames>();
        services.AddSingleton<IOwnerFileFormat, OwnerFileFormat>();
        services.AddSingleton<IOfficeOwnerFile, OfficeOwnerFile>();
        services.AddSingleton<IDocumentSharing, FileDocumentSharing>();
        services.AddSingleton<ILockHolderTexts, LockHolderTexts>();
        services.AddSingleton<IDocumentLocks, DocumentLocks>();
        services.AddSingleton<IFileStamps, FileStamps>();
        services.AddSingleton<ISaveConflictGuard, SaveConflictGuard>();
        services.AddSingleton<LedgerRedactionCommands>();
        services.AddSingleton<LedgerPanelCommands>();
        services.AddSingleton<Scripting.IScriptOutput, Scripting.ScriptOutput>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IScriptApiSection, PulseOffice.Scripting.Editor.ShellScriptApi>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IScriptApiSection, SheetScriptApi>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IScriptApiProvider, PulseOffice.Scripting.Editor.ScriptApiProvider>();
        services.AddSingleton<PulseOffice.Scripting.Editor.Facades.IScriptClipboardOperations, PulseOffice.Scripting.Editor.Facades.ScriptClipboardOperations>();
        services.AddSingleton<PulseOffice.Scripting.Editor.Facades.IScriptDispatcher>(provider =>
            new PulseOffice.Scripting.Editor.Facades.CancellableScriptDispatcher(
                new PulseOffice.Scripting.Editor.Facades.ReadOnlyGuardedDispatcher(
                    new PulseOffice.Scripting.Editor.Facades.UiThreadScriptDispatcher(),
                    () => provider.GetRequiredService<IDocumentWorkspace>().Active?.IsReadOnly == true),
                provider.GetRequiredService<PulseOffice.Scripting.IScriptExecutionPermissions>()));
        services.AddSingleton<Sheets.UI.Scripting.LedgerScriptHost>();
        services.AddSingleton<Sheets.UI.Scripting.ISheetScriptDispatcher>(provider => new Sheets.UI.Scripting.SheetScriptDispatcher(
            provider.GetRequiredService<PulseOffice.Scripting.Editor.Facades.IScriptDispatcher>(),
            provider.GetRequiredService<Sheets.UI.IActiveSheetContext>()));
        services.TryAddSingleton<PulseOffice.Scripting.IScriptExecutionPermissions, PulseOffice.Scripting.ScriptExecutionPermissions>();
        services.TryAddSingleton<PulseOffice.Scripting.IScriptValueText, PulseOffice.Scripting.ScriptValueText>();
        services.TryAddSingleton<PulseOffice.Scripting.IScriptFileReader, PulseOffice.Scripting.ScriptFileReader>();
        services.TryAddSingleton<PulseOffice.Scripting.IScriptInsertableFiles, PulseOffice.Scripting.ScriptInsertableFiles>();
        services.TryAddSingleton<PulseOffice.Charts.IDelimitedChartData, PulseOffice.Charts.DelimitedChartData>();
        services.AddSingleton<PulseOffice.Scripting.IMacroFingerprints, PulseOffice.Scripting.Sha256MacroFingerprints>();
        services.AddSingleton<PulseOffice.Scripting.IMacroWriteGrants>(provider => new PulseOffice.Scripting.FileMacroWriteGrants(
            provider.GetRequiredService<IUserDataPaths>().Configuration("macro-file-permissions.json"),
            provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PulseOffice.Scripting.FileMacroWriteGrants>>()));
        services.AddSingleton<PulseOffice.Scripting.IMacroPermissionPolicy, PulseOffice.Scripting.MacroPermissionPolicy>();
        services.TryAddSingleton<PulseOffice.Scripting.IMacroFileFolder>(provider => new PulseOffice.Scripting.MacroFileFolder(provider.GetRequiredService<PulseOffice.Platform.IHostSystem>()));
        services.TryAddSingleton<PulseOffice.Scripting.ScriptFilesFacade>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IMacroWriteConfirmation, PulseOffice.Scripting.Editor.MacroWriteConfirmation>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IMacroWriteAccess, PulseOffice.Scripting.Editor.MacroWriteAccess>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IGuardedMacroRuns, PulseOffice.Scripting.Editor.GuardedMacroRuns>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IBoundMacroNotices, PulseOffice.Scripting.Editor.BoundMacroNotices>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IMacroEditorSessions, PulseOffice.Scripting.Editor.MacroEditorSessions>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IMacroEditorLauncher, PulseOffice.Scripting.Editor.MacroEditorLauncher>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IDocumentMacroLauncher, PulseOffice.Scripting.Editor.DocumentMacroLauncher>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IModuleMacroRunTarget, Sheets.UI.Scripting.LedgerMacroRunTarget>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IModuleMacroRunTarget, Documents.UI.Scripting.FolioMacroRunTarget>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IModuleMacroRunTarget, Presentations.UI.Scripting.DeckMacroRunTarget>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IMacroCommandIds, PulseOffice.Scripting.Editor.MacroCommandIds>();
        services.AddSingleton<PulseOffice.UI.Commands.Shortcuts.IShortcutTargetSource>(provider => new PulseOffice.Scripting.Editor.MacroShortcutTargets(
            provider.GetServices<PulseOffice.Scripting.Editor.IModuleMacroRunTarget>,
            provider.GetRequiredService<PulseOffice.Scripting.Editor.IDocumentMacroLauncher>,
            provider.GetRequiredService<PulseOffice.Scripting.Editor.IMacroCommandIds>()));
        services.AddSingleton<PulseOffice.Scripting.Editor.IMacroShortcuts, PulseOffice.Scripting.Editor.MacroShortcuts>();
        services.AddSingleton<PulseOffice.Scripting.Editor.IMacroPaletteEntries, PulseOffice.Scripting.Editor.MacroPaletteEntries>();
        services.AddSingleton<PulseOffice.Shell.IDocumentPaletteEntries, MacroDocumentPaletteEntries>();
        services.AddSingleton<Sheets.UI.Scripting.DocumentFacade>();
        services.AddSingleton<Sheets.UI.Scripting.IScriptReferences, Sheets.UI.Scripting.ScriptReferences>();
        services.AddSingleton<Sheets.UI.Scripting.IScriptColors, Sheets.UI.Scripting.ScriptColors>();
        services.AddSingleton<Sheets.IArrayFormulaParts, Sheets.ArrayFormulaParts>();
        services.AddSingleton<Sheets.UI.Scripting.IScriptProtection, Sheets.UI.Scripting.ScriptProtection>();
        services.AddSingleton<Sheets.UI.Scripting.SheetFacade>();
        services.AddSingleton<Sheets.UI.Scripting.PivotFacade>();
        services.AddSingleton<Sheets.UI.Scripting.SlicerFacade>();
        services.AddSingleton<Sheets.UI.Scripting.PrintFacade>();
        services.AddSingleton<Sheets.UI.Scripting.FormatRuleFacade>();
        services.AddSingleton<Sheets.UI.Scripting.IScriptSheetEdits, Sheets.UI.Scripting.ScriptSheetEdits>();
        services.AddSingleton<Sheets.UI.Scripting.ValidationFacade>();
        services.AddSingleton<Sheets.UI.Scripting.FilterFacade>();
        services.AddSingleton<Sheets.UI.Scripting.ScenarioFacade>();
        services.AddSingleton<Sheets.UI.Scripting.SolverFacade>();
        services.AddSingleton<Sheets.UI.Scripting.BookFacade>();
        services.AddSingleton<Sheets.UI.Scripting.CellsFacade>();
        services.AddSingleton<Sheets.UI.Scripting.ObjectsFacade>();
        services.AddSingleton<Sheets.UI.Scripting.CommentsFacade>();
        services.AddSingleton<PulseOffice.Scripting.IScriptValueFormatter, PulseOffice.Scripting.MeasurementScriptFormatter>();
        services.AddSingleton<PulseOffice.Scripting.IScriptValueFormatter, Sheets.UI.Scripting.LedgerScriptFormatter>();
        services.TryAddSingleton<PulseOffice.Scripting.IScriptModelDescription, PulseOffice.Scripting.ScriptModelDescription>();
        services.AddSingleton<Sheets.UI.Scripting.IScriptGlobals, Sheets.UI.Scripting.ScriptGlobals>();
        services.AddSingleton<PulseOffice.Scripting.IModuleScriptGlobals>(provider => provider.GetRequiredService<Sheets.UI.Scripting.IScriptGlobals>());
        services.AddSingleton<Scripting.Editor.IScriptDocumentation, Scripting.Editor.ScriptDocumentation>();

        return services;
    }
}
