using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.StyleCatalog;
using PulseOffice.Formats;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.StylePanels;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioStyleCommands(
    IActiveFolioContext context,
    ISidePanelHost panel,
    IFolioStyleActions actions,
    IFolioStyleDialogs dialogs,
    IStyleEditing styles,
    IFolioForms forms,
    IFileDialogService files,
    ITextDocumentFormatRegistry formats,
    ITextCatalog texts) : FolioCommandSet(context)
{
    public const string PanelKey = "styles";

    private readonly IReadOnlyList<(string Id, string? Style)> _characterStyles =
    [
        ("folio.charStyle.none", null),
        ("folio.charStyle.emphasis", DefaultStyleNames.Emphasis),
        ("folio.charStyle.strong", DefaultStyleNames.StrongEmphasis),
        ("folio.charStyle.quotation", DefaultStyleNames.Quotation),
        ("folio.charStyle.source", DefaultStyleNames.SourceText),
    ];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Viewing("folio.styles.panel") with
        {
            DefaultGesture = "F11",
            Execute = (_, _) =>
            {
                panel.Show(PanelKey);
                return Task.CompletedTask;
            },
        },
        Editing("folio.style.new") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => Run(editor => actions.NewAsync(editor, StyleFamily.Paragraph, ct)) },
        Editing("folio.style.update") with
        {
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && editor.Document.Styles.Paragraph.Contains(editor.CurrentParagraph().StyleName ?? DefaultStyleNames.Standard),
            Execute = (_, _) => Run(editor =>
            {
                actions.Update(editor, StyleFamily.Paragraph);
                return Task.CompletedTask;
            }),
        },
        Editing("folio.style.edit") with
        {
            Surface = CommandSurface.Advanced,
            Execute = (_, ct) => Run(editor => dialogs.EditAsync(editor, StyleFamily.Paragraph, editor.CurrentParagraph().StyleName ?? DefaultStyleNames.Standard, ct)),
        },
        Editing("folio.style.load") with { ReachesOutsideDocument = true, Surface = CommandSurface.Advanced, Execute = (_, ct) => LoadAsync(ct) },
        Prototype("folio.style.export") with { ReachesOutsideDocument = true, Surface = CommandSurface.Advanced, EnabledWhen = _ => Editor is not null, Execute = (_, ct) => ExportAsync(ct) },
        .. _characterStyles.Select(CharacterStyle),
        Editing("folio.format.paintbrush") with
        {
            CheckedWhen = _ => Editor?.Brush.Sample is not null,
            AcceptsDoubleClick = true,
            Execute = (command, _) => Run(editor =>
            {
                var sticky = command.Argument is DoubleClickInvocation;
                var sample = editor.Brush.Sample is not null && !sticky
                    ? null
                    : editor.Services.Brush.Capture(editor.Document, editor.HasSelection ? editor.Selection.Start : editor.Caret);
                editor.Brush.Arm(sample, sticky);
                return Task.CompletedTask;
            }),
        },
    ];

    private CommandDefinition CharacterStyle((string Id, string? Style) entry) =>
        Editing(entry.Id) with
        {
            CheckedWhen = _ => entry.Style is not null && Editor?.EffectiveRun().StyleName == entry.Style,
            Execute = (_, _) => Run(editor =>
            {
                if (entry.Style is null || editor.Document.Styles.Character.Contains(entry.Style))
                    editor.Apply((documents, range) => documents.ApplyCharacterStyle(editor.Document, editor.History, range, entry.Style), editor.CharacterRange());
                return Task.CompletedTask;
            }),
        };

    private Task Run(Func<FolioEditor, Task> action) => Editor is { } editor ? action(editor) : Task.CompletedTask;

    private async Task LoadAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        var filters = formats.ReadableFormats.Select(format => new FileFilter(format.DisplayName, format.Extensions)).ToList();
        await using var chosen = await files.OpenFileAsync(texts["command.folio.style.load.title"], filters, ct).ConfigureAwait(true);
        if (chosen is null) return;
        var values = await forms.AskAsync("command.folio.style.load.title", "folio.styles.load.explanation",
            [
                new CheckField("text", texts["folio.styles.load.text"], true),
                new CheckField("lists", texts["folio.styles.load.lists"], true),
                new CheckField("pages", texts["folio.styles.load.pages"], true),
                new CheckField("frames", texts["folio.styles.load.frames"], true),
                new CheckField("tables", texts["folio.styles.load.tables"], true),
                new CheckField("overwrite", texts["folio.styles.load.overwrite"], false),
            ], ct, 420).ConfigureAwait(true);
        if (values is null) return;
        await using var stream = await chosen.OpenRead(ct).ConfigureAwait(true);
        var copy = new MemoryStream();
        await stream.CopyToAsync(copy, ct).ConfigureAwait(true);
        copy.Position = 0;
        var read = formats.Read(chosen.Path, copy);
        if (read.Value is not { } template) return;
        var categories = (values.Flag("text") ? StyleCategories.Text : StyleCategories.None)
            | (values.Flag("lists") ? StyleCategories.Lists : StyleCategories.None)
            | (values.Flag("pages") ? StyleCategories.Pages : StyleCategories.None)
            | (values.Flag("frames") ? StyleCategories.Frames : StyleCategories.None)
            | (values.Flag("tables") ? StyleCategories.Tables : StyleCategories.None);
        if (categories == StyleCategories.None) return;
        editor.Change(() => styles.Load(editor.Document, editor.History, template.Styles, values.Flag("overwrite"), categories));
    }

    private async Task ExportAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        var native = formats.Native;
        var filters = new List<FileFilter> { new(native.DisplayName, native.Extensions) };
        await using var chosen = await files.SaveFileAsync(texts["command.folio.style.export.title"], texts["folio.styles.export.name"] + native.Extensions[0], filters, ct).ConfigureAwait(true);
        if (chosen is null || formats.WriterFor(chosen.Path) is not { } writer) return;
        var holder = new TextDocument(editor.Document.Styles.Clone()) { InitialPageStyle = editor.Document.InitialPageStyle };
        if (holder.Body.Count == 0) holder.Body.Add(new PulseOffice.Documents.Blocks.ParagraphBlock(holder.NextId("p"), string.Empty));
        await using var stream = await chosen.OpenWrite(ct).ConfigureAwait(true);
        writer.Write(holder, stream);
    }
}
