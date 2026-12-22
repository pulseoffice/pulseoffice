using Avalonia;
using Avalonia.Media;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts.Plots;

public sealed class FieldPlot(IChartFields fields) : ChartPlotBase
{
    private const int LevelCount = 6;
    private const int Subdivisions = 4;

    public FieldPlot() : this(new ChartFields()) { }

    public override bool Handles(ChartType type) => type is ChartType.Contour or ChartType.Surface;

    public override bool DrawsAxes => false;

    public override IReadOnlyList<ChartLegendItem> Legend(ChartDefinition definition, ChartData data) => [];

    public override void Draw(ChartFrame frame)
    {
        var grid = frame.Data.Series.Select(series => series.Values).Where(row => row.Count > 0).ToList();
        var values = grid.SelectMany(row => row).Where(double.IsFinite).ToList();
        if (values.Count == 0) return;
        var minimum = values.Min();
        var maximum = values.Max();
        var columns = grid.Max(row => row.Count);
        var levels = fields.Levels(minimum, maximum, LevelCount);
        var cell = new Size(frame.Plot.Width / Math.Max(1, columns - 1), frame.Plot.Height / Math.Max(1, grid.Count - 1));
        Point At(double column, double row) => new(frame.Plot.X + column * cell.Width, frame.Plot.Y + row * cell.Height);

        if (frame.Definition.Type is ChartType.Surface && grid.Count > 1 && columns > 1)
            Bands(frame, grid, levels, minimum, maximum, cell, At);

        frame.Context.DrawRectangle(null, new Pen(frame.Marks.Stroke, 1), frame.Plot);
        for (var index = 0; index < levels.Count; index++)
        {
            var fraction = (index + 1.0) / (levels.Count + 1);
            var pen = frame.Definition.Type is ChartType.Surface
                ? new Pen(frame.Marks.Separator, 0.8)
                : new Pen(new SolidColorBrush(FieldColour(fraction, frame.Data)), 1.5);
            foreach (var segment in fields.Isolines(grid, levels[index]))
                frame.Context.DrawLine(pen, At(segment.X1, segment.Y1), At(segment.X2, segment.Y2));
        }
    }

    private void Bands(ChartFrame frame, IReadOnlyList<IReadOnlyList<double>> grid, IReadOnlyList<double> levels,
        double minimum, double maximum, Size cell, Func<double, double, Point> at)
    {
        var bands = levels.Count + 1;
        var step = new Size(cell.Width / Subdivisions, cell.Height / Subdivisions);
        for (var row = 0; row + 1 < grid.Count; row++)
            for (var column = 0; column + 1 < Math.Min(grid[row].Count, grid[row + 1].Count); column++)
            {
                double[] corners = [grid[row][column], grid[row][column + 1], grid[row + 1][column], grid[row + 1][column + 1]];
                if (corners.Any(value => !double.IsFinite(value))) continue;
                for (var down = 0; down < Subdivisions; down++)
                    for (var across = 0; across < Subdivisions; across++)
                    {
                        var u = (across + 0.5) / Subdivisions;
                        var v = (down + 0.5) / Subdivisions;
                        var value = corners[0] * (1 - u) * (1 - v) + corners[1] * u * (1 - v) + corners[2] * (1 - u) * v + corners[3] * u * v;
                        var band = maximum > minimum ? Math.Clamp((int)((value - minimum) / (maximum - minimum) * bands), 0, bands - 1) : 0;
                        var origin = at(column + (double)across / Subdivisions, row + (double)down / Subdivisions);
                        frame.Context.FillRectangle(new SolidColorBrush(FieldColour((band + 0.5) / bands, frame.Data)), new Rect(origin, step).Inflate(0.3));
                    }
            }
    }
}
