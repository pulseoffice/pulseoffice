using PulseOffice.Foundation.Modules;
using PulseOffice.Formats;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Commands;

namespace PulseOffice.Presentations.UI;

public sealed class DeckSlideCommands(
    IActiveDeckContext context,
    IFileDialogService files,
    IPresentationFormatRegistry formats,
    ISlideOutlining outlining,
    ITextCatalog texts,
    PulseOffice.UI.Controls.Services.IDialogService dialogs,
    Design.SlideBackgroundServices backgrounds,
    Design.IDeckPanelEditing panels,
    PulseOffice.UI.Controls.Objects.IRasterImageFiles images,
    PulseOffice.UI.Controls.Objects.IChosenFileReader reader,
    PulseOffice.UI.Controls.Services.IStatusBarService status) : DeckCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Move("deck.slide.moveToStart", toStart: true),
        Move("deck.slide.moveToEnd", toStart: false),
        Prototype("deck.slide.insertFromFile") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is not null,
            Execute = (_, ct) => InsertFromFileAsync(ct),
        },
        Prototype("deck.slide.masterBackground") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null && !EditsMaster(t),
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && !EditsMaster(t) && t.CurrentSlide() is { } slide)
                    t.Actions.SetMasterDisplay(slide, !slide.ShowMasterBackground, slide.ShowMasterObjects);
                return Task.CompletedTask;
            },
        },
        Prototype("deck.slide.masterObjects") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null && !EditsMaster(t),
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && !EditsMaster(t) && t.CurrentSlide() is { } slide)
                    t.Actions.SetMasterDisplay(slide, slide.ShowMasterBackground, !slide.ShowMasterObjects);
                return Task.CompletedTask;
            },
        },
        Prototype("deck.slide.summary") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && outlining.Summary(t.Deck.Slides) is not null,
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && outlining.Summary(t.Deck.Slides) is { } summary)
                    t.Actions.InsertOutlineSlides(t.CurrentIndex(),
                        [summary with { Title = texts["deck.slide.summary.title"] }], "command.deck.slide.summary.title");
                return Task.CompletedTask;
            },
        },
        Prototype("deck.slide.expand") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is { } slide && outlining.Expand(slide).Count > 0,
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } slide)
                    t.Actions.InsertOutlineSlides(t.CurrentIndex(), outlining.Expand(slide), "command.deck.slide.expand.title");
                return Task.CompletedTask;
            },
        },
        Prototype("deck.slide.backgroundImage") with
        {
            ReachesOutsideDocument = true,
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, ct) => BackgroundImageAsync(ct),
        },
        Prototype("deck.slide.backgroundFill") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, ct) => BackgroundFillAsync(ct),
        },
        Prototype("deck.slide.clearBackground") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is { } slide && (slide.BackgroundImage is not null || slide.BackgroundFill is not null),
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } slide)
                {
                    if (slide.BackgroundImage is not null) t.Actions.SetBackgroundImage(slide, null);
                    if (slide.BackgroundFill is not null) t.Actions.SetBackgroundFill(slide, null);
                }
                return Task.CompletedTask;
            },
        },
    ];

    private async Task BackgroundFillAsync(CancellationToken ct)
    {
        if (Context.Target is not { } target || target.CurrentSlide() is not { } slide) return;
        var result = await panels.EditAsync<Design.SlideBackgroundResult>(target, "deck.background", texts["deck.action.background"],
            new Design.SlideBackgroundView(target.Deck, slide, backgrounds, inPanel: true),
            preview => target.Actions.SetBackgrounds([slide], preview.Choice), ct).ConfigureAwait(true);
        if (result is null || (!result.AllSlides && !Holds(target, slide))) return;
        target.Actions.SetBackgrounds(result.AllSlides ? [.. target.Deck.Slides] : [slide], result.Choice);
    }

    private async Task BackgroundImageAsync(CancellationToken ct)
    {
        if (Context.Target is not { } target || target.CurrentSlide() is not { } slide) return;

        if (await images.PickAsync(ct).ConfigureAwait(true) is not { } source || !Holds(target, slide)) return;

        target.Actions.SetBackgroundImage(slide, new PulseOffice.Drawing.Assets.RasterImageObject
        {
            Id = Guid.NewGuid().ToString("N"),
            Data = source.Data,
            MediaType = source.MediaType,
            PixelWidth = source.PixelWidth,
            PixelHeight = source.PixelHeight,
        });
    }

    private static bool EditsMaster(DeckTarget target) =>
        target.ViewMode() is DeckViewMode.Master or DeckViewMode.NotesMaster or DeckViewMode.HandoutMaster;

    private CommandDefinition Move(string id, bool toStart) =>
        Prototype(id) with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.SlidesToCopy() is { Count: > 0 } slides
                && (toStart ? t.Deck.IndexOf(slides[^1]) >= slides.Count : t.Deck.IndexOf(slides[0]) < t.Deck.Slides.Count - slides.Count),
            Execute = (_, _) =>
            {
                if (Context.Target is not { } t || t.SlidesToCopy() is not { Count: > 0 } slides) return Task.CompletedTask;
                using var step = t.Actions.History.BeginTransaction(texts[$"command.{id}.title"]);
                foreach (var slide in toStart ? slides.Reverse() : slides)
                    t.Actions.MoveSlide(slide, toStart ? 0 : t.Deck.Slides.Count - 1);
                return Task.CompletedTask;
            },
        };

    private async Task InsertFromFileAsync(CancellationToken ct)
    {
        if (Context.Target is not { } target) return;

        var chosen = await files.OpenFileAsync(
            texts["deck.slide.insertFromFile.title"],
            [new FileFilter(texts["file.presentation"], [".odp", ".pptx"])],
            ct).ConfigureAwait(true);
        if (chosen is null) return;

        var content = await reader.ReadAsync(chosen, reader.DocumentLimit, ct).ConfigureAwait(true);
        if (!content.Succeeded)
        {
            status.Report(content.Status == PulseOffice.UI.Controls.Objects.ChosenFileReadStatus.TooLarge
                ? texts.Format("deck.slide.insertFromFile.tooLarge", chosen.Name, reader.DocumentLimit / (1024 * 1024))
                : texts.Format("deck.slide.insertFromFile.unreadable", chosen.Name), PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
            return;
        }

        using var buffer = new MemoryStream(content.Bytes, writable: false);
        var result = formats.Read(chosen.Path, buffer);
        if (!result.Succeeded || result.Value is not { } imported || imported.Slides.Count == 0)
        {
            status.Report(texts.Format("deck.slide.insertFromFile.unreadable", chosen.Name), PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
            return;
        }

        var keep = await dialogs.ShowAsync<object>(
            new PulseOffice.UI.Controls.ChoicePromptView(
                texts["deck.slide.insertFromFile.formatting"],
                texts["deck.slide.insertFromFile.formattingExplanation"],
                [
                    new PulseOffice.UI.Controls.PromptChoice(texts["deck.slide.insertFromFile.useDestination"], false, IsDefault: true),
                    new PulseOffice.UI.Controls.PromptChoice(texts["deck.slide.insertFromFile.keepSource"], true),
                    new PulseOffice.UI.Controls.PromptChoice(texts["prompt.cancel"], "cancel", IsCancel: true),
                ],
                texts),
            new PulseOffice.UI.Controls.Services.DialogOptions { TitleKey = "command.deck.slide.insertFromFile.title", PreferredWidth = 620 },
            ct).ConfigureAwait(true);
        if (keep is not bool keepSource || Context.Target is not { } still || !ReferenceEquals(still.Deck, target.Deck)) return;

        if (keepSource) target.Actions.ImportSlidesKeepingFormatting(target.CurrentIndex(), imported, imported.Slides.ToList());
        else target.Actions.ImportSlides(target.CurrentIndex(), imported.Slides.ToList());
    }
}
