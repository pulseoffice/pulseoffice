using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Layout.Flow;

public interface IObjectStories
{
    FlowContext Context { get; }

    AnchoredObject? Object(string id);

    ComposedStory? Frame(string id);

    double Inset(string id);

    FrameProperties? Look(string id);

    ShapeTextMargins Margins(string id, double width, double height);

    double Alignment(string id);

    double Turn(string id);

    IReadOnlyList<MemberFrame> Members(string id);
}

public interface IObjectStoriesFactory
{
    IObjectStories Create(IFlowBuilder builder, FlowContext context);
}

public sealed class ObjectStoriesFactory(IStoryComposer stories, IStyleResolver resolver, IFrameChains chains, IShapeTextInk ink, IShapeTextArea area, IObjectBoxes boxes) : IObjectStoriesFactory
{
    private const int ShrinkAttempts = 6;

    private const double MinimumFontFactor = 0.25;

    private const string LightInk = "#FFFFFF";

    private const uint LightArgb = 0xFFFFFFFF;

    public IObjectStories Create(IFlowBuilder builder, FlowContext context) => new ObjectStories(this, builder, context);

    private double Inset(TextDocument document, AnchoredObject item)
    {
        if (item.Content is EmbeddedContent { Value: ShapeObject shape }) return shape.Style.Text.Inset.ToPoints();
        var frame = Resolver.ResolveFrame(document.Styles, item);
        return (frame.Padding ?? 0) + (frame.BorderWidth ?? 0);
    }

    private double Alignment(ShapeObject shape) => shape.Style.Text.Vertical switch
    {
        TextVerticalPlacement.Top => 0,
        TextVerticalPlacement.Middle => 0.5,
        _ => 1,
    };

    private FlowContext Inked(FlowContext context, AnchoredContent content) =>
        content is EmbeddedContent { Value: ShapeObject shape } ? Inked(context, shape.Style) : context;

    private FlowContext Inked(FlowContext context, ShapeStyle style)
    {
        var automatic = style with { Text = style.Text with { AutomaticColor = true } };
        var resolved = ink.Resolve(automatic, ShapeTextInk.PaperHex);
        if (!string.Equals(resolved, LightInk, StringComparison.OrdinalIgnoreCase)) return context;
        var inner = context.Fields;
        return context with
        {
            Fields = paragraph =>
            {
                var source = inner?.Invoke(paragraph) ?? paragraph;
                var runs = source.Runs.Count == 0 ? [new TextRun(source.Text)] : source.Runs;
                return source.WithRuns([.. runs.Select(run => run is { Color: null, ColorRole: null, StyleName: null } ? run with { Color = LightArgb } : run)]);
            },
        };
    }

    private FlowContext Scaled(FlowContext context, double factor)
    {
        var inner = context.Fields;
        return context with
        {
            Fields = paragraph =>
            {
                var source = inner?.Invoke(paragraph) ?? paragraph;
                var effective = Resolver.EffectiveParagraph(context.Document.Styles, source);
                var runs = source.Runs.Count == 0 ? [new TextRun(source.Text)] : source.Runs;
                double Size(int index) => (index < effective.Runs.Count ? effective.Runs[index].FontSize : null) ?? runs[index].FontSize ?? effective.FontSize;
                return source.WithRuns([.. runs.Select((run, index) => run with { FontSize = Size(index) * factor })]);
            },
        };
    }

    private ComposedStory Framed(IFlowBuilder builder, AnchoredObject item, BlockContainer content, FlowContext context)
    {
        var inset = Inset(context.Document, item);
        var (width, height) = (item.Size.Width.ToPoints(), item.Size.Height.ToPoints());
        if (item.Content is not EmbeddedContent { Value: ShapeObject shape })
            return Stories.Compose(builder.Build(content, context), Math.Max(1, width - 2 * inset));
        var margins = Area.Margins(shape, width, height);
        var turned = shape.Style.Text.Layout.FlowDegrees != 0;
        var line = Math.Max(1, (turned ? margins.Height(height) : margins.Width(width)) - 2 * inset);
        var story = Stories.Compose(builder.Build(content, context), line);
        if (shape.Style.Text.Autofit != TextAutofit.ShrinkText) return story;
        var available = Math.Max(1, (turned ? margins.Width(width) : margins.Height(height)) - 2 * inset);
        var factor = 1.0;
        for (var attempt = 0; attempt < ShrinkAttempts && story.Height > available && factor > MinimumFontFactor; attempt++)
        {
            factor = Math.Max(MinimumFontFactor, factor * Math.Min(0.95, Math.Sqrt(available / story.Height)));
            story = Stories.Compose(builder.Build(content, Scaled(context, factor)), line);
        }
        return story;
    }

    private sealed record MemberBox(double X, double Y, double Width, double Height, double RotationDegrees);

    private List<MemberFrame> Members(IFlowBuilder builder, ShapeGroupObject group, EmbeddedContent content, MemberBox box, (double Width, double Height) points, FlowContext context)
    {
        var frames = new List<MemberFrame>();
        foreach (var child in group.Children)
        {
            var member = new MemberBox(box.X + child.X * box.Width, box.Y + child.Y * box.Height, child.Width * box.Width, child.Height * box.Height, box.RotationDegrees + child.RotationDegrees);
            if (child.Content is ShapeGroupObject nested)
                frames.AddRange(Members(builder, nested, content, member, points, context));
            else if (child.Content is ShapeObject shape && content.MemberStories.TryGetValue(shape.Id, out var story))
            {
                var inset = shape.Style.Text.Inset.ToPoints();
                var (width, height) = (member.Width * points.Width, member.Height * points.Height);
                var margins = Area.Margins(shape, width, height);
                var composed = Stories.Compose(builder.Build(story, Inked(context with { Lists = builder.Lists(context.Document, story) }, shape.Style)), Math.Max(1, margins.Width(width) - 2 * inset));
                frames.Add(new MemberFrame(shape.Id, member.X, member.Y, member.Width, member.Height, inset, Alignment(shape), composed)
                {
                    RotationDegrees = member.RotationDegrees,
                    Margins = width > 0 && height > 0
                        ? new ShapeTextMargins(margins.Left / width, margins.Top / height, margins.Right / width, margins.Bottom / height)
                        : ShapeTextMargins.None,
                });
            }
        }
        return frames;
    }

    private sealed class ObjectStories : IObjectStories
    {
        private readonly ObjectStoriesFactory _owner;
        private readonly IFlowBuilder _builder;
        private readonly Dictionary<string, ComposedStory?> _frames = new(StringComparer.Ordinal);
        private readonly Dictionary<string, IReadOnlyList<MemberFrame>> _members = new(StringComparer.Ordinal);

        public ObjectStories(ObjectStoriesFactory owner, IFlowBuilder builder, FlowContext context)
        {
            _owner = owner;
            _builder = builder;
            Context = context with { Extent = Extent };
        }

        public FlowContext Context { get; }

        private TextDocument Document => Context.Document;

        public AnchoredObject? Object(string id) => Document.Objects.Find(id);

        public ComposedStory? Frame(string id)
        {
            if (_frames.TryGetValue(id, out var story)) return story;
            _frames[id] = null;
            var found = Object(id);
            if (found is { Content: TextBoxContent } && _owner.Chains.Chained(Document, found))
            {
                Chain(found);
                return _frames.GetValueOrDefault(id);
            }
            if (found is { Content.Story: { } content }) _frames[id] = _owner.Framed(_builder, found, content, _owner.Inked(Inside(id, content), found.Content));
            return _frames[id];
        }

        public double Inset(string id) => Object(id) is { } item ? _owner.Inset(Document, item) : 0;

        public FrameProperties? Look(string id) => Object(id) is { Content: TextBoxContent } item ? _owner.Resolver.ResolveFrame(Document.Styles, item) : null;

        public ShapeTextMargins Margins(string id, double width, double height) => Shape(id) is { } shape ? _owner.Area.Margins(shape, width, height) : ShapeTextMargins.None;

        public double Alignment(string id) => Shape(id) is { } shape ? _owner.Alignment(shape) : 0;

        public double Turn(string id) => Shape(id)?.Style.Text.Layout.FlowDegrees ?? 0;

        public IReadOnlyList<MemberFrame> Members(string id)
        {
            if (_members.TryGetValue(id, out var members)) return members;
            _members[id] = [];
            if (Object(id) is { Content: EmbeddedContent { Value: ShapeGroupObject group } content } item && content.MemberStories.Count > 0)
                _members[id] = _owner.Members(_builder, group, content, new MemberBox(0, 0, 1, 1, 0), (item.Size.Width.ToPoints(), item.Size.Height.ToPoints()), Context with { Story = StoryKind.Frame, StoryId = id, Sections = false });
            return _members[id];
        }

        private ShapeObject? Shape(string id) => Object(id) is { Content: EmbeddedContent { Value: ShapeObject shape } } ? shape : null;

        private FlowContext Inside(string id, BlockContainer content) =>
            Context with { Story = StoryKind.Frame, StoryId = id, Sections = false, Lists = _builder.Lists(Document, content) };

        private FloatingObject Extent(AnchoredObject item)
        {
            var grown = _owner.Boxes.Grown(this, item, new LayoutRect(0, 0, item.Size.Width.ToPoints(), item.Size.Height.ToPoints()));
            return new FloatingObject(item, grown.Width, grown.Height);
        }

        private void Chain(AnchoredObject member)
        {
            var chain = _owner.Chains.Chain(Document, member);
            var head = chain[0];
            var content = ((TextBoxContent)head.Content).Content;
            foreach (var frame in chain) _frames[frame.Id] = null;
            var items = _builder.Build(content, Inside(head.Id, content));
            var cursor = StoryCursor.Start;
            for (var index = 0; index < chain.Count; index++)
            {
                var frame = chain[index];
                var inset = _owner.Inset(Document, frame);
                var width = Math.Max(1, frame.Size.Width.ToPoints() - 2 * inset);
                var last = index == chain.Count - 1;
                var limit = last && frame.Content is TextBoxContent { AutoGrowHeight: true } ? double.PositiveInfinity : Math.Max(1, frame.Size.Height.ToPoints() - 2 * inset);
                _frames[frame.Id] = _owner.Stories.ComposeFrom(items, width, cursor, limit, out cursor);
            }
        }
    }

    private IStoryComposer Stories { get; } = stories;

    private IStyleResolver Resolver { get; } = resolver;

    private IFrameChains Chains { get; } = chains;

    private IShapeTextArea Area { get; } = area;

    private IObjectBoxes Boxes { get; } = boxes;
}
