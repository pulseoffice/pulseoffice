using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Commands;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public sealed class DeckEditCommands(
    IActiveDeckContext context,
    IDeckFileInsertion files,
    PulseOffice.UI.Controls.Services.IDialogService dialogs,
    ITextCatalog texts,
    IDeckTextInsertion insertion,
    Design.HeaderFooterServices headerFooter,
    Design.IDeckPanelEditing panels,
    PulseOffice.UI.Controls.ISymbolRecents? symbols = null,
    PulseOffice.UI.Controls.Fonts.IFontPickerFactory? symbolFonts = null) : DeckCommandSet(context)
{
    private static readonly (string Id, SlideLayout Layout)[] Layouts =
    [
        ("titleSlide", SlideLayout.TitleSlide),
        ("titleAndContent", SlideLayout.TitleAndContent),
        ("sectionHeader", SlideLayout.SectionHeader),
        ("twoContent", SlideLayout.TwoContent),
        ("comparison", SlideLayout.Comparison),
        ("titleOnly", SlideLayout.TitleOnly),
        ("blank", SlideLayout.Blank),
        ("contentWithCaption", SlideLayout.ContentWithCaption),
        ("pictureWithCaption", SlideLayout.PictureWithCaption),
        ("verticalText", SlideLayout.VerticalText),
        ("verticalTitleAndText", SlideLayout.VerticalTitleAndText),
        ("centeredText", SlideLayout.CenteredText),
        ("contentAndTwoContent", SlideLayout.ContentAndTwoContent),
        ("twoContentAndContent", SlideLayout.TwoContentAndContent),
        ("contentOverContent", SlideLayout.ContentOverContent),
        ("twoContentOverContent", SlideLayout.TwoContentOverContent),
        ("fourContent", SlideLayout.FourContent),
        ("sixContent", SlideLayout.SixContent),
        ("verticalTitleTextChart", SlideLayout.VerticalTitleTextChart),
        ("titleTwoVerticalText", SlideLayout.TitleTwoVerticalText),
    ];

    private static readonly (string Id, TransitionKind Kind)[] Transitions =
    [
        ("none", TransitionKind.None),
        ("fade", TransitionKind.Fade),
        ("push", TransitionKind.Push),
        ("wipe", TransitionKind.Wipe),
        ("split", TransitionKind.Split),
        ("reveal", TransitionKind.Reveal),
        ("cover", TransitionKind.Cover),
        ("uncover", TransitionKind.Uncover),
        ("cut", TransitionKind.Cut),
        ("dissolve", TransitionKind.Dissolve),
        ("morph", TransitionKind.Morph),
        ("zoom", TransitionKind.Zoom),
    ];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        .. SlideCommands(),
        .. LayoutCommands(),
        .. TransitionCommands(),
        .. AnimationCommands(),
        .. InsertCommands(),
        .. SectionCommands(),
        HeaderFooterCommand(),
        SymbolCommand(),
    ];

    private CommandDefinition SymbolCommand() =>
        Prototype("deck.insert.symbol") with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null,
            Execute = (_, ct) => InsertSymbolAsync(ct),
        };

    private async Task InsertSymbolAsync(CancellationToken ct)
    {
        if (Context.Target is not { } t || t.CurrentSlide() is not { } slide) return;

        var chosen = await dialogs.ShowAsync<PulseOffice.UI.Controls.SymbolChoice>(
            new PulseOffice.UI.Controls.SymbolPickerView(texts, symbols, fonts: symbolFonts),
            new PulseOffice.UI.Controls.Services.DialogOptions { TitleKey = "command.deck.insert.symbol.title", PreferredWidth = 900 },
            ct).ConfigureAwait(true);

        if (chosen is not { Glyph.Length: > 0 }) return;

        insertion.Insert(t, new TextRun(chosen.Glyph) { Font = chosen.Font }, freeFontSize: 40);
    }


    private CommandDefinition HeaderFooterCommand() =>
        Prototype("deck.insert.headerFooter") with
        {
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && HeaderFooterSlide(t) is not null,
            Execute = (_, ct) => HeaderFooterAsync(ct),
        };

    private Slide? HeaderFooterSlide(DeckTarget target) =>
        target.CurrentSlide() ?? (target.ViewMode() == DeckViewMode.Master && target.Deck.Slides.Count > 0
            ? target.Deck.Slides.FirstOrDefault(slide => ReferenceEquals(target.Deck.MasterOf(slide), target.EditedMaster())) ?? target.Deck.Slides[0]
            : null);

    private async Task HeaderFooterAsync(CancellationToken ct)
    {
        if (Context.Target is not { } t || HeaderFooterSlide(t) is not { } slide) return;
        var title = texts["command.deck.insert.headerFooter.title"];
        var result = await panels.EditInModalAsync<Design.HeaderFooterResult>(t, "command.deck.insert.headerFooter.title", title,
            new Design.HeaderFooterView(t.Deck, slide, headerFooter, forOneSlide: t.CurrentSlide() is not null), preview => ApplyHeaderFooter(t, preview), ct).ConfigureAwait(true);
        if (result is null || Context.Target is not { } target) return;
        using var step = target.Actions.History.BeginTransaction(title);
        if (result.CurrentSlideOnly && target.CurrentSlide() is { } current)
        {
            target.Actions.SetSlideHeaderFooter(current, result.Slides with { ShowOnTitleSlide = true });
            return;
        }
        ApplyHeaderFooter(target, result);
    }

    private static void ApplyHeaderFooter(DeckTarget target, Design.HeaderFooterResult result)
    {
        target.Actions.SetHeaderFooter(result.Slides);
        target.Actions.SetNotesMaster(result.Notes);
        target.Actions.SetHandoutMaster(result.Handout);
    }

    private IEnumerable<CommandDefinition> SectionCommands() =>
    [
        Prototype("deck.section.add") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide/section"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.SlidesToCopy() is [{ SectionName: null }, ..],
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.SlidesToCopy() is [var s, ..])
                    t.Actions.SetSection(s, DefaultSectionName(t.Deck));
                return Task.CompletedTask;
            },
        },
        Prototype("deck.section.rename") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide/section"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is { } s
                && new SlideSections().StartOf(t.Deck.Slides, s) is not null,
            Execute = (_, ct) => RenameSectionAsync(ct),
        },
        Prototype("deck.section.remove") with
        {
            Irreversible = true,
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide/section"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is { } s
                && new SlideSections().StartOf(t.Deck.Slides, s) is not null,
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } s
                    && new SlideSections().StartOf(t.Deck.Slides, s) is { } start)
                    t.Actions.SetSection(start, null);
                return Task.CompletedTask;
            },
        },
        SectionMove("deck.section.moveUp", -1),
        SectionMove("deck.section.moveDown", 1),
        Prototype("deck.section.removeWithSlides") with
        {
            Irreversible = true,
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide/section"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is { } s
                && new SlideSections().StartOf(t.Deck.Slides, s) is { } start && t.Actions.Sections.CanRemoveWithSlides(start),
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } s
                    && new SlideSections().StartOf(t.Deck.Slides, s) is { } start)
                    t.Actions.Sections.RemoveWithSlides(start);
                return Task.CompletedTask;
            },
        },
        Prototype("deck.section.renameEmptyHere") with
        {
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide/section"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => NearEmptySection() is not null,
            Execute = (_, ct) => RenameEmptySectionAsync(ct),
        },
        Prototype("deck.section.removeEmptyHere") with
        {
            Irreversible = true,
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide/section"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => NearEmptySection() is not null,
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && NearEmptySection() is { } empty) t.Actions.RemoveEmptySection(empty);
                return Task.CompletedTask;
            },
        },
        Prototype("deck.section.removeEmpty") with
        {
            Irreversible = true,
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            ContextPaths = ["slide/section"],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Target is { } t && t.Deck.EmptySections.Count > 0,
            Execute = (_, _) =>
            {
                Context.Target?.Actions.RemoveEmptySections();
                return Task.CompletedTask;
            },
        },
    ];

    private CommandDefinition SectionMove(string id, int offset) => Prototype(id) with
    {
        Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
        ContextPaths = ["slide/section"],
        RequiredState = DocumentState.DocumentOpen,
        ForbiddenState = DocumentState.ReadOnly,
        EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is { } s && t.Actions.Sections.CanMove(t.Actions.Sections.IndexAt(s), offset),
        Execute = (_, _) =>
        {
            if (Context.Target is { } t && t.CurrentSlide() is { } s) t.Actions.Sections.Move(t.Actions.Sections.IndexAt(s), offset);
            return Task.CompletedTask;
        },
    };

    private async Task RenameSectionAsync(CancellationToken ct)
    {
        if (Context.Target is not { } t || t.CurrentSlide() is not { } current) return;
        if (new SlideSections().StartOf(t.Deck.Slides, current) is not { } start) return;

        var name = await dialogs.ShowAsync<string>(
            new PulseOffice.UI.Controls.TextPromptView(
                texts["deck.section.renamePrompt"], start.SectionName ?? string.Empty, texts),
            new PulseOffice.UI.Controls.Services.DialogOptions { TitleKey = "command.deck.section.rename.title" },
            ct).ConfigureAwait(true);

        if (!string.IsNullOrWhiteSpace(name)) t.Actions.SetSection(start, name.Trim());
    }

    private EmptySection? NearEmptySection() =>
        Context.Target is { } t && t.CurrentSlide() is { } s ? new SlideSections().EmptyNear(t.Deck, s) : null;

    private async Task RenameEmptySectionAsync(CancellationToken ct)
    {
        if (Context.Target is not { } t || NearEmptySection() is not { } empty) return;

        var name = await dialogs.ShowAsync<string>(
            new PulseOffice.UI.Controls.TextPromptView(texts["deck.section.renamePrompt"], empty.Name, texts),
            new PulseOffice.UI.Controls.Services.DialogOptions { TitleKey = "command.deck.section.renameEmptyHere.title" },
            ct).ConfigureAwait(true);

        if (!string.IsNullOrWhiteSpace(name) && t.Deck.EmptySections.Contains(empty)) t.Actions.RenameEmptySection(empty, name.Trim());
    }

    private string DefaultSectionName(Presentation deck) =>
        $"{texts["deck.section.default"]} {new SlideSections().Group(deck.Slides).Count + 1}";

    private IEnumerable<CommandDefinition> SlideCommands() =>
    [
        SlidesCommand("deck.slide.duplicate", (t, slides) =>
        {
            foreach (var slide in slides) t.Actions.DuplicateSlide(slide);
        }, contextPath: "slide/manage"),
        SlidesCommand("deck.slide.delete", (t, slides) =>
        {
            foreach (var slide in slides) t.Actions.DeleteSlide(slide);
        }, enabled: t => t.Deck.Slides.Count > t.SlidesToCopy().Count, contextPath: "slide/manage") with { Irreversible = true },
        SlidesCommand("deck.slide.moveUp", (t, slides) =>
        {
            foreach (var slide in slides) t.Actions.MoveSlide(slide, t.Deck.IndexOf(slide) - 1);
        }, enabled: t => t.Deck.IndexOf(t.SlidesToCopy()[0]) > 0, contextPath: "slide/order"),
        SlidesCommand("deck.slide.moveDown", (t, slides) =>
        {
            foreach (var slide in slides.Reverse()) t.Actions.MoveSlide(slide, t.Deck.IndexOf(slide) + 1);
        }, enabled: t => t.Deck.IndexOf(t.SlidesToCopy()[^1]) < t.Deck.Slides.Count - 1, contextPath: "slide/order"),
        SlidesCommand("deck.slide.hide", (t, slides) =>
        {
            var hidden = !slides[0].Hidden;
            foreach (var slide in slides) t.Actions.SetHidden(slide, hidden);
        }, contextPath: "slide/manage"),
    ];

    private IEnumerable<CommandDefinition> LayoutCommands() =>
        Layouts.Select(entry =>
            SlidesCommand($"deck.layout.{entry.Id}", (t, slides) =>
            {
                foreach (var slide in slides) t.Actions.SetLayout(slide, entry.Layout);
            }, enabled: t => t.SlidesToCopy().Any(slide => slide.Layout != entry.Layout)) with { Surface = CommandSurface.Advanced | CommandSurface.ContextMenu });

    private IEnumerable<CommandDefinition> TransitionCommands() =>
        Transitions.Select(entry =>
            SlideCommand($"deck.transition.{entry.Id}",
                (t, s) => t.Actions.SetTransition(s, s.Transition with { Kind = entry.Kind }),
                enabled: t => t.CurrentSlide()?.Transition.Kind != entry.Kind) with { Surface = CommandSurface.Advanced });

    private IEnumerable<CommandDefinition> AnimationCommands() =>
    [
        SlideCommand("deck.anim.add", (t, s) =>
        {
            if (AnimationTarget(t, s) is { } element) t.Actions.AnimateElement(s, element);
        },
            enabled: t => t.CurrentSlide() is { } s && AnimationTarget(t, s) is not null),
        SlideCommand("deck.anim.play", (t, _) => t.Play(),
            enabled: t => t.CurrentSlide()?.Animations.Count > 0, edits: false),
    ];

    private SlideElement? AnimationTarget(DeckTarget target, Slide slide) =>
        target.Selected()
        ?? slide.InZOrder().FirstOrDefault(e => e is TextElement)
        ?? slide.InZOrder().FirstOrDefault();

    private IEnumerable<CommandDefinition> InsertCommands() =>
    [
        SlideCommand("deck.insert.media", (_, _) => { }) with { ReachesOutsideDocument = true, Execute = (_, ct) => files.InsertMediaAsync(ct) },
    ];

    private CommandDefinition SlideCommand(string id, Action<DeckTarget, Slide> run, Func<DeckTarget, bool>? enabled = null, string? contextPath = null, bool edits = true) =>
        Prototype(id) with
        {
            Surface = contextPath is null ? CommandSurface.Common : CommandSurface.Common | CommandSurface.ContextMenu,
            ContextPaths = contextPath is null ? [] : [contextPath],
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = edits ? DocumentState.ReadOnly : DocumentState.None,
            EnabledWhen = _ => Context.Target is { } t && t.CurrentSlide() is not null && (enabled?.Invoke(t) ?? true),
            Execute = (_, _) =>
            {
                if (Context.Target is { } t && t.CurrentSlide() is { } s) run(t, s);
                return Task.CompletedTask;
            },
        };

    private CommandDefinition SlidesCommand(string id, Action<DeckTarget, IReadOnlyList<Slide>> run, Func<DeckTarget, bool>? enabled = null, string? contextPath = null) =>
        SlideCommand(id, (_, _) => { }, t => t.SlidesToCopy().Count > 0 && (enabled?.Invoke(t) ?? true), contextPath) with
        {
            Execute = (_, _) =>
            {
                if (Context.Target is not { } t || t.SlidesToCopy() is not { Count: > 0 } slides) return Task.CompletedTask;
                using var step = t.Actions.History.BeginTransaction(texts[$"command.{id}.title"]);
                run(t, slides);
                return Task.CompletedTask;
            },
        };
}
