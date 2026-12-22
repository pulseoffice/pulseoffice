using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.StyleCatalog;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioTitlePageCommands(IActiveFolioContext context, ITitlePages titles, IFolioToolOptions options, IFolioStyleNames names, IStyleEditing styleEditing, IStatusBarService status, ITextCatalog texts)
    : FolioCommandSet(context)
{
    private OptionFeedback Feedback => new(status, texts);

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        TitlePage("folio.format.titlePage", insert: true),
        TitlePage("folio.format.titlePage.convert", insert: false),
        EditingOption(Option("folio.format.titlePage.count", () => options.TitlePageCount, value => options.TitlePageCount = value, [1, 2, 3], 1, 20, () => Feedback.ValueNeeded())),
        EditingOption(Viewing("folio.format.titlePage.style")) with
        {
            Surface = CommandSurface.Ribbon,
            RibbonControl = new ChoiceSpec(StyleChoices, () => StyleName(Styles())) { Width = 120 },
            Execute = (ctx, _) =>
            {
                if (ctx.Argument is string style) options.TitlePageStyle = style;
                else Feedback.ValueNeeded();
                return Task.CompletedTask;
            },
        },
        EditingOption(Viewing("folio.format.titlePage.restart")) with
        {
            Surface = CommandSurface.Ribbon,
            CheckedWhen = _ => options.TitlePageRestart,
            Execute = (_, _) =>
            {
                options.TitlePageRestart = !options.TitlePageRestart;
                return Task.CompletedTask;
            },
        },
        EditingOption(Option("folio.format.titlePage.start", () => options.TitlePageStart, value => options.TitlePageStart = value, [0, 1, 2], 0, 9999, () => Feedback.ValueNeeded()) with
        {
            EnabledWhen = _ => Editor is not null && options.TitlePageRestart,
        }),
    ];

    private CommandDefinition TitlePage(string id, bool insert) =>
        Editing(id) with
        {
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && titles.CanStart(editor.Document),
            Execute = (_, _) => Apply(insert),
        };

    private List<string> Styles()
    {
        var styles = Editor?.Document.Styles.Page.All.Select(style => style.Name).ToList() ?? [];
        if (!styles.Contains(DefaultStyleNames.FirstPage)) styles.Add(DefaultStyleNames.FirstPage);
        return styles;
    }

    private string StyleName(List<string> styles) =>
        options.TitlePageStyle is { } chosen && styles.Contains(chosen) ? chosen : DefaultStyleNames.FirstPage;

    private IReadOnlyList<RibbonChoice> StyleChoices() => [.. Styles().Select(name => new RibbonChoice(name, names.Title(name)))];

    private Task Apply(bool insert)
    {
        if (Editor is not { } editor || !titles.CanStart(editor.Document)) return Task.CompletedTask;
        var count = options.TitlePageCount;
        var settings = new TitlePageSettings(count, StyleName(Styles()), options.TitlePageRestart ? options.TitlePageStart : null);
        var content = insert ? null : ContentStart(editor, count);
        if (!insert && content is null)
        {
            Feedback.Refuse("folio.titlePage.nothingToConvert");
            return Task.CompletedTask;
        }
        using var transaction = editor.History.BeginTransaction("title-page");
        editor.Change(() =>
        {
            EnsureStyle(editor, settings.TitleStyle);
            if (insert) titles.Insert(editor.Document, editor.History, settings);
            else titles.Convert(editor.Document, editor.History, content!, settings);
        });
        return Task.CompletedTask;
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
