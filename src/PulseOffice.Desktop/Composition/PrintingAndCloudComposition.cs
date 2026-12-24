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

internal static class PrintingAndCloudComposition
{
    public static IServiceCollection AddPrintingAndCloud(this IServiceCollection services, IUserDataPaths paths)
    {
        services.AddSingleton<IPdfFontMetrics, PdfFontMetrics>();
        services.AddSingleton<IPrintTextMeasure, StandardFontTextMeasure>();
        services.TryAddSingleton<ITextDecorationPainter, TextDecorationPainter>();
        services.AddSingleton<PulseOffice.Printing.Svg.IPageImagePng, PulseOffice.Printing.Svg.PageImagePng>();
        services.AddSingleton<PulseOffice.Printing.Svg.ISvgPageWriter>(provider => new PulseOffice.Printing.Svg.SvgPageWriter(
            provider.GetRequiredService<IPrintTextMeasure>(), new PulseOffice.Drawing.Shapes.ArcFlattener(),
            provider.GetRequiredService<PulseOffice.Printing.Svg.IPageImagePng>(), provider.GetRequiredService<ITextDecorationPainter>()));
        services.AddSingleton<PulseOffice.Sheets.Printing.ISheetCommentPrinter>(provider => new PulseOffice.Sheets.Printing.SheetCommentPrinter(provider.GetRequiredService<IPrintTextMeasure>()));
        services.AddSingleton(provider => new PulseOffice.Typography.OpenType.Metrics.IndexedFontLocator(
            provider.GetRequiredService<ISystemFontDirectories>(), new PulseOffice.Typography.OpenType.OpenTypeReader(),
            provider.GetRequiredService<PulseOffice.Typography.OpenType.Metrics.IFontMetricsReader>()));
        services.AddSingleton<PulseOffice.Formats.Pdf.Fonts.IPdfFaceLocator>(provider => new PulseOffice.Formats.Pdf.Fonts.PdfFaceLocator(
            provider.GetRequiredService<PulseOffice.Typography.OpenType.Metrics.IFontFileLocator>(),
            provider.GetRequiredService<PulseOffice.Typography.OpenType.Metrics.IndexedFontLocator>()));
        services.AddSingleton<PulseOffice.Formats.Pdf.Fonts.IPdfFallbackFonts, PulseOffice.Formats.Pdf.Fonts.PdfFallbackFonts>();
        services.AddSingleton<PulseOffice.Typography.Subsetting.ITrueTypeSubsetter, PulseOffice.Typography.Subsetting.TrueTypeSubsetter>();
        services.AddSingleton<PulseOffice.Formats.Pdf.Fonts.IToUnicodeWriter, PulseOffice.Formats.Pdf.Fonts.ToUnicodeWriter>();
        services.TryAddSingleton<PulseOffice.Typography.Shaping.TextShaperOptions>();
        services.TryAddSingleton<PulseOffice.Typography.Shaping.HarfBuzzTextShaper>();
        services.TryAddSingleton<PulseOffice.Typography.Shaping.ITextShaper>(provider => new PulseOffice.Typography.Shaping.CachedTextShaper(provider.GetRequiredService<PulseOffice.Typography.Shaping.HarfBuzzTextShaper>()));
        services.TryAddSingleton<PulseOffice.Typography.Shaping.IComplexScriptSegmenter, PulseOffice.Typography.Shaping.ComplexScriptSegmenter>();
        services.AddSingleton<PulseOffice.Formats.Pdf.Fonts.IPdfFontSetFactory, PulseOffice.Formats.Pdf.Fonts.PdfFontSetFactory>();
        services.AddSingleton<IColorProfile, SrgbProfile>();
        services.AddSingleton<IPdfArchiveParts, PdfArchiveParts>();
        services.AddSingleton<IPdfNavigationWriter, PdfNavigationWriter>();
        services.AddSingleton<PulseOffice.Formats.Imaging.IJpegEncoder, PulseOffice.Formats.Rasterizing.SkiaJpegEncoder>();
        services.AddSingleton<IImageResampler, BoxImageResampler>();
        services.AddSingleton<IJpegInspector, JpegInspector>();
        services.AddSingleton<IPdfImageWriter, PdfImageWriter>();
        services.AddSingleton<IPdfPasswordHash, Revision6PasswordHash>();
        services.AddSingleton<IPdfEncryptionFactory, Aes256EncryptionFactory>();
        services.AddSingleton<IPdfBidiText, PdfBidiText>();
        services.AddSingleton<IPdfPageLabels, PdfPageLabels>();
        services.AddSingleton<IPdfFormWriter, PdfFormWriter>();
        services.AddSingleton<IPdfStructureRoles, PdfStructureRoles>();
        services.AddSingleton<IPdfStructureWriter, PdfStructureWriter>();
        services.AddSingleton<IPdfExporter, PdfExporter>();
        services.AddSingleton<PulseOffice.Platform.IVideoEncoderProvider, VideoEncoderProvider>();
        services.AddSingleton<PulseOffice.Platform.Media.IMediaPlaybackFactory, MediaPlaybackProvider>();
        services.AddSingleton<PulseOffice.Platform.Media.MediaVolumeCurve>();
        services.AddSingleton<IPaperCatalog, PaperCatalog>();
        services.AddSingleton<IHeaderFooterFields>(_ =>
            new HeaderFooterFields(System.Globalization.CultureInfo.CurrentCulture));
        services.AddSingleton<IDialogCentering, Win32DialogCentering>();
        services.AddSingleton<IPrinterDriver, WinspoolPrinterDriver>();
        services.AddSingleton<IDeviceModeTicket, DeviceModeTicket>();
        services.AddSingleton<ICupsOptionReader, CupsOptionReader>();
        services.AddSingleton<IPrintSpooler, GdiPrintSpooler>();
        services.AddSingleton<IPrinterDirectory, WinspoolPrinterDirectory>();
        services.AddSingleton<PulseOffice.UI.Controls.Printing.IPrintPageRasterizer, PulseOffice.UI.Controls.Printing.PrintPageRasterizer>();
        services.AddSingleton<IPrintServiceProvider, PrintServiceProvider>();
        services.AddSingleton<PulseOffice.UI.Controls.Printing.IPrinterTickets>(provider => new PulseOffice.UI.Controls.Printing.JsonPrinterTickets(
            paths.Configuration("printers.json"), provider.GetRequiredService<ILogger<PulseOffice.UI.Controls.Printing.JsonPrinterTickets>>()));
        services.AddSingleton<PulseOffice.UI.Controls.Printing.IPrinterOptionNames, PulseOffice.UI.Controls.Printing.PrinterOptionNames>();
        services.AddSingleton<PulseOffice.UI.Controls.Printing.IPrinterConfiguration, PulseOffice.UI.Controls.Printing.PrinterConfiguration>();
        services.AddSingleton<IPageRangeParser, PageRangeParser>();
        services.AddSingleton<IPrintImposition, PrintImposition>();
        services.AddSingleton<PulseOffice.UI.Controls.Printing.IPdfExportPrompt, PulseOffice.UI.Controls.Printing.PdfExportPrompt>();
        services.TryAddSingleton<PulseOffice.Drawing.Printing.IObjectPathBuilder>(_ => new PulseOffice.Drawing.Printing.ObjectPathBuilder());
        services.TryAddSingleton<PulseOffice.UI.Controls.Printing.IGeometryReplay, PulseOffice.UI.Controls.Printing.GeometryReplay>();
        services.TryAddSingleton<PulseOffice.UI.Controls.Printing.IDrawingInk, PulseOffice.UI.Controls.Printing.DrawingInk>();
        services.TryAddSingleton<PulseOffice.UI.Controls.Printing.IDrawingReplay>(provider => new PulseOffice.UI.Controls.Printing.DrawingReplay(
            provider.GetRequiredService<PulseOffice.UI.Controls.Printing.IPageImageCapture>(), provider.GetRequiredService<PulseOffice.UI.Controls.Printing.IGeometryReplay>(),
            provider.GetRequiredService<PulseOffice.UI.Controls.Printing.IDrawingInk>()));
        services.TryAddSingleton<PulseOffice.UI.Controls.Printing.IObjectPagePainter>(provider => new PulseOffice.UI.Controls.Printing.ObjectPagePainter(
            provider.GetRequiredService<PulseOffice.Drawing.Printing.IObjectPathBuilder>(), provider.GetRequiredService<PulseOffice.UI.Controls.Printing.IDrawingReplay>()));
        services.TryAddSingleton<PulseOffice.Drawing.Printing.IOriginalImageSources, PulseOffice.Drawing.Printing.OriginalImageSources>();
        services.AddSingleton<PulseOffice.Sheets.Printing.ISheetPrintOptionsFactory, PulseOffice.Sheets.Printing.SheetPrintOptionsFactory>();
        services.AddSingleton<ISheetPrintDocumentBuilder, SheetPrintDocumentBuilder>();
        services.AddSingleton<LedgerPrintCommands>();
        services.AddSingleton<PulseOffice.UI.Controls.Printing.IHeaderFooterTokens, PulseOffice.UI.Controls.Printing.HeaderFooterTokens>();
        services.AddSingleton<Sheets.UI.PageLayout.SheetPageSetupServices>();
        services.AddSingleton<IWorkbookComparer, WorkbookComparer>();
        services.TryAddSingleton<PulseOffice.Document.Versions.IVersionTextDiff, PulseOffice.Document.Versions.VersionTextDiff>();
        services.TryAddSingleton<PulseOffice.Document.Versions.IVersionSequenceComparer, PulseOffice.Document.Versions.VersionSequenceComparer>();
        services.AddSingleton<IWorkbookMerger, WorkbookMerger>();
        services.AddSingleton<LedgerCompareCommands>();
        services.AddSingleton<LedgerWorkbookLinkCommands>();
        services.AddSingleton<PulseOffice.Sheets.Engine.Operations.IExternalBookLinks, PulseOffice.Sheets.Engine.Operations.ExternalBookLinks>();
        services.AddSingleton<WebDavResponseReader>();
        services.AddSingleton(_ => new HttpClient { Timeout = TimeSpan.FromSeconds(30) });
        services.AddSingleton<IRemoteStorage>(provider => new DeferredRemoteStorage(RemoteProtocol.WebDav, () => ActivatorUtilities.CreateInstance<WebDavStorage>(provider)));
        services.AddSingleton<ISyncedFolderLocator, SyncedFolderLocator>();
        services.AddSingleton(provider => new CloudStorages(provider, paths.Configuration("cloud.json")));
        services.AddSingleton<IRemoteSignIn>(provider => provider.GetRequiredService<CloudStorages>().SignIn());
        foreach (var protocol in new[] { RemoteProtocol.OneDrive, RemoteProtocol.Dropbox, RemoteProtocol.GoogleDrive, RemoteProtocol.ICloudDrive })
            services.AddSingleton<IRemoteStorage>(provider => provider.GetRequiredService<CloudStorages>().Storage(protocol));
        services.AddSingleton<IRemoteStorageProvider, RemoteStorageProvider>();
        services.AddSingleton<IRemoteDocuments, RemoteDocuments>();
        services.AddSingleton<IRemoteCredentials, RemoteCredentials>();
        services.AddSingleton<IRemoteFileNames, RemoteFileNames>();
        services.AddSingleton<PulseOffice.Remote.UI.IRemoteConflictPrompt, PulseOffice.Remote.UI.DialogRemoteConflictPrompt>();
        services.AddSingleton<PulseOffice.Remote.UI.IRemoteUploads, PulseOffice.Remote.UI.RemoteUploads>();
        services.AddSingleton<IRemoteConnectionDirectory>(_ => new FileRemoteConnectionDirectory(
            paths.Configuration("remote.json")));

        return services;
    }
}
