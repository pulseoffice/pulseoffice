using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Foundation.Languages;

namespace PulseOffice.UI.Theming;

public interface IInterfaceDirection
{
    FlowDirection Current { get; }

    void Use(string language);
}

public sealed class InterfaceDirection(Application application, ILanguageTable languages) : IInterfaceDirection
{
    public const string ResourceKey = "PulseFlowDirection";

    public FlowDirection Current { get; private set; } = FlowDirection.LeftToRight;

    public void Use(string language)
    {
        Current = languages.Nearest(language) is { IsRightToLeft: true } ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        application.Resources[ResourceKey] = Current;
    }
}

public static class DirectedElement
{
    public static T KeepsLeftToRight<T>(this T element)
        where T : Visual
    {
        ArgumentNullException.ThrowIfNull(element);
        element.FlowDirection = FlowDirection.LeftToRight;
        return element;
    }

    public static T HoldsCode<T>(this T text)
        where T : Visual => text.KeepsLeftToRight();

    public static TextBox HoldsCodeOnceFilled(this TextBox box)
    {
        ArgumentNullException.ThrowIfNull(box);
        void Settle()
        {
            if (string.IsNullOrEmpty(box.Text)) box.FollowsInterface();
            else box.KeepsLeftToRight();
        }

        var filled = !string.IsNullOrEmpty(box.Text);
        box.TextChanged += (_, _) =>
        {
            if (filled == !string.IsNullOrEmpty(box.Text)) return;
            filled = !filled;
            Settle();
        };
        Settle();
        return box;
    }

    public static T FollowsInterface<T>(this T element)
        where T : StyledElement
    {
        ArgumentNullException.ThrowIfNull(element);
        element.Bind(Visual.FlowDirectionProperty, element.GetResourceObservable(InterfaceDirection.ResourceKey));
        return element;
    }

    public static bool IsMirrored(this Visual element)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element.FlowDirection == FlowDirection.RightToLeft;
    }

    public static Rect? AreaIn(this Visual element, Visual root)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(root);
        return element.TransformToVisual(root) is { } matrix ? new Rect(element.Bounds.Size).TransformToAABB(matrix) : null;
    }
}

public static class UprightDrawing
{
    public static DrawingContext.PushedState PushUpright(this DrawingContext context, Visual owner, Rect area)
    {
        ArgumentNullException.ThrowIfNull(context);
        return context.PushTransform(owner.IsMirrored() ? new Matrix(-1, 0, 0, 1, area.X * 2 + area.Width, 0) : Matrix.Identity);
    }

    public static void DrawLabel(this DrawingContext context, Visual owner, FormattedText text, Point origin)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(text);
        if (!owner.IsMirrored())
        {
            context.DrawText(text, origin);
            return;
        }
        var width = text.Width;
        var lead = text.FlowDirection == FlowDirection.RightToLeft && text.MaxTextWidth > 0 && double.IsFinite(text.MaxTextWidth) ? text.MaxTextWidth - width : 0;
        using var _ = context.PushUpright(owner, new Rect(origin, new Size(width, text.Height)));
        context.DrawText(text, origin.WithX(origin.X - lead));
    }
}
