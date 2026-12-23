using PulseOffice.UI.Controls.Notifications;
using System.Text;
using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Foundation.Modules;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Formats.Pdf;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Presentations;
using PulseOffice.Printing;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Presentations.UI;

public sealed class DeckExportCommands(
    IDocumentWorkspace workspace,
    IDialogService dialogs,
    IFileDialogService files,
    IVideoEncoderProvider videoEncoders,
    IDeckPublisher publisher,
    IStatusBarService status,
    ITextCatalog texts,
    IAtomicFileWriter atomic,
    Design.ImageExportServices imageExport,
    IDeckVideoFrameSourceFactory videoFrames,
    IVideoSlideDuration videoDurations,
    IDiagnosticTexts diagnostics,
    IFileErrorTexts fileErrors,
    PulseOffice.UI.Controls.Objects.IBitmapPixels pixels)
{
    private const int JpegQuality = 90;

    private static readonly int[] VideoWidths = [1280, 1920, 3840];

    private static readonly int[] VideoRates = [24, 25, 30, 60];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Export("deck.export.images", ExportImagesAsync),
        Export("deck.export.svg", ExportSvgAsync),
        Export("deck.export.html", ExportHtmlAsync),
        Export("deck.export.video", ExportVideoAsync),
    ];

    private CommandDefinition Export(string id, Func<CancellationToken, Task> run) =>
        new()
        {
            Id = new CommandId(id),
            ReachesOutsideDocument = true,
            Module = ModuleKind.Presentations,
            MenuPath = "file/export",
            RibbonPath = "file/export",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => workspace.Active?.Model is Presentation { Slides.Count: > 0 },
            Execute = (_, ct) => run(ct),
        };

    private async Task ExportImagesAsync(CancellationToken ct)
    {
        if (workspace.Active?.Model is not Presentation deck) return;
        var currentIndex = workspace.Active.View is DeckView view ? Math.Clamp(view.CurrentSlideIndex, 0, deck.Slides.Count - 1) : 0;
        var options = await dialogs.ShowAsync<Design.ImageExportResult>(
            new Design.ImageExportView(deck, deck.Slides[currentIndex], publisher.ExportWidth, imageExport),
            new DialogOptions { TitleKey = "deck.export.images.title", PreferredWidth = 720 }, ct).ConfigureAwait(true);
        if (options is null) return;

        var chosen = await files.SaveFileAsync(new SaveFileRequest(
            texts["deck.export.images.title"], Name(deck) + (options.Jpeg ? ".jpg" : ".png"),
            options.Jpeg ? [new FileFilter("JPEG", ["jpg", "jpeg"])] : [new FileFilter("PNG", ["png"])]) { NameOnly = true }, ct).ConfigureAwait(true);

        if (chosen is null) return;

        var directory = Path.GetDirectoryName(chosen.Path) ?? Directory.GetCurrentDirectory();
        var stem = Path.GetFileNameWithoutExtension(chosen.Path);
        var extension = options.Jpeg ? (Path.GetExtension(chosen.Path).ToLowerInvariant() is ".jpeg" ? ".jpeg" : ".jpg") : ".png";
        var renderer = publisher.Renderer();

        var visible = options.CurrentOnly ? [deck.Slides[currentIndex]] : deck.Slides.Where(slide => !slide.Hidden).ToList();
        var targets = visible.Select((slide, i) => (Slide: slide, Path: Path.Combine(directory, $"{stem}-{i + 1}{extension}"))).ToList();
        var existing = targets.Count(target => File.Exists(target.Path));
        if (existing > 0 && !await ConfirmOverwriteAsync(existing, directory, ct).ConfigureAwait(true)) return;

        var written = 0;
        foreach (var (slide, path) in targets)
        {
            var png = renderer.RenderPng(deck, slide, options.Width);
            using var content = new MemoryStream(extension == ".png" ? png : Jpeg(png));
            try
            {
                await atomic.ReplaceAsync(path, content, ct).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                status.Report(fileErrors.Describe(ex, path, FileOperation.Export), NotificationSeverity.Error);
                return;
            }
            written++;
        }

        status.Report(texts.Format("deck.export.done", written), NotificationSeverity.Success);
    }

    private byte[] Jpeg(byte[] png)
    {
        using var decoded = pixels.Decode(png);
        return decoded is null ? png : pixels.EncodeJpeg(decoded, JpegQuality);
    }

    private async Task<bool> ConfirmOverwriteAsync(int existing, string directory, CancellationToken ct)
    {
        var view = new ChoicePromptView(
            texts.Format("deck.export.images.overwrite", existing),
            directory,
            [
                new PromptChoice(texts["deck.export.images.replace"], true),
                new PromptChoice(texts["close.cancel"], false, IsDefault: true, IsCancel: true),
            ],
            texts);

        var chosen = await dialogs.ShowAsync<object>(
            view,
            new DialogOptions { TitleKey = "deck.export.images.title", PreferredWidth = 480, CanCancelWithEscape = true },
            ct).ConfigureAwait(true);
        return chosen is true;
    }

    private async Task ExportSvgAsync(CancellationToken ct)
    {
        if (workspace.Active?.Model is not Presentation deck) return;
        var chosen = await files.SaveFileAsync(new SaveFileRequest(
            texts["deck.export.svg.title"], Name(deck) + ".svg", [new FileFilter("SVG", ["svg"])]) { NameOnly = true }, ct).ConfigureAwait(true);
        if (chosen is null) return;

        var visible = deck.Slides.Where(slide => !slide.Hidden).ToList();
        var directory = Path.GetDirectoryName(chosen.Path) ?? Directory.GetCurrentDirectory();
        var stem = Path.GetFileNameWithoutExtension(chosen.Path);
        var targets = visible.Count == 1
            ? [chosen.Path]
            : visible.Select((_, i) => Path.Combine(directory, $"{stem}-{i + 1}.svg")).ToList();
        var existing = targets.Count(File.Exists);
        if (existing > 0 && !await ConfirmOverwriteAsync(existing, directory, ct).ConfigureAwait(true)) return;

        var pages = publisher.SvgSlides(deck, visible);
        var written = 0;
        foreach (var (page, path) in pages.Zip(targets))
        {
            using var content = new MemoryStream(new UTF8Encoding(false).GetBytes(page));
            try
            {
                await atomic.ReplaceAsync(path, content, ct).ConfigureAwait(true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                status.Report(fileErrors.Describe(ex, path, FileOperation.Export), NotificationSeverity.Error);
                return;
            }
            written++;
        }

        status.Report(texts.Format("deck.export.done", written), NotificationSeverity.Success);
    }

    private async Task ExportHtmlAsync(CancellationToken ct)
    {
        if (workspace.Active?.Model is not Presentation deck) return;

        var chosen = await files.SaveFileAsync(
            texts["deck.export.html.title"], Name(deck) + ".html",
            [new FileFilter("HTML", ["html"])], ct).ConfigureAwait(true);

        if (chosen is null) return;

        int written;
        try
        {
            written = await atomic.WriteAsync(chosen, stream =>
            {
                using var writer = new StreamWriter(stream, new UTF8Encoding(false), 1 << 16, leaveOpen: true);
                return publisher.WriteHtml(deck, writer);
            }, _ => true, ct).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            status.Report(fileErrors.Describe(ex, chosen.Path, FileOperation.Export), NotificationSeverity.Error);
            return;
        }

        status.Report(texts.Format("deck.export.done", written), NotificationSeverity.Success);
    }

    private async Task ExportVideoAsync(CancellationToken ct)
    {
        if (workspace.Active?.Model is not Presentation deck) return;

        var encoder = videoEncoders.Current;
        if (!encoder.IsAvailable)
        {
            status.Report(texts["deck.export.video.needsFfmpeg"], NotificationSeverity.Warning);
            return;
        }

        var settings = await dialogs.ShowAsync<Dictionary<string, object>>(new FormPromptView(texts["deck.export.video.explanation"],
            [
                new ChoiceField("width", texts["deck.export.video.size"], [.. VideoWidths.Select(width => $"{width} × {(int)Math.Round(width * (double)deck.Size.Height.Value / Math.Max(1, deck.Size.Width.Value))}")], 1),
                new ChoiceField("rate", texts["deck.export.video.rate"], [.. VideoRates.Select(rate => texts.Format("deck.export.video.perSecond", rate))], 2),
                new NumberField("seconds", texts["deck.export.video.secondsPerSlide"], VideoSlideDuration.DefaultSlideMs / 1000.0, 0.5, VideoSlideDuration.LongestSlideMs / 1000.0, 0.5) { Unit = "s" },
            ], texts), new DialogOptions { TitleKey = "deck.export.video.title" }, ct).ConfigureAwait(true);
        if (settings is null) return;
        var video = new VideoSettings(
            VideoWidths[Math.Clamp(Convert.ToInt32(settings["width"], System.Globalization.CultureInfo.InvariantCulture), 0, VideoWidths.Length - 1)],
            VideoRates[Math.Clamp(Convert.ToInt32(settings["rate"], System.Globalization.CultureInfo.InvariantCulture), 0, VideoRates.Length - 1)],
            settings.TryGetValue("seconds", out var seconds) ? (int)Math.Round(Convert.ToDouble(seconds, System.Globalization.CultureInfo.InvariantCulture) * 1000) : VideoSlideDuration.DefaultSlideMs);

        var chosen = await files.SaveFileAsync(
            texts["deck.export.video.title"], Name(deck) + ".mp4",
            [new FileFilter("MP4", ["mp4"])], ct).ConfigureAwait(true);

        if (chosen is null) return;

        var visible = deck.Slides.Where(s => !s.Hidden).ToList();
        if (visible.Count == 0) return;

        OperationResult<string> result;
        try
        {
            result = await EncodeVideoAsync(encoder, deck, visible, chosen, video, ct).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            status.Report(fileErrors.Describe(ex, chosen.Path, FileOperation.Export), NotificationSeverity.Error);
            return;
        }

        if (result.Succeeded)
            status.Report(texts.Format("deck.export.done", visible.Count), NotificationSeverity.Success);
        else
            status.Report(texts.Format("deck.export.video.failed", Reason(result)), NotificationSeverity.Error);
    }

    private async Task<OperationResult<string>> EncodeVideoAsync(
        IVideoEncoder encoder, Presentation deck, IReadOnlyList<Slide> visible, ChosenFile chosen, VideoSettings video, CancellationToken ct)
    {
        var renderer = new DispatchedSlideFrameRenderer(publisher.Renderer(), deck, video.Width);

        IVideoFrameSource frames;
        try
        {
            frames = await videoFrames.CreateAsync(visible, slide => videoDurations.Of(slide, video.SlideMs), renderer, ct).ConfigureAwait(true);
        }
        catch (VideoFrameException ex)
        {
            return OperationResult<string>.Fail(Diagnostic.Error(ex.Code, ex.Message).With(ex.Message));
        }

        return await atomic.WriteThroughPathAsync(chosen,
            (path, token) => encoder.EncodeAsync(frames, video.Rate, path, token),
            encoded => encoded.Succeeded, ct).ConfigureAwait(true);
    }

    private string Reason(OperationResult<string> result) =>
        result.Diagnostics.FirstOrDefault(d => d.Severity == Severity.Error) is { } error
            ? diagnostics.Describe(error)
            : texts["deck.export.failed"];

    private string Name(Presentation deck) =>
        workspace.Active is { Model: Presentation active } document && ReferenceEquals(active, deck)
            ? System.IO.Path.GetFileNameWithoutExtension(document.Title)
            : publisher.SuggestedName(deck);
}

internal sealed record VideoSettings(int Width, int Rate, int SlideMs);
