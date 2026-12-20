using PulseOffice.Document.Embedding;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Objects;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Presentations.UI;

public sealed class DeckLinkCommands(
    IActiveDeckContext context,
    IImageLinks links,
    IRasterImageFiles files,
    IStatusBarService status,
    IRangeLinks rangeLinks,
    PulseOffice.Exchange.ICellGridConversions grids,
    ITextCatalog texts) : DeckCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("deck.insert.imageLink") with
        {
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.CurrentSlide() is not null,
            Execute = (_, ct) => InsertAsync(ct),
        },
        Prototype("deck.edit.links") with
        {
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Linked().Any() || LinkedTables().Any(),
            Execute = (_, ct) => ManageAsync(ct),
        },
        Prototype("deck.tools.updateLinks") with
        {
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => LinkedTables().Any(),
            Execute = (_, ct) => UpdateTablesAsync(null, ct),
        },
    ];

    private const string TablePrefix = "t:";

    private IEnumerable<(Slide Slide, ObjectElement Element, DataTableObject Table)> LinkedTables() =>
        Context.Target?.Deck.Slides.SelectMany(slide => slide.Elements.OfType<ObjectElement>()
            .Where(element => element.Content is DataTableObject { RangeLink: not null })
            .Select(element => (slide, element, (DataTableObject)element.Content))) ?? [];

    private async Task UpdateTablesAsync(string? only, CancellationToken ct)
    {
        if (Context.Target is not { } t) return;
        var fresh = new List<(Slide Slide, SlideElement Element)>();
        var missing = new List<string>();
        foreach (var (slide, element, table) in LinkedTables().Where(entry => only is null || entry.Element.Id == only).ToList())
        {
            var link = table.RangeLink!;
            if (await rangeLinks.ReadAsync(link, ct).ConfigureAwait(true) is { } grid)
                fresh.Add((slide, element with { Content = grids.Table(grid, table.Id) with { RangeLink = link, Style = table.Style } }));
            else missing.Add($"{link.Sheet}!{link.Range}");
        }
        if (fresh.Count > 0 && Context.Target == t)
            using (t.Actions.History.BeginTransaction(texts["command.deck.tools.updateLinks.title"]))
                foreach (var (slide, element) in fresh)
                    t.Actions.ReplaceElement(slide, element, "deck.action.links");
        status.Report(missing.Count == 0
                ? texts.Format("links.range.updated", fresh.Count)
                : texts.Format("links.range.missing", string.Join(", ", missing)),
            missing.Count == 0 ? NotificationSeverity.Success : NotificationSeverity.Warning);
    }

    private async Task<bool> TableLinkAsync(string id, ExternalLinkAction action, CancellationToken ct)
    {
        if (Context.Target is not { } t || LinkedTables().FirstOrDefault(entry => entry.Element.Id == id) is not { Table: not null } target) return false;
        switch (action)
        {
            case ExternalLinkAction.Update:
                await UpdateTablesAsync(id, ct).ConfigureAwait(true);
                break;
            case ExternalLinkAction.ChangeSource:
                if (await rangeLinks.ChangeSourceAsync(target.Table.RangeLink!, ct).ConfigureAwait(true) is not { } moved) return true;
                t.Actions.ReplaceElement(target.Slide, target.Element with { Content = target.Table with { RangeLink = moved } }, "deck.action.links");
                await UpdateTablesAsync(id, ct).ConfigureAwait(true);
                break;
            default:
                t.Actions.ReplaceElement(target.Slide, target.Element with { Content = target.Table with { RangeLink = null } }, "deck.action.links");
                break;
        }
        return true;
    }

    private IEnumerable<(Slide Slide, ObjectElement Element, RasterImageObject Image)> Linked() =>
        Context.Target?.Deck.Slides.SelectMany(slide => slide.Elements.OfType<ObjectElement>()
            .Where(element => element.Content is RasterImageObject { LinkPath.Length: > 0 })
            .Select(element => (slide, element, (RasterImageObject)element.Content))) ?? [];

    private async Task InsertAsync(CancellationToken ct)
    {
        if (await files.PickAsync(ct).ConfigureAwait(true) is not { FilePath: { Length: > 0 } path } source) return;
        if (Context.Target?.InsertLinkedImage(source.Data, source.FileName, path) == true)
            status.Report(texts.Format("links.inserted", Path.GetFileName(path)));
    }

    private async Task ManageAsync(CancellationToken ct)
    {
        while (Context.Target is { } t)
        {
            var linked = Linked().ToList();
            var described = links.Describe(linked.Select(entry =>
                (entry.Element.Id, $"{texts["links.slide"]} {t.Deck.Slides.ToList().IndexOf(entry.Slide) + 1} · {Path.GetFileName(entry.Image.LinkPath)}", entry.Image)))
                .Concat(rangeLinks.Describe(LinkedTables().Select(entry => (TablePrefix + entry.Element.Id, entry.Table.RangeLink!))))
                .ToList();
            if (await links.ChooseAsync(described, "command.deck.edit.links.title", ct).ConfigureAwait(true) is not { } request) return;
            if (request.Id.StartsWith(TablePrefix, StringComparison.Ordinal))
            {
                if (!await TableLinkAsync(request.Id[TablePrefix.Length..], request.Action, ct).ConfigureAwait(true)) return;
                if (!Linked().Any() && !LinkedTables().Any()) return;
                continue;
            }
            if (linked.FirstOrDefault(entry => entry.Element.Id == request.Id) is not { Image: not null } target) return;

            RasterImageObject? updated = request.Action switch
            {
                ExternalLinkAction.Update => links.Update(target.Image),
                ExternalLinkAction.ChangeSource => await links.ChangeSourceAsync(target.Image, ct).ConfigureAwait(true),
                _ => links.Break(target.Image),
            };

            if (updated is null)
            {
                status.Report(texts["links.unavailable"], NotificationSeverity.Error);
                continue;
            }

            t.Actions.ReplaceElement(target.Slide, target.Element with { Content = updated }, "deck.action.links");
            if (!Linked().Any() && !LinkedTables().Any()) return;
        }
    }
}
