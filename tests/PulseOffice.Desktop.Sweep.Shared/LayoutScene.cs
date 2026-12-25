using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Tests;

internal sealed record LayoutNode(Control Control, string Path, LayoutNode? Parent, Rect Bounds, Rect Reachable, Rect Seen)
{
    public Rect Ink { get; init; } = Bounds;

    public int Lines { get; } = (Control as TextBlock)?.TextLayout.TextLines.Count ?? 0;

    public double FontSize { get; } = (Control as TextBlock)?.FontSize ?? 0;

    public IEnumerable<LayoutNode> Ancestors()
    {
        for (var node = Parent; node is not null; node = node.Parent) yield return node;
    }

    public bool IsInside(LayoutNode other) => Ancestors().Contains(other);

    public string Describe()
    {
        var chain = new[] { this }.Concat(Ancestors()).Select(node => node.Control)
            .Where(control => control.GetType().Namespace?.StartsWith("PulseOffice", StringComparison.Ordinal) == true && control != Control)
            .Take(3).Select(control => control.GetType().Name);
        return $"{Control.GetType().Name} «{Label()}» in {string.Join(" < ", chain)}";
    }

    private string Label()
    {
        var text = Control switch
        {
            TextBlock block => block.Text ?? block.Inlines?.Text,
            TextBox box => Avalonia.Automation.AutomationProperties.GetName(box) ?? box.PlaceholderText ?? box.Text,
            _ => Avalonia.Automation.AutomationProperties.GetName(Control)
                ?? Control.GetVisualDescendants().OfType<TextBlock>().Select(block => block.Text).FirstOrDefault(found => !string.IsNullOrWhiteSpace(found))
                ?? Control.Name,
        } ?? string.Empty;
        text = text.ReplaceLineEndings(" ").Replace('\t', ' ');
        return text.Length > 60 ? text[..60] + "…" : text;
    }
}

internal sealed class LayoutScene
{
    private static readonly Rect Everything = new(-1e6, -1e6, 2e6, 2e6);

    private readonly Visual _root;
    private readonly List<LayoutNode> _nodes = [];

    public LayoutScene(Control root)
    {
        _root = root;
        var frame = new Rect(root.Bounds.Size);
        Visit(root, "", null, frame, frame);
    }

    public IReadOnlyList<LayoutNode> Nodes => _nodes;

    public Visual Root => _root;

    private void Visit(Control control, string path, LayoutNode? parent, Rect reachable, Rect seen)
    {
        if (!control.IsVisible || control.Opacity < 0.01) return;
        if (control.RenderTransform is { Value: var transform } && !transform.IsIdentity && control is not PathIcon) return;
        if (control.AreaIn(_root) is not { } bounds) return;
        var node = new LayoutNode(control, path, parent, bounds, reachable, seen);
        if (control is TextBlock text) node = node with { Ink = InkOf(text, bounds, _root.IsMirrored()) };
        else if (control is Slider) node = node with { Bounds = bounds.CenterRect(new Rect(0, 0, bounds.Width, Math.Min(bounds.Height, 20))) };
        _nodes.Add(node);
        if (control is Viewbox or LayoutTransformControl) return;

        if (control is ScrollContentPresenter scroller)
        {
            var sideways = scroller.CanHorizontallyScroll;
            var upright = scroller.CanVerticallyScroll;
            reachable = new Rect(
                new Point(sideways ? Everything.X : Math.Max(reachable.X, bounds.X), upright ? Everything.Y : Math.Max(reachable.Y, bounds.Y)),
                new Point(sideways ? Everything.Right : Math.Min(reachable.Right, bounds.Right), upright ? Everything.Bottom : Math.Min(reachable.Bottom, bounds.Bottom)));
            seen = seen.Intersect(bounds);
        }
        else if (control.ClipToBounds)
        {
            reachable = reachable.Intersect(bounds);
            seen = seen.Intersect(bounds);
        }

        var index = 0;
        foreach (var child in control.GetVisualChildren())
        {
            if (child is Control next) Visit(next, $"{path}/{next.GetType().Name}[{index}]", node, reachable, seen);
            index++;
        }
    }

    private static Rect InkOf(TextBlock block, Rect bounds, bool mirrored)
    {
        if (string.IsNullOrWhiteSpace(block.Text ?? block.Inlines?.Text)) return new Rect(bounds.Position, new Size());
        var layout = block.TextLayout;
        var inner = bounds.Deflate(block.Padding);
        var width = layout.TextLines.Max(line => line.Width);
        var atRight = block.TextAlignment switch
        {
            TextAlignment.Right => true,
            TextAlignment.Left => false,
            TextAlignment.End => !block.IsMirrored(),
            _ => block.IsMirrored(),
        };
        var left = block.TextAlignment == TextAlignment.Center ? inner.X + (inner.Width - width) / 2
            : atRight != mirrored ? inner.Right - width
            : inner.X;
        return new Rect(left, inner.Y, width, layout.Height);
    }
}
