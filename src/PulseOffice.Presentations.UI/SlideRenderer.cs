using Avalonia;
using Avalonia.Media;
using PulseOffice.Charts;
using PulseOffice.Data.UI;
using PulseOffice.Formulas;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.Presentations.UI.Rendering;
using PulseOffice.UI.Embedding;
using PulseOffice.UI.Controls.Charts;
using PulseOffice.UI.Controls.Formulas;
using PulseOffice.UI.Controls.Shapes;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public interface ISlideRenderer
{
    void Render(
        DrawingContext context, Slide slide, SlideSize size, Rect target,
        Theme theme, SlideMaster master, SlidePalette palette,
        Func<string, ElementVisual>? visuals = null, SlideChrome chrome = default, TextFields fields = default);

    IReadOnlyList<SlideLayer> Layers(
        Slide slide, SlideSize size, Rect target,
        Theme theme, SlideMaster master, SlidePalette palette,
        Func<string, ElementVisual>? visuals = null, SlideChrome chrome = default, TextFields fields = default);
}

public sealed record SlideLayer(Rect Bounds, Action<DrawingContext> Paint)
{
    public Color? Fill { get; init; }

    public SlideElement? Element { get; init; }

    public Action<DrawingContext, ShapePart>? PaintPart { get; init; }
}

public readonly record struct SlidePalette(
    Color Placeholder, Color Border, Func<string, PulseOffice.Text.Rich.TextParagraph, IReadOnlyList<PulseOffice.Text.Spelling.WordSpan>>? Proofing = null,
    Action<DrawingContext>? Underlay = null, SlideOutputQuality Quality = SlideOutputQuality.Color, SlideElement? Live = null,
    PulseOffice.UI.Controls.Text.Rich.IPaintedTextLines? Painted = null, SlideElement? Overlay = null)
{
    public double ShownScale { get; init; } = 1;

    public Func<string, IReadOnlyList<PulseOffice.Text.Spelling.WordSpan>>? Found { get; init; }

    public IBrush? FoundFill { get; init; }
}

public enum SlideOutputQuality { Color, Grayscale, BlackAndWhite }

public sealed class SlideRenderer : ISlideRenderer
{
    private readonly IDrawingObjectRenderer _objects;
    private readonly TextElementPainter _text;
    private readonly MediaElementPainter _media;
    private readonly ChromePainter _chrome;
    private readonly IContentPainter _content;
    private readonly IShapeBrushes _brushes;
    private readonly PulseOffice.Presentations.UI.Rendering.ISlideBackdrop _backdrops;

    public SlideRenderer(IDrawingObjectRenderer objects, ITextCatalog texts) : this(objects, texts, new ShapeBrushes())
    {
    }

    public SlideRenderer(IDrawingObjectRenderer objects, ITextCatalog texts, IShapeBrushes brushes)
        : this(objects, texts, brushes, new PulseOffice.Presentations.UI.Rendering.SlideBackdrop())
    {
    }

    public SlideRenderer(
        IDrawingObjectRenderer objects, ITextCatalog texts, IShapeBrushes brushes,
        PulseOffice.Presentations.UI.Rendering.ISlideBackdrop backdrops)
    {
        _chrome = new ChromePainter(new SlideChromePlaces());
        _objects = objects;
        _media = new MediaElementPainter(objects, _header);
        _backdrops = backdrops;
        _brushes = brushes;
        _groupEffects = new PulseOffice.Presentations.UI.Rendering.GroupEffectPainter(brushes, new ShapeEffectBounds(), new PulseOffice.Presentations.UI.Rendering.RecordedSilhouette());
        _text = new TextElementPainter(texts, new ListLabels());
        _content = new StandardContentPainters(objects, texts);
        _iteration = new TextIterationReveal();
        _centres = new PulseOffice.Presentations.UI.Rendering.RevealUnitCentres(new PulseOffice.UI.Controls.Text.Rich.TextFrameComposer(new ListLabels()));
        _ink = new PulseOffice.Drawing.Shapes.ShapeTextInk();
        _clips = new PulseOffice.Presentations.UI.Rendering.RevealClipGeometry(new RevealAreas());
    }

    private readonly PulseOffice.Presentations.UI.Rendering.IRevealClipGeometry _clips;

    public void Render(
        DrawingContext context, Slide slide, SlideSize size, Rect target,
        Theme theme, SlideMaster master, SlidePalette palette,
        Func<string, ElementVisual>? visuals = null, SlideChrome chrome = default, TextFields fields = default)
    {
        var layers = Layers(slide, size, target, theme, master, palette, visuals, chrome, fields);
        layers[0].Paint(context);
        context.DrawRectangle(null, new Pen(new SolidColorBrush(palette.Border), 1), target);

        using var clip = context.PushClip(target);
        foreach (var layer in layers.Skip(1)) layer.Paint(context);
    }

    public IReadOnlyList<SlideLayer> Layers(
        Slide slide, SlideSize size, Rect target,
        Theme theme, SlideMaster master, SlidePalette palette,
        Func<string, ElementVisual>? visuals = null, SlideChrome chrome = default, TextFields fields = default)
    {
        var scale = size.Width.Value == 0 ? 1 : target.Width / size.Width.Value;
        var layoutBackground = Color.FromUInt32(master.BackgroundOf(theme, slide));
        var background = _backdrops.Background(slide, master, theme);

        var backdrop = _backdrops.For(slide, master, theme) with { PixelsPerPoint = palette.ShownScale };
        var layers = new List<SlideLayer>
        {
            new(target, context => context.FillRectangle(new SolidColorBrush(background), target)) { Fill = background },
        };

        var density = scale * PulseOffice.Foundation.Units.Twip.PerPoint;
        var page = new Rect(0, 0, target.Width / density, target.Height / density);
        if (_backdrops.Fill(slide, master) is { } fill && _brushes.Fill(fill, page, density * palette.ShownScale) is { } brush)
            layers.Add(new SlideLayer(target, context =>
            {
                using (context.PushTransform(Matrix.CreateScale(density, density) * Matrix.CreateTranslation(target.X, target.Y))) context.FillRectangle(brush, page);
            }));
        else if (slide.BackgroundImage is { } own && _objects.CanRender(own))
            layers.Add(new SlideLayer(target, context => PaintBackground(context, own, slide.BackgroundLayout, target, scale)));
        else if (slide.Background is null && slide.ShowMasterBackground && master.BackgroundImage is { } inherited && _objects.CanRender(inherited))
            layers.Add(new SlideLayer(target, context => PaintBackground(context, inherited, master.BackgroundLayout, target, scale)));

        if (slide.ShowMasterObjects)
            foreach (var decoration in master.DecorationFor(slide).Select(_tables.Drawn))
                layers.Add(new SlideLayer(Bounds(decoration, target, scale),
                    context => PaintElement(context, decoration, target, scale, theme, palette, fields, ElementVisual.Shown, backdrop))
                {
                    Element = decoration,
                    PaintPart = (context, part) => PaintElement(context, decoration, target, scale, theme, palette, fields, ElementVisual.Shown, backdrop with { Part = part }),
                });

        if (palette.Underlay is { } underlay) layers.Add(new SlideLayer(target, underlay));

        var shown = slide.InZOrder().Where(element => !element.Hidden).Select(element => palette.Live is { } live && live.Id == element.Id ? live : element).Select(_tables.Drawn).ToList();
        layers.AddRange(Stack(shown, [.. _groupEffects.Plan(slide).SelectMany(plans => plans).OrderByDescending(plan => plan.Leaves.Count)],
            new StackScene(target, scale, element => visuals?.Invoke(element.Id) ?? ElementVisual.Shown,
                (context, element, part) => PaintElement(context, element, target, scale, theme, palette, fields, visuals?.Invoke(element.Id) ?? ElementVisual.Shown, backdrop with { Part = part }))));

        if (palette.Overlay is { } overlay)
            layers.Add(new SlideLayer(Bounds(overlay, target, scale),
                context => PaintElement(context, overlay, target, scale, theme, palette, fields, ElementVisual.Shown, backdrop)));

        if (!chrome.IsEmpty) layers.Add(new SlideLayer(target, context => _chrome.Paint(context, chrome, new ChromeScene(target, size, theme, master, master.Template(slide), layoutBackground))));

        return layers;
    }

    private sealed record StackScene(Rect Target, double Scale, Func<SlideElement, ElementVisual> Visual, Action<DrawingContext, SlideElement, ShapePart> Paint);

    private List<SlideLayer> Stack(IReadOnlyList<SlideElement> elements, IReadOnlyList<GroupEffectPlan> plans, StackScene scene)
    {
        var layers = new List<SlideLayer>();
        var faded = new HashSet<string>(StringComparer.Ordinal);
        var settled = new HashSet<GroupEffectPlan>(ReferenceEqualityComparer.Instance);
        foreach (var element in elements)
        {
            foreach (var plan in plans.Where(plan => plan.Leaves[0] == element.Id && !settled.Contains(plan)))
            {
                if (settled.Contains(plan)) continue;
                var members = elements.Where(member => plan.Leaves.Contains(member.Id)).ToList();
                if (plan.Surrounds) layers.Add(new SlideLayer(scene.Target, context => _groupEffects.Paint(context, Recorded(members, scene), plan.Effects, scene.Scale)));
                if (!plan.Fades) continue;

                var nested = plans.SkipWhile(outer => !ReferenceEquals(outer, plan)).Skip(1).Where(inner => inner.Leaves.All(plan.Leaves.Contains)).ToList();
                faded.UnionWith(plan.Leaves);
                settled.Add(plan);
                settled.UnionWith(nested);
                layers.Add(Fade(members, Stack(members, nested, scene), plan, scene));
            }
            if (!faded.Contains(element.Id))
                layers.Add(new SlideLayer(Bounds(element, scene.Target, scene.Scale), context => scene.Paint(context, element, ShapePart.Whole))
                {
                    Element = scene.Visual(element).IsIdentity ? element : null,
                    PaintPart = (context, part) => scene.Paint(context, element, part),
                });
            foreach (var plan in plans.AsEnumerable().Reverse().Where(plan => plan.Shades && plan.Leaves[^1] == element.Id && !settled.Contains(plan)))
                layers.Add(Shade([.. elements.Where(member => plan.Leaves.Contains(member.Id))], plan, scene));
        }
        return layers;
    }

    private SlideLayer Fade(IReadOnlyList<SlideElement> members, List<SlideLayer> content, GroupEffectPlan plan, StackScene scene)
    {
        if (plan.Shades) content.Add(Shade(members, plan, scene));
        return new SlideLayer(scene.Target, context =>
        {
            var recording = new DrawingGroup();
            using (var recorder = recording.Open())
                foreach (var layer in content) layer.Paint(recorder);
            _groupEffects.PaintFaded(context, Recorded(members, scene), recording, plan.Effects, scene.Scale);
        });
    }

    private SlideLayer Shade(IReadOnlyList<SlideElement> members, GroupEffectPlan plan, StackScene scene) =>
        new(scene.Target, context => _groupEffects.PaintShaded(context, Recorded(members, scene), plan.Effects, scene.Scale));

    private DrawingGroup Recorded(IReadOnlyList<SlideElement> members, StackScene scene)
    {
        var recording = new DrawingGroup();
        using (var recorder = recording.Open())
            foreach (var member in members) scene.Paint(recorder, member, ShapePart.Whole);
        return recording;
    }

    private readonly PulseOffice.Presentations.UI.Rendering.SlideTableFrames _tables = new();

    private readonly PulseOffice.Presentations.UI.Rendering.IGroupEffectPainter _groupEffects;

    private readonly PulseOffice.Drawing.Assets.ImageHeader _header = new();

    private readonly ITextIterationReveal _iteration;
    private readonly PulseOffice.Presentations.UI.Rendering.IRevealUnitCentres _centres;

    private readonly PulseOffice.Drawing.Shapes.IShapeTextInk _ink;

    private void PaintBackground(DrawingContext context, PulseOffice.Drawing.Assets.RasterImageObject image, BackgroundImageLayout layout, Rect target, double scale)
    {
        using var opacity = context.PushOpacity(Math.Clamp(layout.Opacity, 0, 1));
        PaintBackgroundImage(context, image, layout, target, scale);
    }

    private void PaintBackgroundImage(DrawingContext context, PulseOffice.Drawing.Assets.RasterImageObject image, BackgroundImageLayout layout, Rect target, double scale)
    {
        if (layout.Mode is BackgroundImageMode.Stretch)
        {
            _objects.Render(context, image, target);
            return;
        }

        var natural = _header.NaturalTwips(image.Data.Span);
        var width = layout.Width.Value > 0 ? layout.Width.Value * scale : (natural?.Width ?? 1440) * scale;
        var height = layout.Height.Value > 0 ? layout.Height.Value * scale : (natural?.Height ?? 1440) * scale;
        if (width < 1 || height < 1 || target.Width / width * (target.Height / height) > 10_000)
        {
            _objects.Render(context, image, target);
            return;
        }

        using (context.PushClip(target))
        {
            if (layout.Mode is BackgroundImageMode.Natural)
            {
                _objects.Render(context, image, new Rect(target.X + (target.Width - width) / 2, target.Y + (target.Height - height) / 2, width, height));
                return;
            }
            for (var y = target.Y; y < target.Bottom; y += height)
                for (var x = target.X; x < target.Right; x += width)
                    _objects.Render(context, image, new Rect(x, y, width, height));
        }
    }

    private Rect Bounds(SlideElement element, Rect target, double scale)
    {
        var bounds = new Rect(
            target.X + element.Bounds.Left.Value * scale,
            target.Y + element.Bounds.Top.Value * scale,
            element.Bounds.Width.Value * scale,
            element.Bounds.Height.Value * scale);
        if (element.RotationDegrees != 0)
            bounds = bounds.TransformToAABB(new ElementPlacement(bounds, scale).Rotated(element.RotationDegrees));
        return bounds;
    }

    private void PaintElement(
        DrawingContext context, SlideElement element, Rect target, double scale,
        Theme theme, SlidePalette palette, TextFields fields, ElementVisual visual, PulseOffice.UI.Controls.Shapes.ShapeSurroundings backdrop)
    {
        if (visual.Opacity <= 0.001) return;

        var bounds = new Rect(
            target.X + element.Bounds.Left.Value * scale,
            target.Y + element.Bounds.Top.Value * scale,
            element.Bounds.Width.Value * scale,
            element.Bounds.Height.Value * scale);
        var placement = new ElementPlacement(bounds, scale, target.Size);

        using var opacity = visual.IsIdentity ? default : context.PushOpacity(visual.Opacity);
        using var reveal = visual.Clip is { } shaped && _clips.For(shaped, bounds) is { } area ? context.PushGeometryClip(area) : default;
        using var animation = visual.IsIdentity ? default : context.PushTransform(placement.Animated(visual));
        using var rotation = element.RotationDegrees == 0 ? default : context.PushTransform(placement.Rotated(element.RotationDegrees));

        var scene = new SlideScene(context, bounds, scale, theme, palette, fields) { Backdrop = backdrop with { Language = fields.Language, Painted = palette.Painted } };
        if (visual.Reveal.IsWhole && visual.Paragraphs is { Count: > 0 } && element is TextElement { Text.Paragraphs.Count: > 0 } paragraphed)
        {
            PaintParagraphs(context, paragraphed, placement, scene, theme, visual);
            return;
        }

        if (visual.Reveal.IsWhole)
        {
            element.Accept(new ElementPaintVisitor(scene, _text, _media, _content));
            return;
        }

        var ink = element is ObjectElement { Content: PulseOffice.Drawing.Shapes.ShapeObject inked } ? _ink.Resolve(inked.Style, _brushes.Behind(inked.Style.Fill, backdrop).Hex) : null;
        var revealed = element switch
        {
            TextElement iterated => iterated with { Text = _iteration.Reveal(iterated.Text, visual.Reveal, theme) },
            ObjectElement { Content: PulseOffice.Drawing.Shapes.ShapeObject shape } drawn => drawn with { Content = _iteration.Reveal(shape, visual.Reveal, ink) },
            _ => element,
        };
        revealed.Accept(new ElementPaintVisitor(scene, _text, _media, _content));
        foreach (var layer in _iteration.Layers(element, visual.Reveal))
        {
            if (layer.Visual.Opacity <= 0.001) continue;
            using var unitOpacity = context.PushOpacity(layer.Visual.Opacity);
            if (layer.Visual.Scale != 1 && element is TextElement own && layer.Reveal.Layer is { Count: > 0 } units)
            {
                PaintUnitsAboutTheirCentres(own, layer, units, placement, scene, theme, fields, ink);
                continue;
            }
            using var unitMotion = context.PushTransform(placement.Animated(layer.Visual));
            _iteration.Layered(element, layer.Reveal, theme, ink).Accept(new ElementPaintVisitor(scene, _text, _media, _content));
        }
    }

    private void PaintUnitsAboutTheirCentres(
        TextElement element, RevealLayer layer, IReadOnlySet<int> units, ElementPlacement placement, SlideScene scene, Theme theme, TextFields fields, string? ink)
    {
        var centres = _centres.Centres(element.Text, _iteration.UnitIndices(element, layer.Reveal.Unit), units, placement.Bounds, theme, fields, placement.Scale);
        foreach (var unit in units)
        {
            using var unitMotion = scene.Context.PushTransform(placement.Animated(layer.Visual, centres.TryGetValue(unit, out var centre) ? centre : placement.Bounds.Center));
            _iteration.Layered(element, layer.Reveal with { Layer = new HashSet<int> { unit } }, theme, ink).Accept(new ElementPaintVisitor(scene, _text, _media, _content));
        }
    }

    private void PaintParagraphs(DrawingContext context, TextElement element, ElementPlacement placement, SlideScene scene, Theme theme, ElementVisual visual)
    {
        if (element.Backdrop is not null)
            (element with { Text = Isolated(element, [], theme) }).Accept(new ElementPaintVisitor(scene, _text, _media, _content));
        for (var paragraph = 0; paragraph < element.Text.Paragraphs.Count; paragraph++)
        {
            var own = visual.OfParagraph(paragraph);
            if (own.Opacity <= 0.001) continue;
            using var opacity = own.IsIdentity ? default : context.PushOpacity(own.Opacity);
            using var reveal = own.Clip is { } shaped && _clips.For(shaped, placement.Bounds) is { } area ? context.PushGeometryClip(area) : default;
            using var motion = own.IsIdentity ? default : context.PushTransform(placement.Animated(own));
            (element with { Text = Isolated(element, [paragraph], theme), Backdrop = null }).Accept(new ElementPaintVisitor(scene, _text, _media, _content));
        }
    }

    private PulseOffice.Text.Rich.RichText Isolated(TextElement element, HashSet<int> shown, Theme theme) =>
        _iteration.Reveal(element.Text, new TextReveal(TextIterationUnit.Paragraph, false, false, 0, 0, Layer: shown), theme);
}
