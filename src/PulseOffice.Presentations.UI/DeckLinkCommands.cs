using PulseOffice.Document.Embedding;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Drawing.Assets;
using PulseOffice.Exchange;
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
    IDeckRangeLinks ranges,
    PulseOffice.Shell.IRangeLinkApprovals approvals,
    PulseOffice.Shell.IDocumentWorkspace workspace,
    ITextCatalog texts) : DeckCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("deck.insert.imageLink") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target?.CurrentSlide() is not null,
            Execute = (_, ct) => InsertAsync(ct),
        },
        Prototype("deck.edit.links") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Linked().Any() || Ranges().Count > 0,
            UnavailableReasonKeyWhen = _ => (Linked().Any() || Ranges().Count > 0) ? null : "palette.unavailable.noLinks",
            Execute = (_, ct) => ManageAsync(ct),
        },
        Prototype("deck.tools.updateLinks") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Ranges().Count > 0,
            Execute = (_, ct) => UpdateAsync(Ranges(), ct),
        },
    ];

    private IReadOnlyList<LinkedRange> Ranges() => Context.Target is { } target ? ranges.Links(target.Deck) : [];

    private async Task UpdateAsync(IReadOnlyList<LinkedRange> wanted, CancellationToken ct)
    {
        if (Context.Target is not { } t || wanted.Count == 0) return;
        var document = workspace.Active;
        var readings = await rangeLinks.ReadAsync(wanted, ct).ConfigureAwait(true);
        if (Context.Target != t) return;
        approvals.Approve(document, wanted.Select(range => range.Link));
        var updated = ranges.Apply(t.Deck, t.Actions, readings);
        var missing = wanted.Where(range => readings.All(reading => reading.Range.Id != range.Id)).Select(range => rangeLinks.Name(range.Link)).ToList();
        status.Report(missing.Count == 0
                ? texts.Format("links.range.updated", updated)
                : texts.Format("links.range.missing", string.Join(", ", missing)),
            missing.Count == 0 ? NotificationSeverity.Success : NotificationSeverity.Warning);
    }

    private async Task RangeLinkAsync(DeckTarget t, ExternalLinkRequest request, CancellationToken ct)
    {
        var all = Ranges();
        if (all.FirstOrDefault(range => range.Id == request.Id) is not { } range) return;
        switch (request.Action)
        {
            case ExternalLinkAction.Update:
                await UpdateAsync([range], ct).ConfigureAwait(true);
                break;
            case ExternalLinkAction.ChangeSource:
                if (await rangeLinks.ChangeSourceAsync(range.Link, ct).ConfigureAwait(true) is not { } moved) return;
                ranges.Relink(t.Deck, t.Actions, new Dictionary<string, SheetRangeLink?> { [range.Id] = moved });
                await UpdateAsync([range with { Link = moved }], ct).ConfigureAwait(true);
                break;
            case ExternalLinkAction.Refresh or ExternalLinkAction.RefreshAll:
                var chosen = (request.Action == ExternalLinkAction.RefreshAll ? all : [range]).Select(item => item with { Link = item.Link with { Refresh = request.Refresh } }).ToList();
                ranges.Relink(t.Deck, t.Actions, chosen.ToDictionary(item => item.Id, item => (SheetRangeLink?)item.Link));
                approvals.Approve(workspace.Active, chosen.Select(item => item.Link));
                status.Report(texts.Format("links.refresh.changed", chosen.Count), NotificationSeverity.Success);
                break;
            default:
                ranges.Relink(t.Deck, t.Actions, new Dictionary<string, SheetRangeLink?> { [range.Id] = null });
                break;
        }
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
        string? selected = null;
        while (Context.Target is { } t)
        {
            var linked = Linked().ToList();
            var described = links.Describe(linked.Select(entry =>
                (entry.Element.Id, $"{texts["links.slide"]} {t.Deck.Slides.ToList().IndexOf(entry.Slide) + 1} · {Path.GetFileName(entry.Image.LinkPath)}", entry.Image)))
                .Concat(rangeLinks.Describe(Ranges()).Select(link => link with { Name = $"{texts["links.slide"]} {ranges.SlideOf(t.Deck, link.Id)} · {link.Name}" }))
                .ToList();
            if (await links.ChooseAsync(described, "command.deck.edit.links.title", ct, selected).ConfigureAwait(true) is not { } request) return;
            selected = request.Id;
            if (Ranges().Any(range => range.Id == request.Id))
            {
                await RangeLinkAsync(t, request, ct).ConfigureAwait(true);
                if (!Linked().Any() && Ranges().Count == 0) return;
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
            if (!Linked().Any() && Ranges().Count == 0) return;
        }
    }
}
