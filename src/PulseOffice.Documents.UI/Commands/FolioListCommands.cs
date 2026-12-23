using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.TextFormat;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.UI.Commands;

public interface IFolioListForms
{
    IReadOnlyList<FormTab> ListTabs(StyleSheet sheet, string listStyle, int level, string? language);

    (string Style, IReadOnlyList<ListLevel> Levels, int Index, bool Apply) ReadList(StyleSheet sheet, string listStyle, IReadOnlyDictionary<string, object> values);

    IReadOnlyList<FormTab> OutlineTabs(ListStyle outline, string? language);

    ListStyle ReadOutline(ListStyle outline, IReadOnlyDictionary<string, object> values);
}

public sealed class FolioListForms(IListFormatTabs shared, ITextCatalog texts) : IFolioListForms
{
    private readonly ListNumbering[] _all = Enum.GetValues<ListNumbering>();

    public IReadOnlyList<FormTab> ListTabs(StyleSheet sheet, string listStyle, int level, string? language) =>
        [shared.Tab(ListRequest(sheet, listStyle, level) with { Language = language }, [new CheckField("apply", texts["folio.list.apply"], true)])];

    public (string Style, IReadOnlyList<ListLevel> Levels, int Index, bool Apply) ReadList(StyleSheet sheet, string listStyle, IReadOnlyDictionary<string, object> values)
    {
        var style = sheet.List.Find(listStyle) ?? sheet.List.All[0];
        var answer = shared.Read(ListRequest(sheet, style.Name, 0), values);
        return (style.Name, Merge(style.Levels, answer.Levels), answer.Level, values.Flag("apply"));
    }

    public IReadOnlyList<FormTab> OutlineTabs(ListStyle outline, string? language) => [shared.Tab(OutlineRequest(outline) with { Language = language }, [])];

    public ListStyle ReadOutline(ListStyle outline, IReadOnlyDictionary<string, object> values) =>
        new(outline.Name, Merge(outline.Levels, shared.Read(OutlineRequest(outline), values).Levels));

    private ListFormatRequest ListRequest(StyleSheet sheet, string listStyle, int level)
    {
        var levels = (sheet.List.Find(listStyle) ?? sheet.List.All[0]).Levels;
        return new ListFormatRequest([.. levels.Select(Format)], Math.Clamp(level, 0, levels.Count - 1), _all, ListFeatures.All);
    }

    private ListFormatRequest OutlineRequest(ListStyle outline) =>
        new([.. outline.Levels.Select(Format)], 0, [.. _all.Where(numbering => numbering != ListNumbering.Bullet)],
            ListFeatures.Affixes | ListFeatures.Start | ListFeatures.DisplayLevels | ListFeatures.Separator | ListFeatures.Indents
            | ListFeatures.Follow | ListFeatures.Alignment | ListFeatures.Restart, ListSampleMode.Headings);

    private ListLevelFormat Format(ListLevel level) => new((ListNumbering)(int)level.Format)
    {
        Bullet = level.Bullet,
        Prefix = level.Prefix,
        Suffix = level.Suffix,
        Start = level.StartAt,
        DisplayLevels = level.DisplayLevels,
        Separator = level.Separator,
        Indent = level.Indent,
        Hanging = level.Hanging,
        Picture = level.Picture,
        Follow = (ListLabelSpacing)(int)level.Follow,
        Alignment = (ListLabelAlignment)(int)level.Alignment,
        RestartAfter = level.RestartAfter,
    };

    private IReadOnlyList<ListLevel> Merge(IReadOnlyList<ListLevel> existing, IReadOnlyList<ListLevelFormat> edited) =>
        [.. existing.Select((level, index) => index >= edited.Count ? level : level with
        {
            Format = (NumberFormat)(int)edited[index].Numbering,
            Bullet = edited[index].Bullet,
            Prefix = edited[index].Prefix,
            Suffix = edited[index].Suffix,
            StartAt = edited[index].Start,
            DisplayLevels = edited[index].DisplayLevels,
            Separator = edited[index].Separator,
            Separators = edited[index].Separator == level.Separator ? level.Separators : [],
            Indent = edited[index].Indent,
            Hanging = edited[index].Hanging,
            Picture = edited[index].Picture,
            Follow = (ListLabelFollow)(int)edited[index].Follow,
            Alignment = (ListNumberAlignment)(int)edited[index].Alignment,
            RestartAfter = edited[index].RestartAfter,
        })];
}

public sealed class FolioListCommands(IActiveFolioContext context, IListEditing lists, IStyleEditing styles, IFolioListForms forms, ITabbedForms dialogs)
    : FolioCommandSet(context)
{
    private readonly IReadOnlyList<(string Id, string Style)> _styles =
    [
        ("folio.list.style.bullet", DefaultStyleNames.List1),
        ("folio.list.style.number", DefaultStyleNames.Numbering123),
        ("folio.list.style.alpha", DefaultStyleNames.NumberingAbcUpper),
        ("folio.list.style.alphaLow", DefaultStyleNames.NumberingAbc),
        ("folio.list.style.roman", DefaultStyleNames.NumberingIvxUpper),
        ("folio.list.style.romanLow", DefaultStyleNames.NumberingIvx),
    ];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Shift("folio.list.demote", 1, false, null),
        Shift("folio.list.promote", -1, false, null),
        Shift("folio.list.demoteSubpoints", 1, true, null),
        Shift("folio.list.promoteSubpoints", -1, true, null),
        Move("folio.list.moveUp", -1, false, "Ctrl+Alt+Up"),
        Move("folio.list.moveDown", 1, false, "Ctrl+Alt+Down"),
        Move("folio.list.moveUpSubpoints", -1, true, null),
        Move("folio.list.moveDownSubpoints", 1, true, null),
        InList("folio.list.unnumbered") with
        {
            CheckedWhen = _ => Editor?.CurrentParagraph() is { ListStyleName: not null, ListHeader: true },
            Execute = (_, _) => Run(editor => lists.SetNumbered(editor.Document, editor.History, editor.ParagraphRange(), editor.CurrentParagraph().ListHeader)),
        },
        InList("folio.list.restart") with
        {
            CheckedWhen = _ => Editor?.CurrentParagraph().ListRestart is not null,
            Execute = (_, _) => Run(editor =>
            {
                var current = editor.CurrentParagraph();
                var start = editor.Document.Styles.List.Find(current.ListStyleName)?.Level(current.BulletLevel).StartAt ?? 1;
                lists.Restart(editor.Document, editor.History, editor.ParagraphRange(), current.ListRestart is null ? start : null);
            }),
        },
        ParagraphEditing("folio.list.continue") with
        {
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ParagraphLocked() && lists.CanContinue(editor.Document, editor.ParagraphRange()),
            Execute = (_, _) => Run(editor => lists.Continue(editor.Document, editor.History, editor.ParagraphRange())),
        },
        ParagraphEditing("folio.list.none") with
        {
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ParagraphLocked() && editor.EffectiveParagraph().ListStyleName is not null,
            Execute = (_, _) => Run(editor => editor.Services.Editor.SetList(editor.Document, editor.History, editor.ParagraphRange(), null, 0)),
        },
        Jump("folio.list.nextInLevel", 1),
        Jump("folio.list.previousInLevel", -1),
        .. _styles.Select(ApplyStyle),
        ParagraphEditing("folio.list.bulletsNumbering") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => ListAsync(ct) },
        ParagraphEditing("folio.list.chapterNumbering") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => OutlineAsync(ct) },
    ];

    private CommandDefinition InList(string id) =>
        ParagraphEditing(id) with
        {
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ParagraphLocked() && editor.CurrentParagraph().ListStyleName is not null,
        };

    private CommandDefinition Shift(string id, int delta, bool withSubpoints, string? gesture) =>
        ParagraphEditing(id) with
        {
            DefaultGesture = gesture,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ParagraphLocked() && (editor.CurrentParagraph().ListStyleName is not null || editor.EffectiveParagraph().OutlineLevel is not null),
            Execute = (_, _) => Run(editor => lists.ShiftLevel(editor.Document, editor.History, editor.ParagraphRange(), delta, withSubpoints)),
        };

    private CommandDefinition Move(string id, int direction, bool withSubpoints, string? gesture) =>
        ParagraphEditing(id) with
        {
            DefaultGesture = gesture,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ParagraphLocked() && lists.CanMove(editor.Document, editor.ParagraphRange(), direction, withSubpoints),
            Execute = (_, _) => Run(editor => lists.Move(editor.Document, editor.History, editor.ParagraphRange(), direction, withSubpoints)),
        };

    private CommandDefinition Jump(string id, int direction) =>
        Viewing(id) with
        {
            EnabledWhen = _ => Editor is { } editor && lists.NextInLevel(editor.Document, editor.Caret.ParagraphId, direction) is not null,
            Execute = (_, _) =>
            {
                if (Editor is { } editor && lists.NextInLevel(editor.Document, editor.Caret.ParagraphId, direction) is { } target)
                    editor.PlaceCaret(new DocumentPosition(target, 0), false);
                return Task.CompletedTask;
            },
        };

    private CommandDefinition ApplyStyle((string Id, string Style) entry) =>
        ParagraphEditing(entry.Id) with
        {
            CheckedWhen = _ => Editor?.EffectiveParagraph().ListStyleName == entry.Style,
            Execute = (_, _) => Run(editor =>
            {
                if (!editor.Document.Styles.List.Contains(entry.Style)) return;
                var current = editor.CurrentParagraph();
                editor.Services.Editor.SetList(editor.Document, editor.History, editor.ParagraphRange(), editor.EffectiveParagraph().ListStyleName == entry.Style ? null : entry.Style, current.BulletLevel);
            }),
        };

    private Task Run(Action<FolioEditor> change)
    {
        if (Editor is { } editor) editor.Change(() => change(editor));
        return Task.CompletedTask;
    }

    private async Task ListAsync(CancellationToken ct)
    {
        if (Editor is not { } editor || editor.Document.Styles.List.All.Count == 0) return;
        var current = editor.CurrentParagraph();
        var sheet = editor.Document.Styles;
        var style = current.ListStyleName ?? editor.EffectiveParagraph().ListStyleName ?? DefaultStyleNames.Numbering123;
        if (await dialogs.AskAsync("command.folio.list.bulletsNumbering.title", forms.ListTabs(sheet, style, current.BulletLevel, editor.Document.Language), ct).ConfigureAwait(true) is not { } values) return;
        var (name, levels, index, apply) = forms.ReadList(sheet, style, values);
        editor.Change(() =>
        {
            using var transaction = editor.History.BeginTransaction("bullets-numbering");
            if (sheet.List.Find(name) is { } found && !found.Levels.SequenceEqual(levels))
                styles.Change(editor.Document, editor.History, sheet.List, name, list => list.Levels = levels, "list-style");
            if (apply) editor.Services.Editor.SetList(editor.Document, editor.History, editor.ParagraphRange(), name, index);
        });
    }

    private async Task OutlineAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        var outline = editor.Document.Styles.Outline;
        if (await dialogs.AskAsync("command.folio.list.chapterNumbering.title", forms.OutlineTabs(outline, editor.Document.Language), ct).ConfigureAwait(true) is not { } values) return;
        var changed = forms.ReadOutline(outline, values);
        if (changed.Levels.SequenceEqual(outline.Levels)) return;
        editor.Change(() => styles.ChangeOutline(editor.Document, editor.History, changed, "chapter-numbering"));
    }
}
