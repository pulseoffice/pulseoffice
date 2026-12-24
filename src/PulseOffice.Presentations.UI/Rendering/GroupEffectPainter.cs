using Avalonia;
using Avalonia.Media;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Shapes;

namespace PulseOffice.Presentations.UI.Rendering;

public sealed record GroupEffectPlan(ShapeStyle Effects, IReadOnlyList<string> Leaves);

public interface IGroupEffectPainter
{
    ILookup<string, GroupEffectPlan> Plan(Slide slide);

    void Paint(DrawingContext context, Avalonia.Media.Drawing members, ShapeStyle effects, double scale);
}

public sealed class GroupEffectPainter(IShapeBrushes brushes, IShapeEffectBounds bounds) : IGroupEffectPainter
{
    private const int GlowDirections = 8;

    public GroupEffectPainter() : this(new ShapeBrushes(), new ShapeEffectBounds()) { }

    public ILookup<string, GroupEffectPlan> Plan(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var plans = new List<GroupEffectPlan>();
        var byId = slide.Groups.GroupBy(group => group.Id, StringComparer.Ordinal).ToDictionary(same => same.Key, same => same.First(), StringComparer.Ordinal);
        var order = slide.InZOrder().Where(element => !element.Hidden).Select((element, index) => (element.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index, StringComparer.Ordinal);
        foreach (var group in byId.Values)
        {
            if (group.Effects is not { } effects || !Draws(effects)) continue;
            var leaves = new List<string>();
            Collect(group, byId, leaves, []);
            var present = leaves.Where(order.ContainsKey).OrderBy(id => order[id]).ToList();
            if (present.Count > 0) plans.Add(new GroupEffectPlan(effects, present));
        }
        return plans.OrderByDescending(plan => plan.Leaves.Count).ToLookup(plan => plan.Leaves[0], StringComparer.Ordinal);
    }

    public void Paint(DrawingContext context, Avalonia.Media.Drawing members, ShapeStyle effects, double scale)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(members);
        ArgumentNullException.ThrowIfNull(effects);
        var area = members.GetBounds();
        if (area.Width <= 0 || area.Height <= 0) return;
        var pixels = scale * Twip.PerPoint;

        if (effects.Glow.Enabled)
        {
            var radius = Math.Max(1, bounds.Radius(effects.Glow.Radius.ToPoints()) * pixels);
            var colour = brushes.Colour(effects.Glow.ColorHex, Colors.SkyBlue);
            using (context.PushOpacity(bounds.Opacity(effects.Glow.Opacity)))
            using (context.PushEffect(new BlurEffect { Radius = radius }, area.Inflate(radius * 3)))
                for (var direction = 0; direction < GlowDirections; direction++)
                {
                    var angle = direction * 2 * Math.PI / GlowDirections;
                    Silhouette(context, members, area, colour, new Vector(Math.Cos(angle), Math.Sin(angle)) * radius / 2);
                }
        }

        if (effects.Shadow.Enabled)
        {
            var blur = bounds.Radius(effects.Shadow.Blur.ToPoints()) * pixels;
            var colour = brushes.Colour(effects.Shadow.ColorHex, Colors.Black);
            var offset = new Vector(effects.Shadow.OffsetX.Value * scale, effects.Shadow.OffsetY.Value * scale);
            using (context.PushOpacity(bounds.Opacity(effects.Shadow.Opacity)))
            using (blur > 0 ? context.PushEffect(new BlurEffect { Radius = blur }, area.Translate(offset).Inflate(blur * 3)) : context.PushOpacity(1))
                Silhouette(context, members, area, colour, offset);
        }

        if (effects.Reflection.Enabled) Reflect(context, members, area, effects.Reflection, scale, pixels);
    }

    private static bool Draws(ShapeStyle effects) => effects.Glow.Enabled || effects.Shadow.Enabled || effects.Reflection.Enabled;

    private static void Collect(SlideGroup group, IReadOnlyDictionary<string, SlideGroup> byId, List<string> leaves, HashSet<string> visited)
    {
        if (!visited.Add(group.Id)) return;
        foreach (var member in group.Members)
            if (byId.TryGetValue(member, out var nested)) Collect(nested, byId, leaves, visited);
            else leaves.Add(member);
    }

    private static void Silhouette(DrawingContext context, Avalonia.Media.Drawing members, Rect area, Color colour, Vector offset)
    {
        var shifted = area.Translate(offset);
        using (context.PushOpacityMask(new DrawingBrush(members)
        {
            Stretch = Stretch.Fill,
            SourceRect = new RelativeRect(area, RelativeUnit.Absolute),
            DestinationRect = new RelativeRect(shifted, RelativeUnit.Absolute),
        }, shifted))
            context.FillRectangle(new SolidColorBrush(colour), shifted);
    }

    private void Reflect(DrawingContext context, Avalonia.Media.Drawing members, Rect area, ShapeReflection reflection, double scale, double pixels)
    {
        var distance = reflection.Distance.Value * scale;
        var height = area.Height * Math.Clamp(reflection.EndPosition, 0.01, 1);
        var below = new Rect(area.X, area.Bottom + distance, area.Width, Math.Max(1, height));
        var mask = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            [
                new Avalonia.Media.GradientStop(Faded(reflection.StartOpacity), 0),
                new Avalonia.Media.GradientStop(Faded(reflection.EndOpacity), 1),
            ],
        };
        var blur = bounds.Radius(reflection.Blur.ToPoints()) * pixels;
        using (context.PushOpacityMask(mask, below))
        using (blur > 0 ? context.PushEffect(new BlurEffect { Radius = blur }, below.Inflate(blur * 2)) : context.PushOpacity(1))
        using (context.PushTransform(Matrix.CreateScale(1, -1) * Matrix.CreateTranslation(0, 2 * area.Bottom + distance)))
            members.Draw(context);
    }

    private static Color Faded(double opacity) =>
        Color.FromArgb((byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255), 0, 0, 0);
}
