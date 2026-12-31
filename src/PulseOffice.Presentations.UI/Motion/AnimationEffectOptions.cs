using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Choices;
using PulseOffice.UI.Controls.Dialogs;
using PulseOffice.UI.Controls.Fields;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI.Motion;

internal sealed class AnimationEffectOptions(AnimationPane pane, AnimationPaneContext context, AnimationPaneServices services)
{
    private static readonly string[] SoundExtensions = ["*.wav", "*.mp3", "*.ogg", "*.m4a", "*.aac", "*.flac"];

    private static readonly TextIterationUnit[] TextUnits = [TextIterationUnit.None, TextIterationUnit.Word, TextIterationUnit.Letter];

    private ITextCatalog Texts => services.Texts;

    public Control Build(AnimationEffect effect)
    {
        var section = new DialogSection(Texts["deck.motion.effectOptions"]);
        Grid.SetIsSharedSizeScope(section, true);

        var change = new Button
        {
            Content = ChoiceFace(services.Looks.PresetName(effect.Preset)),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(change, $"{Texts["deck.animationDialog.preset"]}: {services.Looks.PresetName(effect.Preset)}");
        change.Flyout = pane.GalleryFlyout(choice => Rechoose(effect, choice), effect);
        section.Add(Texts["deck.animationDialog.preset"], change);

        if (Directions(effect) is { Count: > 0 } directions) section.Add(Texts["deck.transitionDialog.direction"], DirectionBox(effect, directions));
        if (TakesText(effect)) section.Add(Texts["deck.motion.textBy"], TextByBox(effect));
        if (services.Grouping is { } grouping && Paragraphs(effect) > 1) section.Add(Texts["deck.motion.groupText"], GroupTextBox(effect, grouping));

        var triggers = Enum.GetValues<AnimationTrigger>();
        var start = new IconChoiceGroup(
            [.. triggers.Select(trigger => new IconChoice(trigger.ToString(),
                $"deck.motion.trigger.{char.ToLowerInvariant(trigger.ToString()[0])}{trigger.ToString()[1..]}", services.Looks.TriggerName(trigger)))],
            services.Icons, Texts["deck.animationDialog.trigger"], Array.IndexOf(triggers, effect.Trigger));
        start.SelectionChanged += (_, index) => pane.Edit(effect with { Trigger = triggers[index] });
        section.Add(Texts["deck.animationDialog.trigger"], start);

        section.Add(Texts["deck.motion.triggerShape"], TriggerShapes(effect));

        if (effect.Category != AnimationCategory.Media) section.Add(null, RewindBox(effect), DialogRowKind.Wide);

        var duration = Measure("s", effect.DurationMs / 1000.0, effect.Category == AnimationCategory.Media ? 0 : 0.05, effect.Category == AnimationCategory.Media ? AnimationEffect.LongestTimingMs / 1000 : 600, 0.25, Texts["deck.motion.duration"]);
        duration.ValueCommitted += (_, value) => pane.Edit(effect with { DurationMs = (int)Math.Round(value * 1000) });
        Scrubbed(section.Add(Texts["deck.motion.duration"], duration), duration);

        var delay = Measure("s", effect.DelayMs / 1000.0, 0, 600, 0.25, Texts["deck.motion.delay"]);
        delay.ValueCommitted += (_, value) => pane.Edit(effect with { DelayMs = (int)Math.Round(value * 1000) });
        Scrubbed(section.Add(Texts["deck.motion.delay"], delay), delay);

        if (effect.Category != AnimationCategory.Media) AddRepeatAndSound(section, effect);

        var effects = context.Slide.Animations;
        var index = effects.ToList().FindIndex(candidate => candidate.Id == effect.Id);
        var playFrom = Action("deck.anim.play", Texts["deck.motion.playFromHere"], () => context.PlayFrom(effect.Id));
        PlayFromButton = playFrom;
        var earlier = Action("deck.motion.moveEarlier", Texts["deck.animationDialog.earlier"], () => pane.Move(index, index - 1));
        earlier.IsEnabled = index > 0;
        var later = Action("deck.motion.moveLater", Texts["deck.animationDialog.later"], () => pane.Move(index, index + 1));
        later.IsEnabled = index >= 0 && index < effects.Count - 1;
        var remove = Action("deck.motion.remove", Texts["deck.animationDialog.remove"], () => pane.Remove(effect.Id));
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Children = { playFrom, earlier, later, remove } };
        section.Add(null, actions, DialogRowKind.Wide);
        return section;
    }

    private CheckBox RewindBox(AnimationEffect effect)
    {
        var rewind = new CheckBox { Content = Texts["deck.motion.rewind"], IsChecked = effect.Rewind };
        rewind.IsCheckedChanged += (_, _) =>
        {
            if ((rewind.IsChecked == true) != effect.Rewind) pane.Edit(effect with { Rewind = rewind.IsChecked == true });
        };
        return rewind;
    }

    private void AddRepeatAndSound(DialogSection section, AnimationEffect effect)
    {
        var repeat = Measure("×", effect.Repeat, 1, 100, 1, Texts["deck.animationDialog.repeat"], integer: true);
        repeat.ValueCommitted += (_, value) => pane.Edit(effect with { Repeat = Math.Max(1, (int)Math.Round(value)) });
        Scrubbed(section.Add(Texts["deck.animationDialog.repeat"], repeat), repeat);
        repeat.IsEnabled = !effect.RepeatsIndefinitely;
        section.Add(Texts["deck.motion.repeatUntil"], RepeatEnds(effect));

        section.Add(Texts["deck.motion.sound"], SoundRow(effect));
    }

    public Button? PlayFromButton { get; private set; }

    public IReadOnlyList<string> Directions(AnimationEffect effect) =>
        services.Subtypes is { } subtypes && int.TryParse(services.Presets.OoxmlPresetId(effect.Category, effect.Preset), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)
            ? subtypes.Directions(effect.Category, id)
            : [];

    private bool TakesText(AnimationEffect effect) =>
        effect.Category is AnimationCategory.Entrance or AnimationCategory.Exit
        && context.Slide.Elements.FirstOrDefault(element => element.Id == effect.TargetId) is TextElement;

    private ComboBox DirectionBox(AnimationEffect effect, IReadOnlyList<string> directions)
    {
        var items = new List<string?> { null };
        items.AddRange(directions);
        if (effect.Subtype is { } current && !items.Contains(current)) items.Add(current);
        return Combo(Texts["deck.transitionDialog.direction"],
            [.. items.Select(subtype => subtype is null ? Texts["deck.motion.direction.preset"] : services.Looks.DirectionName(subtype))],
            Math.Max(0, items.IndexOf(effect.Subtype)),
            chosen =>
            {
                if (!string.Equals(items[chosen], effect.Subtype, StringComparison.Ordinal)) pane.Edit(effect with { Subtype = items[chosen] });
            });
    }

    private int Paragraphs(AnimationEffect effect) =>
        effect.Category is AnimationCategory.Entrance or AnimationCategory.Exit or AnimationCategory.Emphasis
        && context.Slide.Elements.FirstOrDefault(element => element.Id == effect.TargetId) is TextElement text
            ? text.Text.Paragraphs.Count
            : 0;

    private void Rechoose(AnimationEffect effect, AnimationPresetChoice choice)
    {
        if (effect.Paragraph is null)
        {
            pane.Edit(services.Ordering.Rechosen(effect, choice.Category, choice.Preset));
            return;
        }
        pane.ReplaceAll([.. pane.CurrentEffects.Select(other => InBuild(other, effect) ? services.Ordering.Rechosen(other, choice.Category, choice.Preset) : other)], effect.Id);
    }

    private bool InBuild(AnimationEffect other, AnimationEffect effect) =>
        other.Paragraph is not null && other.TargetId == effect.TargetId && other.Category == effect.Category && other.Preset == effect.Preset;

    private IReadOnlyList<int> Levels(AnimationEffect effect) =>
        context.Slide.Elements.FirstOrDefault(element => element.Id == effect.TargetId) is TextElement text
            ? [.. text.Text.Paragraphs.Select(paragraph => paragraph.BulletLevel)]
            : [];

    private ComboBox GroupTextBox(AnimationEffect effect, IAnimationParagraphGrouping grouping)
    {
        var levels = Levels(effect);
        var current = effect.Paragraph is null ? 0 : grouping.GroupLevel(pane.CurrentEffects, effect, levels) + 1;
        return Combo(Texts["deck.motion.groupText"],
            [
                Texts["deck.motion.groupText.whole"],
                Texts["deck.motion.groupText.allAtOnce"],
                .. Enumerable.Range(1, AnimationParagraphGrouping.MaxGroupLevel).Select(level => Texts.Format("deck.motion.groupText.level", level)),
            ],
            current,
            chosen =>
            {
                if (chosen == current) return;
                var effects = pane.CurrentEffects;
                pane.ReplaceAll(chosen == 0
                    ? grouping.AsOneObject(effects, effect)
                    : grouping.ByLevel(effects, effect, levels, chosen - 1), effect.Id);
            });
    }

    private ComboBox TextByBox(AnimationEffect effect)
    {
        var current = services.Iteration?.UnitOf(effect) ?? effect.TextBy ?? TextIterationUnit.None;
        return Combo(Texts["deck.motion.textBy"],
            [.. TextUnits.Select(unit => Texts[$"deck.motion.textBy.{unit.ToString().ToLowerInvariant()}"])],
            Math.Max(0, Array.IndexOf(TextUnits, current)),
            chosen =>
            {
                if (TextUnits[chosen] != current) pane.Edit(effect with { TextBy = TextUnits[chosen] });
            });
    }

    private Control SoundRow(AnimationEffect effect)
    {
        var sounds = context.Sounds().ToList();
        if (effect.SoundPath is { } current && !sounds.Contains(current, StringComparer.Ordinal)) sounds.Add(current);
        var box = Combo(Texts["deck.motion.sound"],
            [Texts["deck.motion.noSound"], .. sounds.Select(path => Path.GetFileName(path) is { Length: > 0 } name ? name : path)],
            effect.SoundPath is { } chosen ? sounds.IndexOf(chosen) + 1 : 0,
            index =>
            {
                var path = index == 0 ? null : sounds[index - 1];
                if (!string.Equals(path, effect.SoundPath, StringComparison.Ordinal)) pane.Edit(effect with { SoundPath = path });
            });
        var browse = new Button { Content = Texts["deck.motion.browse"], IsEnabled = services.Files is not null };
        AutomationProperties.SetName(browse, Texts["deck.motion.browseSound"]);
        browse.Click += async (_, _) =>
        {
            if (services.Files is not { } files) return;
            await using var picked = await files.OpenFileAsync(Texts["deck.motion.browseSound"],
                [new FileFilter(Texts["deck.motion.soundFiles"], SoundExtensions)]).ConfigureAwait(true);
            if (picked is null) return;
            var path = services.SoundFiles is { } import && context.Deck is { } deck
                ? await import.ImportAsync(deck, picked).ConfigureAwait(true)
                : picked.Path;
            if (path is not null) pane.Edit(effect with { SoundPath = path });
        };
        return new StackPanel { Children = { box, browse } }.Sized(StackPanel.SpacingProperty, m => m.SpacingSmall);
    }

    private ComboBox Combo(string name, IReadOnlyList<string> items, int selected, Action<int> chosen)
    {
        var box = new ComboBox
        {
            ItemsSource = items,
            SelectedIndex = selected,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MinWidth = 0,
        };
        AutomationProperties.SetName(box, name);
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex >= 0 && box.SelectedIndex < items.Count) chosen(box.SelectedIndex);
        };
        return box;
    }

    private Control ChoiceFace(string name)
    {
        var face = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") }.Sized(Grid.ColumnSpacingProperty, m => m.SpacingSmall);
        var chevron = new IconView(InterfaceGlyphs.ChevronDown, m => m.IconSize - 6) { VerticalAlignment = VerticalAlignment.Center }
            .Themed(IconView.ForegroundProperty, Palette.Keys.TextSecondary);
        Grid.SetColumn(chevron, 1);
        face.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
        face.Children.Add(chevron);
        return face;
    }

    private ComboBox RepeatEnds(AnimationEffect effect)
    {
        var ends = Enum.GetValues<AnimationRepeatEnd>();
        return Combo(Texts["deck.motion.repeatUntil"],
            [.. ends.Select(end => Texts[$"deck.motion.repeatUntil.{char.ToLowerInvariant(end.ToString()[0])}{end.ToString()[1..]}"])],
            Array.IndexOf(ends, effect.RepeatUntil),
            index =>
            {
                if (ends[index] != effect.RepeatUntil) pane.Edit(effect with { RepeatUntil = ends[index] });
            });
    }

    private ComboBox TriggerShapes(AnimationEffect effect)
    {
        var shapes = context.Slide.InZOrder().Select(element => element.Id).ToList();
        if (effect.TriggerShapeId is { } current && !shapes.Contains(current, StringComparer.Ordinal)) shapes.Add(current);
        var items = new List<string?> { null };
        items.AddRange(shapes);
        return Combo(Texts["deck.motion.triggerShape"],
            [.. items.Select(id => id is null ? Texts["deck.motion.triggerSequence"] : Texts.Format("deck.motion.triggeredBy", context.TargetName(id)))],
            Math.Max(0, items.IndexOf(effect.TriggerShapeId)),
            index =>
            {
                if (!string.Equals(items[index], effect.TriggerShapeId, StringComparison.Ordinal)) pane.Edit(effect with { TriggerShapeId = items[index] });
            });
    }

    private void Scrubbed(DialogRow row, MeasureField field)
    {
        if (row.Label is { } label) field.AttachScrubber(label);
    }

    private MeasureField Measure(string unit, double value, double minimum, double maximum, double step, string name, bool integer = false) =>
        new(new MeasureEntry(new MeasureOptions(unit, minimum, maximum, step) { Integer = integer, LargeStep = integer ? 5 : 1 },
            services.Units, CultureInfo.CurrentCulture), value, Texts, name, boxWidth: 56)
        {
            HorizontalAlignment = HorizontalAlignment.Left,
        };

    private Button Action(string icon, string label, Action run)
    {
        var button = new Button { Content = pane.Icon(icon) }.Sized(Button.PaddingProperty, m => new Thickness(m.SpacingSmall, 2));
        AutomationProperties.SetName(button, label);
        ToolTip.SetTip(button, label);
        button.Click += (_, _) => run();
        return button;
    }
}
