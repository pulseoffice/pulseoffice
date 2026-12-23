using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Assets;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioImageCommands(
    IActiveFolioContext context,
    IFolioObjectEditing objects,
    IRasterImageOperations operations,
    PulseOffice.UI.Controls.Formatting.IPictureTools tools,
    IPictureCompression compression,
    IRasterImageFiles images,
    IEmbeddedFileLauncher launcher,
    PulseOffice.UI.Embedding.IPackagedObjectUpdate updates,
    IStatusBarService status,
    ITextCatalog texts,
    IDiagnosticTexts diagnostics) : FolioCommandSet(context)
{
    private const double MinimumDpi = 150;

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        .. Enum.GetValues<ImageFilter>().Where(filter => filter != ImageFilter.None).Select(filter =>
            Image($"folio.image.filter{filter}", (image, _) => Task.FromResult(operations.Baked(image, filter == ImageFilter.Grayscale && image.Filter == ImageFilter.Grayscale ? ImageFilter.None : filter)))),
        Tool("folio.image.crop", tools.Crop),
        Image("folio.image.replace", operations.ReplaceAsync) with { ReachesOutsideDocument = true },
        Editing("folio.image.compress") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredSelection = FolioObjectCommands.ObjectSelection,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Picture() is not null,
            Execute = (_, ct) => CompressAsync(ct),
        },
        Tool("folio.image.color", () => tools.Open("picture")),
        Tool("folio.image.tone", () => tools.Open("picture")),
        Tool("folio.image.colorReplacer", () => tools.Open("replaceColours")),
        Image("folio.image.imageMap", (image, ct) => operations.ImageMapAsync(image, "command.folio.image.imageMap.title", ct)),
        Viewing("folio.image.save") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Common | CommandSurface.ContextMenu,
            RequiredSelection = FolioObjectCommands.ObjectSelection,
            EnabledWhen = _ => Picture() is not null,
            Execute = async (_, ct) =>
            {
                if (Picture() is { } image && Editor is { SelectedObjectId: { } id }) await operations.SaveAsync(image, id, ct).ConfigureAwait(true);
            },
        },
        Editing("folio.image.externalEdit") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredSelection = FolioObjectCommands.ObjectSelection,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Picture() is not null,
            Execute = async (_, ct) =>
            {
                if (Editor is not { SelectedObjectId: { } id } editor || Picture() is not { } image) return;
                await operations.ExternalEditAsync(image, edited =>
                {
                    if (editor.Document.Objects.Find(id) is null) return;
                    editor.SelectObject(id);
                    objects.Replace(editor, _ => edited);
                }, ct).ConfigureAwait(true);
            },
        },
        Viewing("folio.image.sizeCheck") with
        {
            Surface = CommandSurface.Advanced,
            ReportsFindings = true,
            EnabledWhen = _ => Editor is { } editor && editor.Document.Objects.All.Any(item => item.Content is EmbeddedContent { Value: RasterImageObject }),
            Execute = (_, _) => SizeCheckAsync(),
        },
        Viewing("folio.object.openPackaged") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredSelection = FolioObjectCommands.ObjectSelection,
            EnabledWhen = _ => Editor is { } editor && objects.Selected(editor) is { Content: EmbeddedContent { Value: PackagedObject } },
            Execute = async (_, ct) =>
            {
                if (Editor is not { } editor || objects.Selected(editor) is not { Content: EmbeddedContent { Value: PackagedObject packaged } }) return;
                var id = editor.SelectedObjectId!;
                var opened = await launcher.EditAsync(packaged.Data, packaged.FileName, bytes => Update(editor, id, bytes), ct).ConfigureAwait(true);
                status.Report(opened.Succeeded ? texts.Format("object.editing", packaged.FileName) : diagnostics.Describe(opened.Diagnostics[0]));
            },
        },
    ];

    private void Update(FolioEditor editor, string id, byte[] bytes)
    {
        if (editor.Document.Objects.Find(id) is not { Content: EmbeddedContent { Value: PackagedObject packaged } } item) return;
        if (updates.Update(packaged, item.Size, bytes) is not { } updated) return;
        if (objects.ReplaceContents(editor, new Dictionary<string, EmbeddedObject> { [id] = updated.Content }, new Dictionary<string, PulseOffice.Foundation.Units.DocumentSize> { [id] = updated.Frame }))
            status.Report(texts.Format("object.updated", packaged.FileName));
    }

    private RasterImageObject? Picture() =>
        Editor is { } editor && objects.Selected(editor) is { Content: EmbeddedContent { Value: RasterImageObject image } } ? image : null;

    private CommandDefinition Tool(string id, Action open) =>
        Editing(id) with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredSelection = FolioObjectCommands.ObjectSelection,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Picture() is not null,
            Execute = (_, _) =>
            {
                if (Picture() is not null) open();
                return Task.CompletedTask;
            },
        };

    private CommandDefinition Image(string id, Func<RasterImageObject, CancellationToken, Task<RasterImageObject?>> change) =>
        Editing(id) with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            RequiredSelection = FolioObjectCommands.ObjectSelection,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Picture() is not null,
            Execute = async (_, ct) =>
            {
                if (Editor is not { SelectedObjectId: { } id } editor || Picture() is not { } image) return;
                if (await change(image, ct).ConfigureAwait(true) is not { } changed || editor.Document.Objects.Find(id) is null) return;
                editor.SelectObject(id);
                objects.Replace(editor, _ => changed);
            },
        };

    private async Task CompressAsync(CancellationToken ct)
    {
        if (Editor is not { SelectedObjectId: { } id } editor || objects.Selected(editor) is not { Content: EmbeddedContent { Value: RasterImageObject image } } item) return;
        var pictures = editor.Document.Objects.All
            .Where(each => each.Content is EmbeddedContent { Value: RasterImageObject })
            .Select(each => new CompressiblePicture(each.Id, (RasterImageObject)((EmbeddedContent)each.Content).Value, each.Size))
            .ToList();
        if (await compression.CompressAsync(new CompressiblePicture(id, image, item.Size), pictures, ct).ConfigureAwait(true) is not { } changed) return;
        objects.ReplaceContents(editor, changed.ToDictionary(pair => pair.Key, pair => (EmbeddedObject)pair.Value, StringComparer.Ordinal));
    }

    private Task SizeCheckAsync()
    {
        if (Editor is not { } editor) return Task.CompletedTask;
        var lines = new List<string>();
        foreach (var item in editor.Document.Objects.All)
        {
            if (item.Content is not EmbeddedContent { Value: RasterImageObject image } || images.PixelSize(image.Data.ToArray()) is not { } size) continue;
            var inches = item.Size.Width.Value / 1440.0;
            if (inches <= 0) continue;
            var dpi = size.Width / inches;
            if (dpi < MinimumDpi) lines.Add(texts.Format("folio.imageCheck.low", item.Name ?? image.Name ?? item.Id, Math.Round(dpi)));
        }
        var message = texts.Format(lines.Count == 0 ? "imageCheck.ok" : "imageCheck.header", MinimumDpi);
        status.Report(
            lines.Count == 0 ? message : message + " " + string.Join("; ", lines),
            lines.Count == 0 ? PulseOffice.UI.Controls.Notifications.NotificationSeverity.Info : PulseOffice.UI.Controls.Notifications.NotificationSeverity.Warning);
        return Task.CompletedTask;
    }
}
