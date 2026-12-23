using PulseOffice.Testing;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Desktop.Composition;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI;
using PulseOffice.Presentations.UI.Motion;
using PulseOffice.Settings;
using PulseOffice.Shell;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Fonts;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class DeckMotionTests : IDisposable
{
    private readonly UiThreadSession _session;
    private readonly string _dataHome = Path.Combine(PulseOffice.Testing.TestTemp.Root, "pulseoffice-motion-" + Guid.NewGuid().ToString("N"));

    public DeckMotionTests(HeadlessDesktopSession headless)
    {
        _session = headless.Session;
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, _dataHome);
    }

    public void Dispose()
    {
        Environment.SetEnvironmentVariable(UserDataPaths.DataHomeVariable, null);
        if (Directory.Exists(_dataHome)) Directory.Delete(_dataHome, recursive: true);
    }

    private sealed class Shell(ServiceProvider provider, CommandRegistry registry, ShellWindow window) : IAsyncDisposable
    {
        public T Service<T>() where T : notnull => provider.GetRequiredService<T>();

        public DeckTarget Target => provider.GetRequiredService<IActiveDeckContext>().Target!;

        public DeckView View => (DeckView)provider.GetRequiredService<IDocumentWorkspace>().Active!.View;

        public CommandDefinition Command(string id) => registry.Find(new CommandId(id))!;

        public void Settle()
        {
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
        }

        public async ValueTask DisposeAsync()
        {
            window.Close();
            await provider.DisposeAsync();
        }
    }

    private async Task<Shell> Open(bool inspector = true)
    {
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        provider.GetRequiredService<ISettingsService>().Set(DeckPaneSettings.InspectorOpen, inspector);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
        Dispatcher.UIThread.RunJobs();
        return new Shell(provider, registry, window);
    }

    private static Window Host(Control content, double width = 1200, double height = 760)
    {
        var window = new Window { Width = width, Height = height, Content = content };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private sealed class RecordingInPlace : PulseOffice.UI.Controls.Review.ICommentInPlace
    {
        public string? Current { get; private set; }

        public Action<string>? Changed { get; private set; }

        public void Edit(PulseOffice.UI.Controls.Review.CommentPlace place, string current, Action<string> changed, Func<IReadOnlyList<string>>? people = null)
        {
            Current = current;
            Changed = changed;
        }
    }

    [Fact]
    public Task A_double_click_on_a_slide_comment_marker_edits_it_in_place() => _session.Dispatch(async () =>
    {
        var inPlace = new RecordingInPlace();
        var provider = ServiceConfiguration.Register(Application.Current!, NullLoggerFactory.Instance, new FontFamilyMappingTable())
            .AddSingleton<PulseOffice.UI.Controls.Review.ICommentInPlace>(inPlace)
            .BuildServiceProvider(ServiceConfiguration.ProviderOptions);
        var registry = new ShellComposition(provider).Compose();
        var window = provider.GetRequiredService<ShellWindow>();
        window.Show();
        var workspace = provider.GetRequiredService<IDocumentWorkspace>();
        await provider.GetRequiredService<CommandExecutor>().ExecuteAsync(registry.Find(new CommandId("shell.file.new.presentations"))!, workspace.Context);
        await using var shell = new Shell(provider, registry, window);
        var slide = shell.Target.CurrentSlide()!;
        var comment = new SlideComment { Id = "c1", Author = "Ada", Text = "nota", X = new PulseOffice.Foundation.Units.Twip(600), Y = new PulseOffice.Foundation.Units.Twip(600) };
        shell.Target.Actions.AddComment(slide, comment);
        shell.Settle();
        var canvas = window.GetVisualDescendants().OfType<SlideView>().OrderByDescending(view => view.Bounds.Width).First();
        var at = canvas.TranslatePoint(canvas.MarkerAt(comment.X, comment.Y).Center, window)!.Value;

        for (var click = 0; click < 2; click++)
        {
            window.MouseDown(at, Avalonia.Input.MouseButton.Left);
            window.MouseUp(at, Avalonia.Input.MouseButton.Left);
        }

        Assert.Equal("nota", inPlace.Current);
        inPlace.Changed!("nota nuova");
        Assert.Equal("nota nuova", Assert.Single(slide.Comments).Text);
        shell.Target.Actions.History.Undo();
        Assert.Equal("nota", Assert.Single(slide.Comments).Text);
    }, CancellationToken.None);

    private sealed class AvailableEncoder : PulseOffice.Platform.IVideoEncoderProvider, PulseOffice.Platform.IVideoEncoder
    {
        public PulseOffice.Platform.IVideoEncoder Current => this;

        public bool IsAvailable => true;

        public string? UnavailableHint => null;

        public Task<PulseOffice.Foundation.Diagnostics.OperationResult<string>> EncodeAsync(PulseOffice.Platform.IVideoFrameSource frames, int fps, string outputPath, CancellationToken ct = default) =>
            throw new InvalidOperationException("not expected");
    }

    private sealed class RecordingDialogs : PulseOffice.UI.Controls.Services.IDialogService
    {
        public List<Control> Shown { get; } = [];

        public bool IsDialogOpen => false;

        public Task<TResult?> ShowAsync<TResult>(Control content, PulseOffice.UI.Controls.Services.DialogOptions options, CancellationToken ct = default)
        {
            Shown.Add(content);
            return Task.FromResult<TResult?>(default);
        }

        public Task ShowAsync(Control content, PulseOffice.UI.Controls.Services.DialogOptions options, CancellationToken ct = default)
        {
            Shown.Add(content);
            return Task.CompletedTask;
        }

        public void Close(object? result)
        {
        }
    }

    [Fact]
    public Task Video_export_asks_frame_size_and_rate_before_the_file() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var dialogs = new RecordingDialogs();
        var commands = Microsoft.Extensions.DependencyInjection.ActivatorUtilities.CreateInstance<DeckExportCommands>(
            shell.Service<IServiceProvider>(), dialogs, (PulseOffice.Platform.IVideoEncoderProvider)new AvailableEncoder());

        await commands.GetCommands().Single(command => command.Id.Value == "deck.export.video").Execute(CommandContext.Empty, CancellationToken.None);

        var prompt = Assert.IsType<PulseOffice.UI.Controls.FormPromptView>(Assert.Single(dialogs.Shown));
        Assert.Equal(["width", "rate", "seconds"], prompt.Fields.Select(field => field.Key));
    }, CancellationToken.None);

    [Fact]
    public Task An_image_only_drop_is_centred_on_the_drop_point() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        shell.Settle();
        using var bitmap = new SkiaSharp.SKBitmap(40, 40);
        bitmap.Erase(SkiaSharp.SKColors.Red);
        using var encoded = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var package = new PulseOffice.Exchange.ExchangePackage
        {
            Id = "drop",
            Representations = [new PulseOffice.Exchange.ExchangeRepresentation(PulseOffice.Exchange.ExchangeFlavor.Png, encoded.ToArray())],
        };
        var canvas = shell.View.GetVisualDescendants().OfType<SlideView>().OrderByDescending(view => view.Bounds.Width).First();
        var local = new Point(canvas.Bounds.Width * 0.3, canvas.Bounds.Height * 0.4);
        var aim = canvas.SlidePointAt(local)!.Value;
        shell.View.AimDrop(canvas.TranslatePoint(local, shell.View)!.Value);
        var slide = shell.Target.CurrentSlide()!;
        var before = slide.Elements.Select(element => element.Id).ToHashSet();

        var deck = shell.Service<IEnumerable<PulseOffice.Exchange.IExchangeParticipant>>().Single(participant => participant.Module == PulseOffice.Foundation.Modules.ModuleKind.Presentations);
        Assert.True(deck.Receive(package, PulseOffice.Exchange.ExchangePasteMode.Image));

        var placed = slide.Elements.Single(element => !before.Contains(element.Id));
        Assert.InRange((placed.Bounds.Left.Value + placed.Bounds.Right.Value) / 2 - aim.X.Value, -2, 2);
        Assert.InRange((placed.Bounds.Top.Value + placed.Bounds.Bottom.Value) / 2 - aim.Y.Value, -2, 2);
    }, CancellationToken.None);

    private static bool Shown(Control? control) => control is not null && control.IsAttachedToVisualTree() && control.IsEffectivelyVisible;

    [Fact]
    public Task The_inspector_column_opens_with_the_transition_command_and_remembers_being_open() => _session.Dispatch(async () =>
    {
        await using var shell = await Open(inspector: false);
        shell.Settle();
        Assert.False(Shown(shell.View.TransitionPanelEditor));

        await shell.Command("deck.transition.dialog").Execute(CommandContext.Empty, CancellationToken.None);
        shell.Settle();
        Assert.True(Shown(shell.View.TransitionPanelEditor));
        var settings = shell.Service<PulseOffice.Settings.ISettingsService>();
        Assert.True(settings.Get<bool>(DeckPaneSettings.InspectorOpen));

        await shell.Command("deck.view.inspector").Execute(CommandContext.Empty, CancellationToken.None);
        shell.Settle();
        Assert.False(Shown(shell.View.TransitionPanelEditor));
        Assert.False(settings.Get<bool>(DeckPaneSettings.InspectorOpen));
    }, CancellationToken.None);

    [Fact]
    public Task The_ribbon_effect_gallery_offers_every_preset_and_adds_one_undo_step() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var commands = shell.Service<DeckMotionCommands>();
        var presets = shell.Service<IAnimationPresetRegistry>();
        var expected = new[] { AnimationCategory.Entrance, AnimationCategory.Emphasis, AnimationCategory.Exit, AnimationCategory.MotionPath }
            .Sum(category => presets.Presets(category).Count);
        var choices = commands.AnimationChoices();
        Assert.Equal(expected, choices.Count);
        Assert.Equal(4, choices.Select(choice => choice.Section).Distinct().Count());

        var slide = shell.Target.CurrentSlide()!;
        var key = choices.First(choice => choice.Key.StartsWith("Exit:", StringComparison.Ordinal)).Key;
        Assert.NotNull(commands.EffectFor(key));
        Assert.Empty(slide.Animations);

        await shell.Command("deck.anim.gallery").Execute(CommandContext.Empty with { Argument = key }, CancellationToken.None);
        Assert.Equal(AnimationCategory.Exit, Assert.Single(slide.Animations).Category);
        shell.Target.Actions.History.Undo();
        Assert.Empty(slide.Animations);
    }, CancellationToken.None);

    [Fact]
    public Task The_animation_panel_offers_direction_text_unit_sound_and_play_from_here() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var slide = shell.Target.CurrentSlide()!;
        var text = slide.Elements.OfType<TextElement>().First();
        shell.Target.Actions.AddAnimation(slide, new AnimationEffect { Id = "a1", TargetId = text.Id, Category = AnimationCategory.Entrance, Preset = "fly-in" });
        shell.Settle();
        var pane = shell.View.AnimationPanelPane!;
        pane.Select("a1");
        shell.Settle();

        Assert.Equal(8, pane.DirectionsOf(slide.Animations[0]).Count);
        Assert.NotNull(pane.PlayFromButton);
        var boxes = pane.Options.GetVisualDescendants().OfType<ComboBox>().ToList();
        var names = boxes.Select(Avalonia.Automation.AutomationProperties.GetName).ToList();
        var texts = shell.Service<PulseOffice.Localization.ITextCatalog>();
        Assert.Contains(texts["deck.motion.textBy"], names);
        Assert.Contains(texts["deck.motion.sound"], names);

        boxes[names.IndexOf(texts["deck.motion.textBy"])].SelectedIndex = 1;
        Assert.Equal(TextIterationUnit.Word, slide.Animations[0].TextBy);
        shell.Target.Actions.History.Undo();
        Assert.Null(slide.Animations[0].TextBy);
    }, CancellationToken.None);

    [Fact]
    public Task Round364_zoom_directions_show_labelled_buttons_in_a_grid() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var editor = shell.Service<IDeckMotionEditors>().Transition(shell.Target.Deck, shell.Target.CurrentSlide()!, MotionEditorLayout.Panel);
        Host(editor);

        editor.ChooseKind(TransitionKind.Zoom);
        shell.Settle();

        var items = editor.Directions!.Items;
        Assert.Equal(2, items.Count);
        Assert.All(items, item => Assert.True(item.Bounds.Width >= item.MinWidth && item.Padding.Left > 0));
        Assert.True(Math.Abs(items[0].Bounds.Width - items[1].Bounds.Width) < 1);
    }, CancellationToken.None);

    [Fact]
    public Task Il_pannello_delle_transizioni_ha_la_galleria_a_gruppi_e_le_opzioni_a_icone() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var slide = shell.Target.CurrentSlide()!;
        var editor = shell.Service<IDeckMotionEditors>().Transition(shell.Target.Deck, slide, MotionEditorLayout.Panel);
        var window = Host(editor);

        Assert.Equal(Enum.GetValues<TransitionKind>().Length, editor.TransitionGallery.Items.Count);
        Assert.Equal(3, editor.TransitionGallery.Items.Select(item => item.Group).Distinct().Count());
        Assert.False(editor.DirectionVisible);

        editor.ChooseKind(TransitionKind.Push);
        shell.Settle();
        Assert.True(editor.DirectionVisible);
        Assert.NotNull(editor.Directions);
        Assert.Equal(4, editor.Directions!.Items.Count);

        editor.Directions.SelectedIndex = 2;
        Assert.Equal(TransitionDirection.Up, editor.Transition.Direction);

        editor.Duration.Value = 1.5;
        editor.Duration.StepBy(1, large: false);
        Assert.Equal("s", editor.Duration.UnitLabel);

        editor.Advance.SelectedIndex = 1;
        Assert.Equal(AdvanceMode.AfterTime, editor.Transition.Advance);
        Assert.True(editor.AdvanceAfter.IsEnabled);

        editor.ChooseKind(TransitionKind.Fade);
        Assert.False(editor.DirectionVisible);
        Assert.Equal(TransitionDirection.None, editor.Transition.Direction);

        editor.ChooseSound("/tmp/applause.wav");
        Assert.Equal(3, editor.Sound.ItemCount);
        Assert.Equal(2, editor.Sound.SelectedIndex);
        Assert.True(editor.StopAtNextSlide.IsEnabled);
        editor.StopAtNextSlide.IsChecked = true;
        Assert.False(editor.Transition.SoundPlaysToEnd);

        editor.Sound.SelectedIndex = 1;
        Assert.True(editor.Transition.StopPreviousSound);
        Assert.Null(editor.Transition.SoundPath);
        Assert.False(editor.StopAtNextSlide.IsEnabled);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task Le_miniature_delle_transizioni_si_muovono_fra_le_due_diapositive() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        var stage = shell.Service<TransitionStage>();
        var thumbnail = new TransitionThumbnail(stage, new SlideTransition { Kind = TransitionKind.Push, Direction = TransitionDirection.Left },
            new StylizedTransitionSamples(), new Size(96, 54));
        var window = Host(thumbnail, 200, 120);

        thumbnail.ShowAt(0);
        var start = Offset(thumbnail.IncomingLayer);
        thumbnail.ShowAt(0.5);
        var middle = Offset(thumbnail.IncomingLayer);
        thumbnail.ShowAt(1);
        var end = Offset(thumbnail.IncomingLayer);
        Assert.NotEqual(start, middle);
        Assert.Equal(0, end, 3);

        thumbnail.Play();
        Assert.True(thumbnail.IsPlaying);
        thumbnail.Stop();
        Assert.False(thumbnail.IsPlaying);

        var none = new TransitionThumbnail(stage, SlideTransition.None, new StylizedTransitionSamples(), new Size(96, 54));
        Assert.True(none.IncomingLayer.IsVisible);
        Assert.False(none.OutgoingLayer.IsVisible);
        window.Close();
    }, CancellationToken.None);

    [Fact]
    public Task The_transition_pane_follows_a_language_switch_made_while_the_deck_is_not_shown() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        shell.Settle();
        var workspace = shell.Service<IDocumentWorkspace>();
        var deck = workspace.Active!;
        var before = shell.View.TransitionPanelEditor;
        Assert.NotNull(before);

        await shell.Service<CommandExecutor>().ExecuteAsync(shell.Command("shell.file.new.sheets"), workspace.Context);
        shell.Settle();
        var texts = shell.Service<PulseOffice.Localization.ITextCatalog>();
        var original = texts.Language;
        texts.Use(original == PulseOffice.Localization.UiLanguage.Spanish ? PulseOffice.Localization.UiLanguage.German : PulseOffice.Localization.UiLanguage.Spanish);
        try
        {
            workspace.Activate(deck);
            shell.Settle();
            Assert.NotSame(before, shell.View.TransitionPanelEditor);
        }
        finally
        {
            texts.Use(original);
        }
    }, CancellationToken.None);

    [Fact]
    public Task Il_pannello_laterale_e_la_ribbon_applicano_le_transizioni_con_annulla() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        shell.Settle();
        var slide = shell.Target.CurrentSlide()!;
        var panel = shell.View.TransitionPanelEditor;
        Assert.NotNull(panel);

        panel!.ChooseKind(TransitionKind.Wipe);
        shell.Settle();
        Assert.Equal(TransitionKind.Wipe, slide.Transition.Kind);
        Assert.Equal(TransitionDirection.Left, slide.Transition.Direction);

        shell.Target.Actions.AddSlide(SlideLayout.TitleAndContent, 0);
        shell.Settle();
        shell.View.TransitionPanelEditor!.ApplyAllButton.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        shell.Settle();
        Assert.All(shell.Target.Deck.Slides, each => Assert.Equal(shell.Target.CurrentSlide()!.Transition.Kind, each.Transition.Kind));

        var gallery = shell.Command("deck.transition.gallery");
        var spec = Assert.IsType<ChoiceSpec>(gallery.RibbonControl);
        Assert.Equal(RibbonChoiceLook.Band, spec.Look);
        var choices = spec.Choices();
        Assert.All(choices, choice => Assert.IsType<TransitionRibbonThumbnail>(choice.Thumbnail));
        Assert.Equal(3, choices.Select(choice => choice.Section).Distinct().Count());
        var painter = shell.Service<IEnumerable<PulseOffice.UI.Controls.Ribbon.IRibbonThumbnailPainter>>().Single(candidate => candidate.Accepts(choices[0].Thumbnail!));
        Assert.IsType<TransitionThumbnail>(painter.Paint(choices[0].Thumbnail!, 80, 45));

        await shell.Service<CommandExecutor>().ExecuteAsync(gallery, shell.Service<IDocumentWorkspace>().Context with { Argument = nameof(TransitionKind.Zoom) });
        Assert.Equal(TransitionKind.Zoom, shell.Target.CurrentSlide()!.Transition.Kind);
        Assert.False(shell.Command("deck.transition.fade").Surface.HasFlag(CommandSurface.Ribbon));
    }, CancellationToken.None);

    [Fact]
    public Task Il_riquadro_animazioni_aggiunge_riordina_modifica_e_disegna_la_linea_temporale() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        shell.Settle();
        var slide = shell.Target.CurrentSlide()!;
        var pane = shell.View.AnimationPanelPane!;
        Assert.NotNull(pane);
        Assert.Empty(pane.Rows);

        pane.Add(new AnimationPresetChoice(AnimationCategory.Entrance, "fly-in"));
        shell.Settle();
        pane = shell.View.AnimationPanelPane!;
        pane.Add(new AnimationPresetChoice(AnimationCategory.Emphasis, "spin"));
        shell.Settle();
        pane = shell.View.AnimationPanelPane!;
        Assert.Equal(2, slide.Animations.Count);
        Assert.Equal(2, pane.Rows.Count);
        Assert.Equal("spin", slide.Animations[1].Preset);

        pane.Move(1, 0);
        shell.Settle();
        Assert.Equal("spin", slide.Animations[0].Preset);

        shell.View.AnimationPanelPane!.Edit(slide.Animations[0] with { Trigger = AnimationTrigger.AfterPrevious, DurationMs = 2000 });
        shell.Settle();
        Assert.Equal(2000, slide.Animations[0].DurationMs);
        Assert.NotNull(shell.View.AnimationPanelPane!.Options.Content);

        var gallery = shell.View.AnimationPanelPane!.EffectGallery(null);
        var window = Host(gallery, 600, 500);
        Assert.Equal(4, gallery.Items.Select(item => item.Group).Distinct().Count());
        var thumbnail = gallery.GetVisualDescendants().OfType<AnimationPresetThumbnail>().First();
        thumbnail.ShowAt(0);
        Assert.True(thumbnail.Frame.Opacity < 1 || thumbnail.Frame.Reveal < 1 || thumbnail.Frame.Scale < 1);
        window.Close();

        await shell.Service<CommandExecutor>().ExecuteAsync(shell.Command("shell.edit.undo"), shell.Service<IDocumentWorkspace>().Context);
        shell.Settle();
        Assert.Equal(500, slide.Animations[0].DurationMs);
    }, CancellationToken.None);

    private static double Offset(Control layer) =>
        layer.RenderTransform is TransformGroup group ? group.Children.OfType<TranslateTransform>().Sum(transform => Math.Abs(transform.X) + Math.Abs(transform.Y)) : 0;

    [Fact]
    public Task Hovering_or_choosing_a_transition_plays_it_on_the_stage_and_only_choosing_changes_the_slide() => _session.Dispatch(async () =>
    {
        await using var shell = await Open();
        shell.Settle();
        var slide = shell.Target.CurrentSlide()!;
        var gallery = shell.Command("deck.transition.gallery");
        var spec = Assert.IsType<ChoiceSpec>(gallery.RibbonControl);
        var preview = shell.View.TransitionPreview!;
        var undoable = shell.Target.Actions.History.CanUndo;

        spec.Hover!(nameof(TransitionKind.Push));
        Assert.True(preview.IsPlaying);
        Assert.Equal(TransitionKind.Push, preview.Playing!.Kind);
        preview.ShowAt(0.5);
        Assert.True(slide.Transition.IsNone);
        Assert.Equal(undoable, shell.Target.Actions.History.CanUndo);
        spec.Hover(null);
        Assert.False(preview.IsPlaying);

        await shell.Service<CommandExecutor>().ExecuteAsync(gallery, shell.Service<IDocumentWorkspace>().Context with { Argument = nameof(TransitionKind.Wipe) });
        Assert.Equal(TransitionKind.Wipe, slide.Transition.Kind);
        Assert.Equal(TransitionKind.Wipe, preview.Playing!.Kind);
        shell.Target.Actions.History.Undo();
        Assert.True(slide.Transition.IsNone);
        preview.Stop();
    }, CancellationToken.None);
}
