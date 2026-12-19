namespace PulseOffice.Drawing.Shapes.Geometry;

public interface ILiteralPathGeometry
{
    FormulaGeometry From(ShapeOutline unitOutline);
}

public sealed class LiteralPathGeometry(IShapePathWriter paths, IArcFlattener arcs) : ILiteralPathGeometry
{
    private const double View = 21600;

    public LiteralPathGeometry() : this(new ShapePathWriter(), new ArcFlattener()) { }

    public FormulaGeometry From(ShapeOutline unitOutline)
    {
        ArgumentNullException.ThrowIfNull(unitOutline);
        return new FormulaGeometry(paths.Write(arcs.Flatten(unitOutline).Scaled(View, View)))
        {
            Type = "non-primitive",
            ViewWidth = View,
            ViewHeight = View,
        };
    }
}
