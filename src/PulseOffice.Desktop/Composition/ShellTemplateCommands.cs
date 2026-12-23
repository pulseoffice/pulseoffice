using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Desktop.Composition;

public sealed class ShellTemplateCommands(
    IDocumentWorkspace workspace,
    IDocumentOperationsCatalog operations,
    IDocumentOpenRouter openRouter,
    IFileDialogService files,
    IDialogService dialogs,
    IStatusBarService status,
    ITextCatalog texts,
    ITemplateLibrary library,
    PulseOffice.UI.Controls.Galleries.IGalleryNavigator navigator,
    PulseOffice.UI.Controls.Printing.IPageCanvasFactory canvases,
    IDocumentCopyWriter copies,
    IShellLaunch launch)
{
    private string Folder => library.Folder;

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        new CommandDefinition
        {
            Id = new CommandId("shell.file.templates"),
            MenuPath = "file",
            Surface = CommandSurface.Advanced,
            Execute = (_, ct) => NewFromTemplateAsync(null, ct),
        },

        .. PulseOffice.Foundation.Modules.ModuleIdentity.All.Select(identity => new CommandDefinition
        {
            Id = new CommandId($"shell.file.templates.{identity.Kind.ToString().ToLowerInvariant()}"),
            MenuPath = "file",
            Surface = CommandSurface.Advanced,
            Execute = (_, ct) => NewFromTemplateAsync(identity.Kind, ct),
        }),

        new CommandDefinition
        {
            Id = new CommandId("shell.file.openTemplate"),
            MenuPath = "file",
            Surface = CommandSurface.Advanced,
            Execute = (_, ct) => EditTemplateAsync(ct),
        },

        new CommandDefinition
        {
            Id = new CommandId("shell.file.saveAsTemplate"),
            MenuPath = "file",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => operations.For(workspace.Active) is not null,
            Execute = (_, ct) => SaveAsTemplateAsync(ct),
        },
    ];

    private IReadOnlyList<string> TemplateExtensions => library.Extensions;

    private async Task NewFromTemplateAsync(PulseOffice.Foundation.Modules.ModuleKind? only, CancellationToken ct)
    {
        Directory.CreateDirectory(Folder);

        var entries = library.Entries();
        var found = only is null || entries.Any(entry => entry.Module == only) ? entries : [];
        var cards = found.Select(entry =>
        {
            var identity = PulseOffice.Foundation.Modules.ModuleIdentity.For(entry.Module);
            return new PulseOffice.UI.Controls.Templates.TemplateCard(
                entry.Path, entry.Name, entry.Module.ToString(), identity.BrandName, identity.AccentHex, entry.BuiltIn ? null : entry.Modified,
                () => library.FirstPages(entry), entry.Category);
        }).ToList();

        var chosen = await dialogs.ShowAsync<PulseOffice.UI.Controls.Templates.TemplateCard>(
            new PulseOffice.UI.Controls.Templates.TemplateGalleryView(
                cards, texts, navigator, canvases, emptyHint: new PulseOffice.UI.Controls.Templates.TemplateFolderHint(Folder, OpenFolder),
                initialModule: only?.ToString()),
            new DialogOptions { TitleKey = "command.shell.file.templates.title", PreferredWidth = 900, Accent = only ?? PulseOffice.Foundation.Modules.ModuleKind.Shell }, ct).ConfigureAwait(true);

        if (chosen is null) return;

        if (library.ModuleFor(chosen.Key) is null || !await openRouter.OpenAsNewAsync(chosen.Key, ct).ConfigureAwait(true))
            status.Report(texts.Format("template.unreadable", Path.GetFileName(chosen.Key)), NotificationSeverity.Error);
    }

    private void OpenFolder()
    {
        Directory.CreateDirectory(Folder);
        var opened = launch.Launch(Folder);
        if (!opened.Succeeded)
            status.Report(texts.Format("template.empty.openFailed", Folder), NotificationSeverity.Warning);
    }

    private async Task EditTemplateAsync(CancellationToken ct)
    {
        Directory.CreateDirectory(Folder);

        var chosen = await files.OpenFileInAsync(
            texts["template.open.title"],
            [new FileFilter(texts["template.filter"], [.. TemplateExtensions.Select(extension => "*" + extension)])],
            Folder,
            ct).ConfigureAwait(true);

        if (chosen is null) return;

        await using (chosen.ConfigureAwait(true))
            await openRouter.EditAsync(chosen.Path, ct).ConfigureAwait(true);
    }

    private async Task<bool> ConfirmReplaceAsync(string fileName, CancellationToken ct)
    {
        var chosen = await dialogs.ShowAsync<object>(
            new ChoicePromptView(
                texts.Format("template.exists", fileName),
                Folder,
                [
                    new PromptChoice(texts["template.replace"], true),
                    new PromptChoice(texts["prompt.cancel"], false, IsDefault: true, IsCancel: true),
                ],
                texts),
            new DialogOptions { TitleKey = "command.shell.file.saveAsTemplate.title" },
            ct).ConfigureAwait(true);

        return chosen is true;
    }

    private static string SafeName(string typed) =>
        string.Concat(typed.Split(Path.GetInvalidFileNameChars())).Trim().TrimStart('.');

    private async Task SaveAsTemplateAsync(CancellationToken ct)
    {
        if (workspace.Active is not { } document || operations.For(document) is not { } module) return;

        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(
                texts.Format("template.save.explanation", PulseOffice.UI.Controls.Text.WrappablePath.Of(Folder)),
                [
                    new TextField("name", texts["template.name"], module.SuggestedName(document)),
                    new TextField("category", texts["template.category"], string.Empty),
                    .. module.OfficeTemplateExtension is { } office
                        ? new FormField[] { new ChoiceField("format", texts["template.format"], [$"OpenDocument (.{module.TemplateExtension})", $"Office (.{office})"]) }
                        : [],
                ],
                texts),
            new DialogOptions { TitleKey = "command.shell.file.saveAsTemplate.title" }, ct).ConfigureAwait(true);

        if (values is null) return;

        var name = SafeName((string)values["name"]);
        if (name.Length == 0) return;
        var category = values.TryGetValue("category", out var typed) ? SafeName(typed as string ?? string.Empty) : string.Empty;
        var folder = category.Length == 0 ? Folder : Path.Combine(Folder, category);

        document.CommitPendingEdits();
        Directory.CreateDirectory(folder);
        var asOffice = values.TryGetValue("format", out var format) && Convert.ToInt64(format, System.Globalization.CultureInfo.InvariantCulture) == 1;
        var path = Path.Combine(folder, $"{name}.{(asOffice ? module.OfficeTemplateExtension : module.TemplateExtension)}");
        if (File.Exists(path) && !await ConfirmReplaceAsync(Path.GetFileName(path), ct).ConfigureAwait(true)) return;

        var outcome = copies.Write(document, path);
        status.Report(outcome switch
        {
            DocumentCopyOutcome.Failed => texts["template.failed"],
            DocumentCopyOutcome.WrittenWithoutPassword => texts.Format("status.save.passwordOdfOnly", Path.GetFileName(path)),
            _ => texts.Format("template.saved", Path.GetFileName(path)),
        }, outcome switch
        {
            DocumentCopyOutcome.Failed => NotificationSeverity.Error,
            DocumentCopyOutcome.WrittenWithoutPassword => NotificationSeverity.Warning,
            _ => NotificationSeverity.Success,
        });
    }
}
