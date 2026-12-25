using PulseOffice.UI.Theming;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts.Plots;

public sealed class StemAndLeafPlot(IChartFields fields) : ChartPlotBase
{
    public StemAndLeafPlot() : this(new ChartFields()) { }

    public override bool Handles(ChartType type) => type is ChartType.StemAndLeaf;

    public override bool DrawsAxes => false;

    public override bool KeepsGaps => true;

    public override IReadOnlyList<ChartLegendItem> Legend(ChartDefinition definition, ChartData data) => [];

    public override void Draw(ChartFrame frame)
    {
        var display = fields.StemAndLeaf([.. frame.Data.Series.SelectMany(series => series.Values)]);
        if (display.Rows.Count == 0) return;
        if (frame.Sketch)
        {
            Sketch(frame, display);
            return;
        }
        var line = Math.Clamp(frame.Plot.Height / (display.Rows.Count + 1), 6, 16);
        var size = line * 0.75;
        var stems = display.Rows.Select(row => Stem(row)).ToList();
        var width = stems.Max(stem => stem.Length) * size * 0.62 + 6;
        var divider = frame.Plot.X + width;
        for (var index = 0; index < display.Rows.Count; index++)
        {
            var y = frame.Plot.Y + index * line;
            var stem = Text(frame, stems[index], size);
            frame.Context.DrawText(stem, new Point(divider - 4 - stem.Width, y));
            var leaves = Text(frame, string.Concat(display.Rows[index].Leaves.Select(leaf => leaf.ToString(CultureInfo.InvariantCulture) + " ")), size);
            leaves.MaxTextWidth = Math.Max(1, frame.Plot.Right - divider - 6);
            leaves.MaxLineCount = 1;
            leaves.Trimming = TextTrimming.CharacterEllipsis;
            frame.Context.DrawText(leaves, new Point(divider + 6, y));
        }
        frame.Context.DrawLine(new Pen(frame.Marks.Stroke, 1), new Point(divider, frame.Plot.Y), new Point(divider, frame.Plot.Y + display.Rows.Count * line));
        var key = Text(frame, "1 | 2 = " + (12 * display.LeafUnit).ToString("G6", frame.Formatting), size * 0.85);
        frame.Context.DrawText(key, new Point(frame.Plot.Right - key.Width, frame.Plot.Y + display.Rows.Count * line + 2));
    }

    private void Sketch(ChartFrame frame, StemAndLeafDisplay display)
    {
        var leaf = new SolidColorBrush(ChartColours.Resolve(frame.Data.Series[0].ColorHex, 0, frame.Data.Palette));
        var line = frame.Plot.Height / display.Rows.Count;
        var longest = Math.Max(1, display.Rows.Max(row => row.Leaves.Count));
        var step = frame.Plot.Width / (longest + 2);
        var divider = frame.Plot.X + step * 1.5;
        for (var index = 0; index < display.Rows.Count; index++)
        {
            var y = frame.Plot.Y + (index + 0.2) * line;
            frame.Context.FillRectangle(frame.LabelInk, new Rect(frame.Plot.X + step * 0.3, y, step * 0.8, line * 0.6));
            for (var at = 0; at < display.Rows[index].Leaves.Count; at++)
                frame.Context.FillRectangle(leaf, new Rect(divider + (at + 0.3) * step, y, step * 0.7, line * 0.6));
        }
        frame.Context.DrawLine(new Pen(frame.LabelInk, 2), new Point(divider, frame.Plot.Y), new Point(divider, frame.Plot.Bottom));
    }

    private string Stem(StemRow row) => (row.Negative ? "-" : string.Empty) + row.Stem.ToString(CultureInfo.InvariantCulture);

    private FormattedText Text(ChartFrame frame, string text, double size) =>
        new(text, frame.Formatting, ReadingDirection.Of(text), Typeface.Default, size, frame.LabelInk);
}
