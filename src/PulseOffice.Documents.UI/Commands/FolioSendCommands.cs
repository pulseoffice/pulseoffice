using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Navigation;
using PulseOffice.Documents.UI.Shell;
using PulseOffice.Localization;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public sealed record FolioSendServices(
    IDocumentOutline Outline,
    IAutoAbstract Abstracts,
    IOutlinePresentation Presentations,
    IFolioDocumentFactory Documents,
    IDocumentWorkspace Workspace,
    IFolioToolOptions Options,
    IStatusBarService Status,
    ITextCatalog Texts);

public sealed class FolioSendCommands(IActiveFolioContext context, FolioSendServices services) : FolioCommandSet(context)
{
    private OptionFeedback Feedback => new(services.Status, services.Texts);

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Viewing("folio.file.outlineToPresentation") with { Surface = CommandSurface.Advanced, Execute = (_, _) => OutlineToPresentation() },
        Viewing("folio.file.abstract") with { Execute = (_, _) => Abstract(presentation: false) },
        Viewing("folio.file.abstractToPresentation") with { Execute = (_, _) => Abstract(presentation: true) },
        Option("folio.file.abstract.levels", () => services.Options.AbstractLevels, value => services.Options.AbstractLevels = value, [1, 2, 3, 4, 5], 1, 10, () => Feedback.ValueNeeded()),
        Option("folio.file.abstract.paragraphs", () => services.Options.AbstractParagraphs, value => services.Options.AbstractParagraphs = value, [0, 1, 2, 3, 5], 0, 20, () => Feedback.ValueNeeded()),
    ];

    private Task OutlineToPresentation()
    {
        if (Editor is not { } editor) return Task.CompletedTask;
        var items = services.Outline.Headings(editor.Document).Select(heading => new OutlineItem(heading.Level, heading.Text)).ToList();
        Report(services.Presentations.Open(Title(editor), items));
        return Task.CompletedTask;
    }

    private Task Abstract(bool presentation)
    {
        if (Editor is not { } editor) return Task.CompletedTask;
        var lines = services.Abstracts.Lines(editor.Document, services.Options.AbstractLevels, services.Options.AbstractParagraphs);
        if (presentation)
        {
            Report(services.Presentations.Open(Title(editor), [.. lines.Select(line => new OutlineItem(line.Level, line.Text))]));
            return Task.CompletedTask;
        }
        if (lines.Count == 0)
        {
            Report(false);
            return Task.CompletedTask;
        }
        var created = services.Documents.CreateFrom(services.Abstracts.Document(lines), services.Texts.FormatPlain("folio.abstract.name", Title(editor)));
        created.MarkModified();
        services.Workspace.Open(created);
        return Task.CompletedTask;
    }

    private string Title(Editing.FolioEditor editor) =>
        editor.Document.Properties.Title is { Length: > 0 } title ? title : Path.GetFileNameWithoutExtension(editor.Document.FileName ?? services.Texts["folio.abstract.untitled"]);

    private void Report(bool opened)
    {
        if (!opened) services.Status.Report(services.Texts["folio.outline.empty"], NotificationSeverity.Warning);
    }
}
