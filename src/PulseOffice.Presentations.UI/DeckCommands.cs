using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Platform.Media;
using PulseOffice.Presentations;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Presentations.UI;

public sealed class DeckCommands(
    IDocumentWorkspace workspace,
    IActiveDeckContext deckContext,
    IDialogService dialogs,
    IAnimationScheduler scheduler,
    IDrawingObjectRenderer objectRenderer,
    IStatusBarService status,
    ITextCatalog texts,
    PulseOffice.UI.Controls.Forms.IFormDesignMode design,
    PulseOffice.Document.Forms.IFormControlInteraction forms,
    PulseOffice.Presentations.Remote.IRemoteSession remote,
    IShowMediaPlayer media,
    IShowMediaSessions mediaSessions,
    Design.ShowSetupServices showSetup,
    PulseOffice.UI.Controls.Links.ILinkTips linkTips,
    IDeckLinkTips deckLinkTips,
    IDeckShowMacros showMacros,
    IShowMessagesFactory messages,
    PulseOffice.UI.Controls.Forms.IFormControlFieldEditor fieldEditor,
    PulseOffice.Shell.ISlideShowActivity activity)
{
    private readonly ShowStart _showStart = new();
    private readonly ShowPlaylist _playlists = new();

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        new CommandDefinition
        {
            Id = new CommandId("deck.present"),
            Module = ModuleKind.Presentations,
            MenuPath = "view/present",
            RibbonPath = "view/present",
            DefaultGesture = "F5",
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => workspace.Active?.Model is Presentation,
            Execute = (_, _) => PresentVisible(-1, withPresenter: false),
        },

        new CommandDefinition
        {
            Id = new CommandId("deck.presentFromCurrent"),
            Module = ModuleKind.Presentations,
            MenuPath = "view/present",
            DefaultGesture = "Shift+F5",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => workspace.Active?.Model is Presentation,
            Execute = (_, _) => PresentVisible(CurrentIndex(), withPresenter: false),
        },

        new CommandDefinition
        {
            Id = new CommandId("deck.presentPresenter"),
            Module = ModuleKind.Presentations,
            MenuPath = "view/present",
            RibbonPath = "view/present",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => workspace.Active?.Model is Presentation,
            Execute = (_, _) => PresentVisible(-1, withPresenter: true),
        },

        new CommandDefinition
        {
            Id = new CommandId("deck.customShows"),
            Module = ModuleKind.Presentations,
            MenuPath = "view/present",
            RibbonPath = "view/present",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => workspace.Active?.Model is Presentation,
            Execute = (_, ct) => SetupShowAsync(ct, 1),
        },

        new CommandDefinition
        {
            Id = new CommandId("deck.presentCustom"),
            Module = ModuleKind.Presentations,
            MenuPath = "view/present",
            RibbonPath = "view/present",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => workspace.Active?.Model is Presentation { CustomShows.Count: > 0 },
            UnavailableReasonKeyWhen = _ => (workspace.Active?.Model is Presentation { CustomShows.Count: > 0 }) ? null : "palette.unavailable.noCustomShows",
            Execute = (_, ct) => PresentCustomAsync(ct),
        },

        new CommandDefinition
        {
            Id = new CommandId("deck.rehearse"),
            Module = ModuleKind.Presentations,
            MenuPath = "view/present",
            RibbonPath = "view/present",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => workspace.Active?.Model is Presentation,
            Execute = (_, ct) => RehearseAsync(ct),
        },

        new CommandDefinition
        {
            Id = new CommandId("deck.setupShow"),
            Module = ModuleKind.Presentations,
            MenuPath = "view/present",
            RibbonPath = "view/present",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => workspace.Active?.Model is Presentation,
            Execute = (_, ct) => SetupShowAsync(ct, 0),
        },
    ];

    private int _monitorIndex = -1;

    private async Task SetupShowAsync(CancellationToken ct, int tab)
    {
        if (deckContext.Target is not { } target) return;
        var deck = target.Deck;

        var result = await dialogs.ShowAsync<Design.ShowSetupResult>(
            new Design.ShowSetupView(deck, _monitorIndex, showSetup, tab),
            new DialogOptions { TitleKey = "command.deck.setupShow.title", PreferredWidth = 940 }, ct).ConfigureAwait(true);
        if (result is null) return;

        _monitorIndex = result.MonitorIndex;
        target.Actions.SetShowSettings(result.Setup, result.Shows ?? deck.CustomShows);

        if (result.Present is { } show)
            await Present(deck, ResolvePlaylist(deck, show), 0, withPresenter: false).ConfigureAwait(true);
    }

    private int CurrentIndex() =>
        workspace.Active?.View is DeckView view ? view.CurrentSlideIndex : 0;

    private Task PresentVisible(int startIndex, bool withPresenter)
    {
        if (workspace.Active?.Model is not Presentation deck) return Task.CompletedTask;

        var start = _playlists.FromCurrent(deck, _playlists.Main(deck), startIndex, _showStart);

        return Present(deck, start.Playlist, start.Position, withPresenter);
    }

    private async Task PresentCustomAsync(CancellationToken ct)
    {
        if (workspace.Active?.Model is not Presentation deck || deck.CustomShows.Count == 0) return;

        var choices = deck.CustomShows
            .Select(s => new PromptChoice(s.Name, s.Name))
            .Append(new PromptChoice(texts["dialog.cancel"], string.Empty, IsCancel: true))
            .ToList();

        var picked = await dialogs.ShowAsync<string>(
            new ChoicePromptView(
                texts["deck.customShows.choose"], texts["deck.customShows.chooseHint"], choices, texts),
            new DialogOptions { TitleKey = "command.deck.presentCustom.title" },
            ct).ConfigureAwait(true);

        if (string.IsNullOrEmpty(picked)) return;
        if (deck.CustomShows.FirstOrDefault(s => s.Name == picked) is not { } show) return;

        await Present(deck, ResolvePlaylist(deck, show), 0, withPresenter: false).ConfigureAwait(true);
    }

    private async Task RehearseAsync(CancellationToken ct)
    {
        if (workspace.Active?.Model is not Presentation deck) return;
        if (deckContext.Target is not { } target) return;

        var playlist = _playlists.Main(deck);
        if (playlist.Count == 0)
        {
            status.Report(texts["deck.present.empty"], NotificationSeverity.Warning);
            return;
        }

        var renderer = new SlideRenderer(objectRenderer, texts);
        var window = new PresentationWindow(deck, scheduler, renderer,
            new PresentationOptions(0) { Playlist = playlist, Rehearse = true, Texts = texts, Messages = messages.Create(), LinkFailed = ReportLink, Editor = EditorOf(deck) });

        IReadOnlyDictionary<string, int>? recorded = null;
        window.RehearsalFinished += (_, times) => recorded = times;
        IReadOnlyDictionary<string, IReadOnlyList<ShowInkStroke>>? ink = null;
        window.InkFinished += (_, strokes) => ink = strokes;

        var closed = new TaskCompletionSource();
        var documentGone = false;
        void EndWithDocument(object? sender, OpenDocument closing)
        {
            if (!ReferenceEquals(closing.Model, deck)) return;
            documentGone = true;
            window.Close();
        }

        workspace.DocumentClosed += EndWithDocument;
        var running = activity.Begin();
        window.Closed += (_, _) =>
        {
            running.Dispose();
            workspace.DocumentClosed -= EndWithDocument;
            closed.TrySetResult();
        };

        status.Report(texts["deck.rehearsing"]);
        window.Show();

        await closed.Task.ConfigureAwait(true);

        if (documentGone) return;
        if (ink is { Count: > 0 }) await OfferInkAsync(deck, ink, ct).ConfigureAwait(true);
        if (recorded is not { Count: > 0 }) return;

        var choices = new[]
        {
            new PromptChoice(texts["dialog.no"], "no", IsCancel: true),
            new PromptChoice(texts["dialog.yes"], "yes", IsDefault: true),
        };

        var answer = await dialogs.ShowAsync<string>(
            new ChoicePromptView(
                texts["deck.rehearse.applyQuestion"], RehearsalSummary(recorded), choices, texts),
            new DialogOptions { TitleKey = "command.deck.rehearse.title" },
            ct).ConfigureAwait(true);

        if (answer == "yes") target.Actions.ApplyRehearsalTimings(recorded);
    }

    private async Task OfferInkAsync(Presentation deck, IReadOnlyDictionary<string, IReadOnlyList<ShowInkStroke>> ink, CancellationToken ct)
    {
        if (deckContext.Target is not { } target || !ReferenceEquals(target.Deck, deck) || target.Actions.IsReadOnly) return;
        if (!workspace.Documents.Any(document => ReferenceEquals(document.Model, deck))) return;

        var choices = new[]
        {
            new PromptChoice(texts["deck.ink.discard"], "no", IsCancel: true),
            new PromptChoice(texts["deck.ink.keep"], "yes", IsDefault: true),
        };
        var answer = await dialogs.ShowAsync<string>(
            new ChoicePromptView(texts["deck.ink.keepQuestion"], texts["deck.ink.keepHint"], choices, texts),
            new DialogOptions { TitleKey = "deck.ink.title" },
            ct).ConfigureAwait(true);

        if (answer == "yes") target.Actions.KeepShowInk(ink);
    }

    private Avalonia.Controls.Window? EditorOf(Presentation deck) =>
        workspace.Documents.FirstOrDefault(document => ReferenceEquals(document.Model, deck))?.View is { } view
            ? Avalonia.Controls.TopLevel.GetTopLevel(view) as Avalonia.Controls.Window
            : null;

    private void ReportLink(string address, bool supported) =>
        status.Report(texts.Format(supported ? "template.empty.openFailed" : "link.notOpened", address), NotificationSeverity.Warning);

    private string RehearsalSummary(IReadOnlyDictionary<string, int> times)
    {
        var total = TimeSpan.FromMilliseconds(times.Values.Sum());
        return texts.Format("deck.rehearse.summary", times.Count, (int)total.TotalMinutes, total.Seconds);
    }

    private static List<Slide> ResolvePlaylist(Presentation deck, CustomShow show) =>
        show.SlideIds
            .Select(id => deck.Slides.FirstOrDefault(s => s.Id == id))
            .OfType<Slide>()
            .ToList();

    private Task Present(Presentation deck, IReadOnlyList<Slide> playlist, int startIndex, bool withPresenter)
    {
        if (playlist.Count == 0)
        {
            status.Report(texts["deck.present.empty"], NotificationSeverity.Warning);
            return Task.CompletedTask;
        }

        var owner = deckContext.Target is { } active && ReferenceEquals(active.Deck, deck) ? active : null;
        var documentPath = workspace.Documents.FirstOrDefault(document => ReferenceEquals(document.Model, deck))?.Path;
        var renderer = new SlideRenderer(objectRenderer, texts);
        var copies = mediaSessions.NewCopies();
        var window = new PresentationWindow(deck, scheduler, renderer,
            new PresentationOptions(startIndex, deck.Setup.Loops, withPresenter)
            {
                Playlist = playlist,
                WithoutAnimation = deck.Setup.WithoutAnimation,
                ManualAdvance = deck.Setup.Advance == ShowAdvanceMode.Manual && deck.Setup.Kind != ShowKind.Kiosk,
                Kiosk = deck.Setup.Kind == ShowKind.Kiosk,
                Windowed = deck.Setup.Kind == ShowKind.Window,
                LoopPauseMs = deck.Setup.LoopPauseMs,
                KioskRestartMs = deck.Setup.KioskRestartMs,
                PenColor = deck.Setup.PenColor,
                MonitorIndex = _monitorIndex,
                Editor = EditorOf(deck),
                EndOfShowText = texts["deck.present.endOfShow"],
                Texts = texts,
                Messages = messages.Create(),
                LinkFailed = ReportLink,
                LinkTips = linkTips,
                DeckLinkTips = deckLinkTips,
                Forms = design.IsDesigning ? null : forms,
                FieldEditor = fieldEditor,
                RunMacro = reference => showMacros.RunAsync(deck, reference),
                ControlChanged = (slide, element) =>
                {
                    if (element is ObjectElement control && owner is not null && owner.Deck.IndexOf(slide) >= 0)
                        owner.Actions.ChangeControl(slide, control);
                },
                Media = new ShowMediaOptions(
                    element => mediaSessions.OpenAsync(element, documentPath, copies),
                    element => media.PlayAsync(element, documentPath),
                    texts,
                    (path, loop) => deck.Sounds.Find(path) is { } sound
                        ? mediaSessions.OpenSoundAsync(sound, loop, copies)
                        : Task.FromResult<MediaSession?>(null),
                    (element, _) => status.Report(texts.Format("deck.media.openFailed", string.IsNullOrWhiteSpace(element.FileName) ? element.Id : element.FileName),
                        NotificationSeverity.Warning)),
            });

        var target = new Remote.WindowRemoteTarget(window);
        remote.Target = target;
        void EndWithDocument(object? sender, OpenDocument closed)
        {
            if (ReferenceEquals(closed.Model, deck)) window.Close();
        }

        workspace.DocumentClosed += EndWithDocument;
        window.InkFinished += (_, ink) => Avalonia.Threading.Dispatcher.UIThread.Post(() => _ = OfferInkAsync(deck, ink, CancellationToken.None));
        window.Closed += (_, _) =>
        {
            workspace.DocumentClosed -= EndWithDocument;
            copies.Dispose();
            if (ReferenceEquals(remote.Target, target)) remote.Target = null;
        };

        status.Report(texts["deck.presenting"]);
        window.Show();
        if (withPresenter)
        {
            var presenter = new PresenterWindow(deck, new SlideRenderer(objectRenderer, texts), window, texts);
            window.Closed += (_, _) => presenter.Close();
            presenter.Show(window);
        }

        return Task.CompletedTask;
    }
}
