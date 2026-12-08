using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.StyleCatalog;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioTitlePageCommands(IActiveFolioContext context, ITitlePages titles, IFolioForms forms, IFolioStyleNames names, ITextCatalog texts, IStyleEditing styleEditing)
    : FolioCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Editing("folio.format.titlePage") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.ReadOnly() && titles.CanStart(editor.Document),
            Execute = (_, ct) => TitlePageAsync(ct),
        },
    ];

    private async Task TitlePageAsync(CancellationToken ct)
    {
        if (Editor is not { } editor || !titles.CanStart(editor.Document)) return;
        var styles = editor.Document.Styles.Page.All.Select(style => style.Name).ToList();
        if (!styles.Contains(DefaultStyleNames.FirstPage)) styles.Add(DefaultStyleNames.FirstPage);
        var initial = Math.Max(0, styles.IndexOf(DefaultStyleNames.FirstPage));
        FormField[] fields =
        [
            new ChoiceField("mode", texts["folio.titlePage.mode"], [texts["folio.titlePage.insert"], texts["folio.titlePage.convert"]]),
            new NumberField("count", texts["folio.titlePage.count"], 1, 1, 20) { Integer = true },
            new ChoiceField("style", texts["folio.titlePage.style"], [.. styles.Select(names.Title)], initial),
            new CheckField("restart", texts["folio.titlePage.restart"], false),
            new NumberField("start", texts["folio.titlePage.start"], 1, 0, 9999) { Integer = true },
        ];
        if (await forms.AskAsync("command.folio.format.titlePage.title", "folio.titlePage.explanation", fields, ct).ConfigureAwait(true) is not { } values) return;
        var count = (int)Math.Round(values.Number("count", 1));
        var settings = new TitlePageSettings(count, styles[values.Choice("style", styles.Count)],
            values.Flag("restart") ? (int)Math.Round(values.Number("start", 1)) : null);
        var insert = values.Choice("mode", 2) == 0;
        var content = insert ? null : ContentStart(editor, count);
        if (!insert && content is null) return;
        using var transaction = editor.History.BeginTransaction("title-page");
        editor.Change(() =>
        {
            EnsureStyle(editor, settings.TitleStyle);
            if (insert) titles.Insert(editor.Document, editor.History, settings);
            else titles.Convert(editor.Document, editor.History, content!, settings);
        });
    }

    private void EnsureStyle(PulseOffice.Documents.UI.Editing.FolioEditor editor, string name)
    {
        var sheet = editor.Document.Styles.Page;
        if (sheet.Contains(name)) return;
        var current = sheet.Find(editor.Document.InitialPageStyle) ?? sheet.All[0];
        var created = styleEditing.PageCopy(editor.Document, current, name);
        created.Header.Enabled = false;
        created.Footer.Enabled = false;
        created.FirstPageDifferent = false;
        created.EvenPagesDifferent = false;
        created.NextStyleName = current.Name;
        styleEditing.Add(editor.Document, editor.History, sheet, created, "title-page-style");
    }

    private string? ContentStart(PulseOffice.Documents.UI.Editing.FolioEditor editor, int count)
    {
        var pages = editor.Layout.Pages;
        if (count >= pages.Count) return null;
        var before = pages.Take(count).SelectMany(page => page.Lines).Select(line => line.ParagraphId).ToHashSet();
        return pages[count].Lines.Select(line => line.ParagraphId).FirstOrDefault(id => id is not null && !before.Contains(id));
    }
}
