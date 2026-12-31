using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioPageCommands(IActiveFolioContext context, IFolioPageStyles pages, IFolioPageDialog dialog, PulseOffice.Documents.Editing.IStyleEditing styles, ITextCatalog texts, IFolioHeaderTarget headers,
    PulseOffice.UI.Controls.Pages.IMarginPresetCatalog? marginPresets = null)
    : FolioCommandSet(context)
{
    private readonly IReadOnlyList<PulseOffice.UI.Controls.Pages.MarginPreset> _margins =
        (marginPresets ?? new PulseOffice.UI.Controls.Pages.MarginPresetCatalog(new PulseOffice.UI.Controls.Fields.MeasureUnits())).Presets("cm", mirrored: false);

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Orientation("folio.page.portrait", PageOrientation.Portrait),
        Orientation("folio.page.landscape", PageOrientation.Landscape),
        Editing("folio.page.margins") with
        {
            RibbonControl = new ChoiceSpec(MarginChoices, () => Editor is { } editor ? MarginKey(pages.Read(pages.Current(editor)).Margins) ?? CustomMargins : null)
            {
                MoreCommandId = "folio.page.setup",
                Width = 96,
            },
            Execute = (ctx, ct) => ctx.Argument is string key && _margins.FirstOrDefault(entry => entry.Key == key) is { } chosen
                ? Change(geometry => geometry with { Margins = new Margins(Twip.FromCentimeters(chosen.Margins.Left), Twip.FromCentimeters(chosen.Margins.Top), Twip.FromCentimeters(chosen.Margins.Right), Twip.FromCentimeters(chosen.Margins.Bottom)) }, "page-margins")
                : SetupAsync(ct),
        },
        Editing("folio.page.columns") with
        {
            RibbonControl = new ChoiceSpec(ColumnChoices, () => Editor is { } editor ? pages.Read(pages.Current(editor)).Columns.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) : null)
            {
                MoreCommandId = "folio.page.columnsDialog",
                Width = 112,
            },
            Execute = (ctx, ct) => ctx.Argument is string key && int.TryParse(key, System.Globalization.CultureInfo.InvariantCulture, out var count)
                ? Change(geometry => geometry with { Columns = Columns(count) }, "page-columns")
                : SetupAsync(ct, FolioPageTab.Columns),
        },
        Editing("folio.page.setup") with { Execute = (_, ct) => SetupAsync(ct) },
        Editing("folio.page.borders") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => SetupAsync(ct, FolioPageTab.Borders) },
        Editing("folio.page.columnsDialog") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => SetupAsync(ct, FolioPageTab.Columns) },
        Editing("folio.page.watermark") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => SetupAsync(ct, FolioPageTab.Watermark) },
        Editing("folio.page.headerFormat") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => SetupAsync(ct, FolioPageTab.Header) },
        Editing("folio.page.footerFormat") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => SetupAsync(ct, FolioPageTab.Footer) },
        Region("folio.page.header", style => style.Header, PulseOffice.Documents.Styles.DefaultStyleNames.Header),
        Region("folio.page.footer", style => style.Footer, PulseOffice.Documents.Styles.DefaultStyleNames.Footer),
    ];

    private CommandDefinition Region(string id, Func<PulseOffice.Documents.Styles.PageStyle, PulseOffice.Documents.Styles.HeaderFooterContent> region, string paragraphStyle) =>
        Editing(id) with
        {
            CheckedWhen = _ => Editor is { } editor && region(pages.Current(editor)).Enabled,
            Execute = (_, _) =>
            {
                if (Editor is not { } editor) return Task.CompletedTask;
                var name = pages.Current(editor).Name;
                editor.Change(() => styles.Change(editor.Document, editor.History, editor.Document.Styles.Page, name, style => Toggle(editor, region(style), paragraphStyle), id));
                editor.RegionPage = headers.CaretPage(editor);
                if (pages.Current(editor) is var current && region(current) is { Enabled: true } shown && headers.Shown(editor, current, shown).Blocks.OfType<ParagraphBlock>().LastOrDefault() is { } last)
                    editor.Select(new PulseOffice.Documents.Editing.DocumentPosition(last.Id, last.Length), new PulseOffice.Documents.Editing.DocumentPosition(last.Id, last.Length));
                return Task.CompletedTask;
            },
        };

    private void Toggle(FolioEditor editor, PulseOffice.Documents.Styles.HeaderFooterContent region, string paragraphStyle)
    {
        region.Enabled = !region.Enabled;
        if (!region.Enabled) return;
        foreach (var variant in new[] { region.Default, region.First, region.Even }.OfType<PulseOffice.Documents.Blocks.BlockContainer>())
            if (!variant.Blocks.OfType<ParagraphBlock>().Any())
                variant.Add(new ParagraphBlock(editor.Document.NextId("p"), string.Empty, paragraphStyle));
    }

    private CommandDefinition Orientation(string id, PageOrientation orientation) =>
        Editing(id) with
        {
            CheckedWhen = _ => Editor is { } editor && pages.Current(editor).Orientation == orientation,
            Execute = (_, _) => Change(geometry => geometry with { Orientation = orientation }, "page-orientation"),
        };

    private async Task SetupAsync(CancellationToken ct, FolioPageTab tab = FolioPageTab.Page)
    {
        if (Editor is not { } editor) return;
        await dialog.EditAsync(editor, pages.Current(editor).Name, ct, tab).ConfigureAwait(true);
    }

    private Task Change(Func<PageGeometry, PageGeometry> change, string description)
    {
        if (Editor is { } editor) pages.Change(editor, change, description);
        return Task.CompletedTask;
    }

    private SectionColumns Columns(int count) =>
        count <= 1 ? SectionColumns.Single : new SectionColumns(Math.Clamp(count, 1, 10), Twip.FromCentimeters(1.25));

    private IReadOnlyList<RibbonChoice> MarginChoices() =>
        [.. _margins.Select(entry => new RibbonChoice(entry.Key, texts[$"folio.page.margins.{entry.Key}"])), new RibbonChoice(CustomMargins, texts["folio.page.margins.custom"])];

    private const string CustomMargins = "custom";

    private IReadOnlyList<RibbonChoice> ColumnChoices() =>
        [.. Enumerable.Range(1, 3).Select(count => new RibbonChoice(count.ToString(System.Globalization.CultureInfo.InvariantCulture), texts[$"folio.page.columns.{count}"]))];

    private string? MarginKey(Margins margins) =>
        _margins.FirstOrDefault(entry => Near(entry.Margins.Left, margins.Left) && Near(entry.Margins.Right, margins.Right) && Near(entry.Margins.Top, margins.Top) && Near(entry.Margins.Bottom, margins.Bottom))?.Key;

    private bool Near(double centimetres, Twip value) => Math.Abs(centimetres - value.ToCentimeters()) < 0.02;
}
