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
using PulseOffice.Formats.Interchange.Text;

namespace PulseOffice.Desktop.Composition;

internal static class DocumentFormatsComposition
{
    public static IServiceCollection AddDocumentFormats(this IServiceCollection services)
    {
        services.AddDocumentIntake();
        services.AddSingleton<ISpreadsheetReader, OdsSpreadsheetReader>();
        services.AddSingleton<PulseOffice.Formats.ISvgSanitizer, PulseOffice.Formats.SvgSanitizer>();
        services.AddSingleton<PulseOffice.Drawing.Assets.IVectorRasterizer, PulseOffice.Formats.Rasterizing.SkiaVectorRasterizer>();
        services.AddSingleton<PulseOffice.Drawing.Shapes.IShapeBooleans, PulseOffice.Formats.Rasterizing.SkiaShapeBooleans>();
        services.AddSingleton<PulseOffice.Drawing.Shapes.IShapeMerging, PulseOffice.Drawing.Shapes.ShapeMerging>();
        services.AddSingleton<PulseOffice.Documents.Objects.IObjectMerging, PulseOffice.Documents.Objects.ObjectMerging>();
        services.AddSingleton(provider => new PulseOffice.Formats.SignatureLineImage(provider.GetRequiredService<PulseOffice.Drawing.Assets.IVectorRasterizer>()));
        services.AddSingleton(provider => new PulseOffice.Formats.VectorFallback(provider.GetRequiredService<PulseOffice.Drawing.Assets.IVectorRasterizer>()));
        services.TryAddSingleton<PulseOffice.Platform.IPrivateSpool, PulseOffice.Platform.PrivateFileSpool>();
        services.AddSingleton<IContentSpool>(provider => new OverflowContentSpool(
            () => provider.GetRequiredService<PulseOffice.Platform.IPrivateSpool>().Create(), OverflowContentSpool.DefaultThreshold));
        services.AddSingleton<ISpreadsheetWriter>(provider => new OdsSpreadsheetWriter(false, provider.GetRequiredService<PulseOffice.Formats.SignatureLineImage>(), provider.GetRequiredService<PulseOffice.Formats.VectorFallback>(), provider.GetRequiredService<IContentSpool>()));
        services.AddSingleton<ISpreadsheetWriter>(provider => new OdsSpreadsheetWriter(true, provider.GetRequiredService<PulseOffice.Formats.SignatureLineImage>(), provider.GetRequiredService<PulseOffice.Formats.VectorFallback>(), provider.GetRequiredService<IContentSpool>()));
        services.AddSingleton<ISpreadsheetWriter>(provider => new FlatOdsSpreadsheetWriter(new OdsSpreadsheetWriter(false, provider.GetRequiredService<PulseOffice.Formats.SignatureLineImage>(), provider.GetRequiredService<PulseOffice.Formats.VectorFallback>(), provider.GetRequiredService<IContentSpool>())));
        services.AddSingleton<PulseOffice.Formats.OpenXml.IOpenXmlCharacterGuard>(_ => new PulseOffice.Formats.OpenXml.OpenXmlCharacterGuard(new PulseOffice.Foundation.Text.XmlTextCharacters()));
        services.AddSingleton<OpenXmlCodecs>();
        services.AddSingleton<ISpreadsheetReader>(provider => provider.GetRequiredService<OpenXmlCodecs>().WorkbookReader(false));
        services.AddSingleton<ISpreadsheetReader>(provider => provider.GetRequiredService<OpenXmlCodecs>().WorkbookReader(true));
        services.AddSingleton<ISpreadsheetWriter>(provider => provider.GetRequiredService<OpenXmlCodecs>().WorkbookWriter(false));
        services.AddSingleton<ISpreadsheetWriter>(provider => provider.GetRequiredService<OpenXmlCodecs>().WorkbookWriter(true));
        services.AddSingleton<ISpreadsheetReader>(provider =>
            new PulseOffice.Formats.Interchange.CsvSpreadsheetReader(
                provider.GetRequiredService<PulseOffice.Foundation.Text.IDelimitedText>(),
                new PulseOffice.Formats.Interchange.CsvValueReader(provider.GetRequiredService<PulseOffice.Sheets.Formatting.ICellInputRecognizer>()),
                new PulseOffice.Formats.Interchange.CsvSniffer(
                    provider.GetRequiredService<PulseOffice.Foundation.Text.IDelimitedText>())));
        services.AddSingleton<ISpreadsheetWriter>(provider =>
            new PulseOffice.Formats.Interchange.CsvSpreadsheetWriter(
                provider.GetRequiredService<PulseOffice.Foundation.Text.IDelimitedText>(),
                fit: provider.GetRequiredService<PulseOffice.Formats.Interchange.Text.Plain.ITextEncodingFit>()));
        services.AddSingleton<ISpreadsheetWriter>(provider =>
            new PulseOffice.Formats.Interchange.CsvSpreadsheetWriter(
                provider.GetRequiredService<PulseOffice.Foundation.Text.IDelimitedText>(),
                PulseOffice.Formats.Interchange.CsvOptions.Default with { Delimiter = PulseOffice.Foundation.Text.DelimitedFormat.Tab },
                PulseOffice.Formats.Interchange.CsvFormats.Text,
                provider.GetRequiredService<PulseOffice.Formats.Interchange.Text.Plain.ITextEncodingFit>()));
        services.AddSingleton<ISpreadsheetFormatRegistry, SpreadsheetFormatRegistry>();

        services.AddSingleton<PulseOffice.UI.Controls.Services.IFileTypeNames, PulseOffice.UI.Controls.Services.FileTypeNames>();
        services.AddSingleton<PulseOffice.Shell.Navigation.ModuleFindPanelSource>();
        services.AddSingleton<PulseOffice.UI.Controls.Search.IFindPanelSource>(provider => provider.GetRequiredService<PulseOffice.Shell.Navigation.ModuleFindPanelSource>());
        services.AddSingleton<PulseOffice.UI.Controls.Search.IFindPanelPages, PulseOffice.UI.Controls.Search.FindPanelPages>();
        services.AddSingleton<PulseOffice.UI.Controls.Search.ITextFindHighlights, PulseOffice.UI.Controls.Search.TextFindHighlights>();
        services.AddSingleton<IAtomicFileWriter, AtomicFileWriter>();
        services.AddSingleton<IFileSystemLinks, FileSystemLinks>();
        services.AddSingleton<IConfinedFileWriter, ConfinedFileWriter>();
        services.AddSingleton<ISaveNameCorrection, SaveNameCorrection>();
        services.AddSingleton<ISaveTargetResolver, SaveTargetResolver>();
        services.AddSingleton<ISaveTargetPrompt, SaveTargetPrompt>();
        services.AddSingleton<IOpenFileHolders, OpenFileHolders>();
        services.AddSingleton<PulseOffice.UI.Controls.Printing.IPageImageCapture, PulseOffice.UI.Controls.Printing.PageImageCapture>();
        services.AddSingleton<IDocumentFormatFamily, DocumentFormatFamily>();
        services.AddSingleton<IDefaultSaveFormat, SettingsDefaultSaveFormat>();
        services.AddSingleton<IKeptSaveFormats, KeptSaveFormats>();
        services.AddSingleton<ISaveFormatPrompt, SaveFormatPrompt>();
        services.AddSingleton<PathExecutableLocator>();
        services.AddSingleton<IExecutableLocator>(s => s.GetRequiredService<PathExecutableLocator>());
        services.AddSingleton<IExecutableResolver>(s => s.GetRequiredService<PathExecutableLocator>());
        services.AddSingleton<IPortalFileChooser>(s => s.GetRequiredService<IHostSystem>().IsLinux
            ? s.GetRequiredService<IPlatformChoice>().Pick<IPortalFileChooser>(() => new NoPortalFileChooser(), () => new NoPortalFileChooser(), () => new PulseOffice.Platform.Linux.XdgPortalFileChooser(new PortalRequestNaming()))
            : new NoPortalFileChooser());
        services.AddSingleton<PulseOffice.UI.Controls.Services.IAutomationStartedCommands, PulseOffice.UI.Controls.Services.AutomationStartedCommands>();
        services.AddSingleton<IFileDialogService>(s => new PulseOffice.UI.Controls.Services.AutomationGuardedFileDialogService(new PulseOffice.UI.Controls.Services.ReportingFileDialogService(
            new PulseOffice.UI.Controls.Services.LocalizedFileDialogService(
                new SaveTargetDialogService(
                    new PulseOffice.UI.Controls.Services.LockingFileDialogService(
                        new PulseOffice.UI.Controls.Services.PortalFileDialogService(
                            new AvaloniaFileDialogService(() => s.GetRequiredService<IShellWindowHost>().Focused as ShellWindow ?? s.GetRequiredService<ShellWindow>(), s.GetRequiredService<IHostSystem>(),
                                () => s.GetRequiredService<IDocumentWorkspace>().Active?.Path is { } path ? System.IO.Path.GetDirectoryName(path) : null,
                                StartFolders(s.GetRequiredService<PulseOffice.Settings.IUserDataPaths>())),
                            s.GetRequiredService<IPortalFileChooser>(), new PortalRequestNaming(),
                            () => s.GetRequiredService<IShellWindowHost>().Focused as ShellWindow ?? s.GetRequiredService<ShellWindow>(),
                            s.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PulseOffice.UI.Controls.Services.PortalFileDialogService>>(),
                            s.GetRequiredService<PulseOffice.Localization.ITextCatalog>()),
                        s.GetRequiredService<PulseOffice.UI.Controls.Services.IInterfaceLock>()),
                    s.GetRequiredService<ISaveTargetResolver>(),
                    s.GetRequiredService<ISaveTargetPrompt>(),
                    s.GetRequiredService<IOpenFileHolders>()),
                s.GetRequiredService<PulseOffice.UI.Controls.Services.IFileTypeNames>()),
            s.GetRequiredService<PulseOffice.UI.Controls.Services.IStatusBarService>(),
            s.GetRequiredService<PulseOffice.Localization.ITextCatalog>(),
            s.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PulseOffice.UI.Controls.Services.ReportingFileDialogService>>()),
            s.GetRequiredService<PulseOffice.UI.Controls.Services.IAutomationStartedCommands>(),
            s.GetRequiredService<PulseOffice.UI.Controls.Services.IStatusBarService>(),
            s.GetRequiredService<PulseOffice.Localization.ITextCatalog>()));
        services.AddSingleton<PulseOffice.UI.Controls.Services.IInterfaceLock, PulseOffice.UI.Controls.Services.InterfaceLock>();
        services.AddSingleton<PulseOffice.Shell.IDocumentLoadStageWeights, PulseOffice.Shell.DocumentLoadStageWeights>();
        services.AddSingleton<PulseOffice.Shell.IDocumentLoadingSurfaces, PulseOffice.Shell.DocumentLoadingSurfaces>();
        services.AddSingleton<PulseOffice.Shell.IDocumentLoadIndicator, PulseOffice.Shell.WorkspaceDocumentLoadIndicator>();
        services.AddSingleton<PulseOffice.Shell.IFileChooserFilters, PulseOffice.Shell.FileChooserFilters>();
        services.AddSingleton<PulseOffice.Shell.DocumentServiceContext>();
        services.AddSingleton<SpreadsheetModuleFormats>();
        services.AddSingleton<PulseOffice.Presentations.UI.DeckModuleFormats>();
        services.AddSingleton<PulseOffice.Shell.IBlankDocumentModel<PulseOffice.Sheets.Workbook>, PulseOffice.Sheets.UI.LedgerBlankWorkbook>();
        services.AddSingleton<PulseOffice.Shell.ILinkedDocumentCreator<PulseOffice.Sheets.Workbook>>(provider => new PulseOffice.Shell.LinkedDocumentCreator<PulseOffice.Sheets.Workbook>(
            provider.GetRequiredService<SpreadsheetModuleFormats>(), provider.GetRequiredService<PulseOffice.Shell.IBlankDocumentModel<PulseOffice.Sheets.Workbook>>(),
            provider.GetRequiredService<PulseOffice.Platform.IFileDialogService>(), provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>()));
        services.AddSingleton<PulseOffice.Shell.IBlankDocumentModel<PulseOffice.Presentations.Presentation>, PulseOffice.Presentations.UI.DeckBlankPresentation>();
        services.AddSingleton<PulseOffice.Shell.ILinkedDocumentCreator<PulseOffice.Presentations.Presentation>>(provider => new PulseOffice.Shell.LinkedDocumentCreator<PulseOffice.Presentations.Presentation>(
            provider.GetRequiredService<PulseOffice.Presentations.UI.DeckModuleFormats>(), provider.GetRequiredService<PulseOffice.Shell.IBlankDocumentModel<PulseOffice.Presentations.Presentation>>(),
            provider.GetRequiredService<PulseOffice.Platform.IFileDialogService>(), provider.GetRequiredService<PulseOffice.Localization.ITextCatalog>()));
        services.AddSingleton<PulseOffice.Formats.Interchange.Text.Plain.ICodePages, PulseOffice.Formats.Interchange.Text.Plain.CodePages>();
        services.AddSingleton<PulseOffice.Sheets.UI.Dialogs.CsvImportPrompt>();
        services.AddSingleton<PulseOffice.Sheets.UI.Dialogs.ICsvImportPrompt>(provider => provider.GetRequiredService<PulseOffice.Sheets.UI.Dialogs.CsvImportPrompt>());
        services.AddSingleton<PulseOffice.Sheets.UI.Dialogs.ICsvChoiceLists>(provider => provider.GetRequiredService<PulseOffice.Sheets.UI.Dialogs.CsvImportPrompt>());
        services.AddSingleton<PulseOffice.Sheets.UI.Dialogs.ICsvUnattendedOptions, PulseOffice.Sheets.UI.Dialogs.CsvUnattendedOptions>();
        services.AddSingleton<PulseOffice.Sheets.UI.Dialogs.ICsvExportDefaults, PulseOffice.Sheets.UI.Dialogs.CsvExportDefaults>();
        services.AddSingleton<PulseOffice.Sheets.UI.Dialogs.ICsvExportPrompt, PulseOffice.Sheets.UI.Dialogs.CsvExportPrompt>();
        services.AddSingleton<ISpreadsheetDocumentService, SpreadsheetDocumentService>();

        services.AddSingleton<PulseOffice.Formats.IPresentationReader, PulseOffice.Formats.Odf.OdpReader>();
        services.AddSingleton<PulseOffice.Formats.IPresentationWriter>(provider => new PulseOffice.Formats.Odf.OdpWriter(false, provider.GetRequiredService<PulseOffice.Drawing.Assets.IVectorRasterizer>()));
        services.AddSingleton<PulseOffice.Formats.IPresentationWriter>(provider => new PulseOffice.Formats.Odf.OdpWriter(true, provider.GetRequiredService<PulseOffice.Drawing.Assets.IVectorRasterizer>()));
        services.AddSingleton<PulseOffice.Formats.IPresentationWriter>(provider => new PulseOffice.Formats.Odf.FlatOdpWriter(new PulseOffice.Formats.Odf.OdpWriter(false, provider.GetRequiredService<PulseOffice.Drawing.Assets.IVectorRasterizer>())));
        services.AddSingleton<PulseOffice.Formats.IPresentationReader>(provider => provider.GetRequiredService<OpenXmlCodecs>().PresentationReader(false));
        services.AddSingleton<PulseOffice.Formats.IPresentationWriter>(provider => provider.GetRequiredService<OpenXmlCodecs>().PresentationWriter(false));
        services.AddSingleton<PulseOffice.Formats.IPresentationReader>(provider => provider.GetRequiredService<OpenXmlCodecs>().PresentationReader(true));
        services.AddSingleton<PulseOffice.Formats.IPresentationWriter>(provider => provider.GetRequiredService<OpenXmlCodecs>().PresentationWriter(true));
        services.AddSingleton<PulseOffice.Formats.IPresentationFormatRegistry, PulseOffice.Formats.PresentationFormatRegistry>();
        services.AddSingleton<PulseOffice.Formats.ITextDocumentReader, PulseOffice.Formats.Odf.Odt.OdtReader>();
        services.AddSingleton<PulseOffice.Formats.ITextDocumentWriter>(provider => new PulseOffice.Formats.Odf.Odt.OdtWriter(null, provider.GetRequiredService<PulseOffice.Formats.SignatureLineImage>()));
        services.AddSingleton<PulseOffice.Formats.ITextDocumentWriter>(provider => new PulseOffice.Formats.Odf.Odt.OdtWriter(PulseOffice.Formats.Odf.Odt.OdtFlavour.Template, provider.GetRequiredService<PulseOffice.Formats.SignatureLineImage>()));
        services.AddSingleton<PulseOffice.Formats.ITextDocumentWriter>(provider => new PulseOffice.Formats.Odf.Odt.OdtWriter(PulseOffice.Formats.Odf.Odt.OdtFlavour.Master, provider.GetRequiredService<PulseOffice.Formats.SignatureLineImage>()));
        services.AddSingleton<PulseOffice.Formats.ITextDocumentWriter>(provider => new PulseOffice.Formats.Odf.Odt.FlatOdtWriter(new PulseOffice.Formats.Odf.Odt.OdtWriter(null, provider.GetRequiredService<PulseOffice.Formats.SignatureLineImage>())));
        foreach (var kind in new[] { DocxFlavourKind.Document, DocxFlavourKind.Template, DocxFlavourKind.MacroEnabled })
        {
            services.AddSingleton<PulseOffice.Formats.ITextDocumentReader>(provider => provider.GetRequiredService<OpenXmlCodecs>().TextReader(kind));
            services.AddSingleton<PulseOffice.Formats.ITextDocumentWriter>(provider => provider.GetRequiredService<OpenXmlCodecs>().TextWriter(kind));
        }
        services.AddTextInterchange();
        services.AddSingleton<PulseOffice.Formats.ITextDocumentFormatRegistry, PulseOffice.Formats.TextDocumentFormatRegistry>();

        return services;
    }

    private static PulseOffice.UI.Controls.Services.FileDialogStartFolder StartFolders(PulseOffice.Settings.IUserDataPaths paths) =>
        paths.IsolatedHome is { } home
            ? new PulseOffice.UI.Controls.Services.FileDialogStartFolder(System.IO.Directory.Exists, () => [home])
            : new PulseOffice.UI.Controls.Services.FileDialogStartFolder();
}
