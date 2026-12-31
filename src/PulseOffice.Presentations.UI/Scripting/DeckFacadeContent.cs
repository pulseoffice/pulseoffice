using System.Text.Json;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI.Scripting;

public sealed partial class DeckFacade
{
    private const int LongestTransitionMs = 60_000;

    private readonly JsonSerializerOptions _json = new() { WriteIndented = false };

    public string SlideInfo(double number) => Read(() =>
    {
        var deck = Open().Deck;
        var slide = Existing(number);
        return Json(new Dictionary<string, object?>
        {
            ["number"] = deck.IndexOf(slide) + 1,
            ["id"] = slide.Id,
            ["name"] = slide.Name,
            ["layout"] = slide.Layout.ToString(),
            ["layoutId"] = slide.LayoutId,
            ["master"] = deck.MasterOf(slide).Name,
            ["hidden"] = slide.Hidden,
            ["section"] = sections.StartOf(deck.Slides, slide)?.SectionName,
            ["shapeCount"] = slide.Elements.Count,
            ["animationCount"] = slide.Animations.Count,
            ["commentCount"] = slide.Comments.Count,
            ["hasNotes"] = !string.IsNullOrWhiteSpace(slide.Notes),
            ["hasTransition"] = !slide.Transition.IsNone,
            ["showMasterObjects"] = slide.ShowMasterObjects,
        });
    });

    public string Shapes(double number) => Read(() =>
    {
        var slide = Existing(number);
        return Json(Ordered(slide).Select((element, index) => elements.Describe(slide, element, index + 1)).ToList());
    });

    public string Transition(double number) => Read(() =>
    {
        var transition = Existing(number).Transition;
        return Json(new Dictionary<string, object?>
        {
            ["kind"] = transition.Kind.ToString(),
            ["direction"] = transition.Direction.ToString(),
            ["durationMs"] = transition.DurationMs,
            ["advance"] = transition.Advance.ToString(),
            ["advanceAfterMs"] = transition.AdvanceAfterMs,
            ["sound"] = transition.SoundPath,
            ["loopSound"] = transition.LoopSoundUntilNext,
            ["stopPreviousSound"] = transition.StopPreviousSound,
            ["nativeFormat"] = transition.CurrentNative?.Format,
        });
    });

    public string Sounds() => Read(() => Json(Open().Deck.Sounds.All.Select(sound => sound.Path).Order(StringComparer.Ordinal).ToList()));

    public string Animations(double number) => Read(() =>
    {
        var slide = Existing(number);
        return Json(overview.Animations(slide, Ordered(slide)));
    });

    public string Masters() => Read(() => Json(overview.Masters(Open().Deck)));

    public string Groups(double number) => Read(() =>
    {
        var slide = Existing(number);
        var shapes = Ordered(slide);
        var groups = slide.Groups.ToDictionary(group => group.Id, StringComparer.Ordinal);
        return Json(slide.Groups.Select((group, index) => new Dictionary<string, object?>
        {
            ["number"] = index + 1,
            ["id"] = group.Id,
            ["name"] = group.Name,
            ["children"] = group.Members.Count,
            ["groups"] = group.Members.Count(groups.ContainsKey),
            ["shapes"] = group.Members.Select(member => shapes.FindIndex(element => element.Id == member) + 1).Where(position => position > 0).ToList(),
            ["parent"] = slide.Groups.FirstOrDefault(other => other.Members.Contains(group.Id, StringComparer.Ordinal))?.Id,
            ["rotationDegrees"] = group.RotationDegrees,
        }).ToList());
    });

    public string Comments(double number) => Read(() => Json(Existing(number).Comments.Select((comment, index) => new Dictionary<string, object?>
    {
        ["number"] = index + 1,
        ["id"] = comment.Id,
        ["author"] = comment.Author,
        ["text"] = comment.Text,
        ["date"] = comment.CreatedAt,
        ["xCm"] = describer.Centimeters(comment.X),
        ["yCm"] = describer.Centimeters(comment.Y),
    }).ToList()));

    public string Sections() => Read(() =>
    {
        var deck = Open().Deck;
        return Json(sections.Ordered(deck).Select(section => new Dictionary<string, object?>
        {
            ["name"] = section.Name,
            ["slides"] = section.Slides.Select(slide => deck.IndexOf(slide) + 1).ToList(),
        }).ToList());
    });

    public string ShowSettings() => Read(() => Json(overview.ShowSettings(Open().Deck)));

    public bool MoveSlide(double number, double to)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            Existing(to);
            target.Actions.MoveSlide(slide, Index(to));
        });
        return true;
    }

    public int DuplicateSlide(double number)
    {
        var added = 0;
        Change(() =>
        {
            var target = Writable();
            var copy = target.Actions.DuplicateSlide(Existing(number)) ?? throw new InvalidOperationException("The slide could not be duplicated.");
            added = target.Deck.IndexOf(copy) + 1;
        });
        return added;
    }

    public bool SetLayout(double number, string layout)
    {
        var kind = Parse<SlideLayout>(layout, nameof(layout));
        Change(() => Writable().Actions.SetLayout(Existing(number), kind));
        return true;
    }

    public bool RenameSlide(double number, string name)
    {
        Change(() => Writable().Actions.RenameSlide(Existing(number), string.IsNullOrWhiteSpace(name) ? null : name));
        return true;
    }

    public bool SetSection(double number, string name)
    {
        Change(() => Writable().Actions.SetSection(Existing(number), string.IsNullOrWhiteSpace(name) ? null : name));
        return true;
    }

    public bool SetShapeText(double number, double shape, string text)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            switch (Shape(slide, shape))
            {
                case TextElement element:
                    target.Actions.EditText(slide, element.Id, element.Text.WithPlainText(text ?? string.Empty));
                    break;
                case ObjectElement { Content: PulseOffice.Drawing.Shapes.ShapeObject drawn } element:
                    target.Actions.EditShapeText(slide, element, drawn with { Text = text ?? string.Empty, Runs = null }, false);
                    break;
                default:
                    throw new ArgumentException($"Shape {Number(shape)} of slide {Number(number)} holds no editable text: Shapes() says which shapes do.", nameof(shape));
            }
        });
        return true;
    }

    public bool PlaceShape(double number, double shape, double xCm, double yCm, double widthCm, double heightCm)
    {
        var bounds = new DocumentRect(Length(xCm, nameof(xCm), true), Length(yCm, nameof(yCm), true), Length(widthCm, nameof(widthCm), false), Length(heightCm, nameof(heightCm), false));
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var element = Shape(slide, shape);
            target.Actions.TransformElement(slide, element.Id, bounds, element.RotationDegrees);
        });
        return true;
    }

    public bool SelectShape(double number, double shape)
    {
        Show(() =>
        {
            var target = Open();
            var slide = Existing(number);
            var element = Shape(slide, shape);
            target.GoToSlide(target.Deck.IndexOf(slide));
            target.Select([element]);
        });
        return true;
    }

    public bool DeleteShape(double number, double shape)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            target.Actions.DeleteObject(slide, Shape(slide, shape));
        });
        return true;
    }

    public string Background(double number) => Read(() =>
    {
        var slide = Existing(number);
        var fill = slide.BackgroundFill;
        return Json(new Dictionary<string, object?>
        {
            ["fill"] = fill?.Kind.ToString(),
            ["color"] = fill is { Kind: PulseOffice.Drawing.Shapes.ShapeFillKind.Solid } ? fill.ColorHex : slide.Background is { } legacy ? $"#{legacy & 0xFFFFFF:X6}" : null,
            ["opacity"] = fill?.Opacity,
            ["gradientKind"] = fill is { Kind: PulseOffice.Drawing.Shapes.ShapeFillKind.Gradient } ? fill.Gradient.Kind.ToString() : null,
            ["hasImage"] = slide.BackgroundImage is not null,
            ["imageMode"] = slide.BackgroundImage is not null ? slide.BackgroundLayout.Mode.ToString() : null,
            ["showMasterBackground"] = slide.ShowMasterBackground,
            ["showMasterObjects"] = slide.ShowMasterObjects,
        });
    });

    public bool SetBackgroundColor(double number, string hex)
    {
        var color = string.IsNullOrEmpty(hex) ? null
            : hex is { Length: 7 } && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit) ? hex.ToUpperInvariant()
            : throw new ArgumentException($"'{hex}' is not a colour: use #RRGGBB, or an empty text to remove the background.", nameof(hex));
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            target.Actions.SetBackgroundFill(slide, color is null ? null : new PulseOffice.Drawing.Shapes.ShapeFill { Kind = PulseOffice.Drawing.Shapes.ShapeFillKind.Solid, ColorHex = color });
        });
        return true;
    }

    public bool SetTransition(double number, string kind, string direction, double durationMs)
    {
        var transition = Parse<TransitionKind>(kind, nameof(kind));
        var towards = string.IsNullOrEmpty(direction) ? TransitionDirection.None : Parse<TransitionDirection>(direction, nameof(direction));
        var duration = Milliseconds(durationMs, nameof(durationMs), LongestTransitionMs);
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            target.Actions.SetTransition(slide, slide.Transition with { Kind = transition, Direction = towards, DurationMs = duration, Native = null });
        });
        return true;
    }

    public bool SetAdvance(double number, string mode, double afterMs)
    {
        var advance = Parse<AdvanceMode>(mode, nameof(mode));
        var after = Milliseconds(afterMs, nameof(afterMs), AnimationEffect.LongestTimingMs);
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            target.Actions.SetTransition(slide, slide.Transition with { Advance = advance, AdvanceAfterMs = after });
        });
        return true;
    }

    public int AddAnimation(double number, double shape, string category, string preset, string trigger, double delayMs, double durationMs)
    {
        var kind = Parse<AnimationCategory>(category, nameof(category));
        var start = Parse<AnimationTrigger>(trigger, nameof(trigger));
        if (string.IsNullOrWhiteSpace(preset)) throw new ArgumentException("An animation preset id is required, such as fade, fly-in or zoom.", nameof(preset));
        var delay = Milliseconds(delayMs, nameof(delayMs), AnimationEffect.LongestTimingMs);
        var duration = Milliseconds(durationMs, nameof(durationMs), AnimationEffect.LongestTimingMs);
        var added = 0;
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var element = Shape(slide, shape);
            target.Actions.AddAnimation(slide, new AnimationEffect
            {
                Id = slide.NextAnimationId(),
                TargetId = element.Id,
                Category = kind,
                Preset = preset,
                Trigger = start,
                DelayMs = delay,
                DurationMs = duration,
            });
            added = slide.Animations.Count;
        });
        return added;
    }

    public bool GroupAnimationText(double number, double animation, double level)
    {
        var depth = double.IsFinite(level) && level >= 0 && level <= AnimationParagraphGrouping.MaxGroupLevel && level == Math.Floor(level)
            ? (int)level
            : throw new ArgumentOutOfRangeException(nameof(level), $"level must be 0 (as one object) or an outline level from 1 to {AnimationParagraphGrouping.MaxGroupLevel}, not {Number(level)}.");
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var effect = slide.Animations[Whole(animation, nameof(animation), slide.Animations.Count) - 1];
            if (slide.Find(effect.TargetId) is not TextElement text)
                throw new ArgumentException("The animated shape holds no text to group by paragraph.", nameof(animation));
            var levels = text.Text.Paragraphs.Select(paragraph => paragraph.BulletLevel).ToList();
            target.Actions.ReplaceAnimations(slide, depth == 0
                ? grouping.AsOneObject(slide.Animations, effect)
                : grouping.ByLevel(slide.Animations, effect, levels, depth));
        });
        return true;
    }

    public bool SetAnimationTiming(double number, double animation, double delayMs, double durationMs, double repeat, string repeatUntil, bool rewind)
    {
        var delay = Milliseconds(delayMs, nameof(delayMs), AnimationEffect.LongestTimingMs);
        var duration = Milliseconds(durationMs, nameof(durationMs), AnimationEffect.LongestTimingMs);
        var times = Whole(repeat, nameof(repeat), MostAnimationRepeats);
        var until = Parse<AnimationRepeatEnd>(repeatUntil, nameof(repeatUntil));
        EditAnimation(number, animation, effect => effect with { DelayMs = delay, DurationMs = duration, Repeat = times, RepeatUntil = until, Rewind = rewind });
        return true;
    }

    public bool SetAnimationOptions(double number, double animation, string subtype, string textBy, string sound)
    {
        TextIterationUnit? unit = string.IsNullOrEmpty(textBy) ? null : Parse<TextIterationUnit>(textBy, nameof(textBy));
        EditAnimation(number, animation, effect => effect with
        {
            Subtype = string.IsNullOrEmpty(subtype) ? null : subtype,
            TextBy = unit is TextIterationUnit.None ? null : unit,
            SoundPath = Sound(sound, nameof(sound)),
        });
        return true;
    }

    public bool SetMotionPath(double number, double animation, string route)
    {
        if (string.IsNullOrWhiteSpace(route) || !route.TrimStart().StartsWith('M'))
            throw new ArgumentException("A motion path is an SVG path in slide fractions that starts with M, such as M 0 0 L 0.25 0.1 E.", nameof(route));
        EditAnimation(number, animation, effect => effect.Category == AnimationCategory.MotionPath
            ? effect with { MotionPath = route.Trim() }
            : throw new ArgumentException("The animation is not a motion path.", nameof(animation)));
        return true;
    }

    public bool MoveAnimation(double number, double animation, double to)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var from = Whole(animation, nameof(animation), slide.Animations.Count) - 1;
            var into = Whole(to, nameof(to), slide.Animations.Count) - 1;
            var list = slide.Animations.ToList();
            var moved = list[from];
            list.RemoveAt(from);
            list.Insert(into, moved);
            target.Actions.ReplaceAnimations(slide, list);
        });
        return true;
    }

    public bool SetTransitionSound(double number, string sound, bool loop, bool stopPrevious)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var path = Sound(sound, nameof(sound));
            target.Actions.SetTransition(slide, slide.Transition with
            {
                SoundPath = path,
                LoopSoundUntilNext = path is not null && loop,
                StopPreviousSound = path is null && stopPrevious,
            });
        });
        return true;
    }

    private const int MostAnimationRepeats = 9999;

    private void EditAnimation(double number, double animation, Func<AnimationEffect, AnimationEffect> change) =>
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var index = Whole(animation, nameof(animation), slide.Animations.Count) - 1;
            var changed = change(slide.Animations[index]);
            target.Actions.ReplaceAnimations(slide, [.. slide.Animations.Select((effect, at) => at == index ? changed : effect)]);
        });

    private string? Sound(string sound, string name) =>
        string.IsNullOrEmpty(sound) ? null
            : Open().Deck.Sounds.Find(sound) is { } found ? found.Path
            : throw new ArgumentException($"'{sound}' is not a sound of this presentation: use one listed by Sounds(), or an empty text for no sound.", name);

    public bool SetAnimationTrigger(double number, double animation, double shape)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var index = Whole(animation, nameof(animation), slide.Animations.Count) - 1;
            var trigger = shape == 0 ? null : Shape(slide, shape).Id;
            target.Actions.ReplaceAnimations(slide, [.. slide.Animations.Select((effect, at) => at == index ? effect with { TriggerShapeId = trigger } : effect)]);
        });
        return true;
    }

    public bool SetMediaStart(double number, double shape, string start, double delayMs)
    {
        var chosen = Parse<MediaStart>(start, nameof(start));
        var delay = Milliseconds(delayMs, nameof(delayMs), AnimationEffect.LongestTimingMs);
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var media = Medium(slide, shape);
            target.Actions.ReplaceAnimations(slide, mediaStarts.With(slide, media.Id, new MediaStartChoice(chosen, delay)));
        });
        return true;
    }

    public bool SetMediaPlayback(double number, double shape, bool loop, double stopAfterSlides, bool hideWhenStopped, bool rewind, bool fullScreen)
    {
        var slides = Whole(stopAfterSlides, nameof(stopAfterSlides), MediaElement.EverySlide);
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            target.Actions.ReplaceElement(slide, Medium(slide, shape) with
            {
                Loop = loop,
                StopAfterSlides = slides,
                HideWhenStopped = hideWhenStopped,
                RewindWhenFinished = rewind,
                FullScreen = fullScreen,
            }, "deck.action.mediaOptions");
        });
        return true;
    }

    private MediaElement Medium(Slide slide, double shape) =>
        Shape(slide, shape) as MediaElement ?? throw new ArgumentException($"Shape {Number(shape)} is not an audio or a video.", nameof(shape));

    public bool RemoveAnimation(double number, double animation)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var index = Whole(animation, nameof(animation), slide.Animations.Count) - 1;
            target.Actions.RemoveAnimation(slide, slide.Animations[index]);
        });
        return true;
    }

    public int ClearAnimations(double number)
    {
        var removed = 0;
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            removed = slide.Animations.Count;
            if (removed > 0) target.Actions.ReplaceAnimations(slide, []);
        });
        return removed;
    }

    public string RangeLinks() => Read(() => rangeLinkText.Json(rangeLinks.Links(Open().Deck)));

    public bool SetRangeLinkRefresh(double link, string refresh)
    {
        Change(() =>
        {
            var target = Writable();
            var chosen = rangeLinkText.Refreshing(rangeLinks.Links(target.Deck), link, refresh);
            rangeLinks.Relink(target.Deck, target.Actions, new Dictionary<string, PulseOffice.Document.Embedding.SheetRangeLink?> { [chosen.Id] = chosen.Link });
        });
        return true;
    }

    public bool AddComment(double number, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("The comment text is empty.", nameof(text));
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            target.Actions.AddComment(slide, new SlideComment { Id = Guid.NewGuid().ToString("N"), Author = identity.Name, Text = text });
        });
        return true;
    }

    public bool DeleteComment(double number, double comment)
    {
        Change(() =>
        {
            var target = Writable();
            var slide = Existing(number);
            var index = Whole(comment, nameof(comment), slide.Comments.Count) - 1;
            target.Actions.RemoveComments([(slide, slide.Comments[index])]);
        });
        return true;
    }

    private List<SlideElement> Ordered(Slide slide) => [.. slide.InZOrder()];

    private SlideElement Shape(Slide slide, double shape)
    {
        var all = Ordered(slide);
        return all[Whole(shape, "shape", all.Count) - 1];
    }

    private int Whole(double value, string name, int count) => arguments.Whole(value, name, count);

    private int Milliseconds(double value, string name, int longest) =>
        double.IsFinite(value) && value >= 0 && value <= longest
            ? (int)Math.Round(value)
            : throw new ArgumentOutOfRangeException(name, $"{name} must be from 0 to {longest} milliseconds, not {Number(value)}.");

    private Twip Length(double value, string name, bool allowNegative) =>
        double.IsFinite(value) && (allowNegative || value > 0) && Math.Abs(value) <= 600
            ? Twip.FromCentimeters(value)
            : throw new ArgumentOutOfRangeException(name, $"{name} must be a length in centimetres{(allowNegative ? string.Empty : " greater than 0")}, not {Number(value)}.");

    private T Parse<T>(string value, string name) where T : struct, Enum => arguments.Parse<T>(value, name);

    private string Json(object value) => JsonSerializer.Serialize(value, _json);
}
